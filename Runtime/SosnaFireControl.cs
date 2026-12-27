using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using NativeCameraFollow = GHPC.Camera.BufferedCameraFollow;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader.Utils;
using Reticle;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.Rendering;

namespace Kare.BV
{
    [DefaultExecutionOrder(5)]
    internal sealed partial class SosnaFireControl : MonoBehaviour
    {
        // Model coordinates are relative to the rest position of the turret and cupola.
        Vector3 DayWindow => Remote ? rig["bone_camera_gunner"].pivot : new Vector3(-.639f, 2.186f, .102f);
        Vector3 ThermalWindow => Remote ? rig["bone_camera_gunner"].pivot : new Vector3(-.7473f, 2.186f, .102f);
        static readonly Vector3 WindowNormal = Vector3.forward;
        ExteriorRig rig;
        bool Remote => rig != null && rig.Variant.Remote;
        readonly List<CameraSlot> commanders = new List<CameraSlot>();
        readonly SosnaScopeCanvas scopeCanvas = new SosnaScopeCanvas();
        ReticleSO dayDisplay, tvDisplay;
        readonly ReticleLight dayLight = new ReticleLight();
        Vehicle lockedTarget;
        float lockLostTime;
        Vector3 lockLocalPoint, lockLastSetAim, lockLastCenter, lockVelocity;
        float lockLastCenterTime;
        bool lockVelValid;
        Vector3 lockVisualVelocity;
        bool lockVisualValid;
        bool lockOrigPointStab, lockOrigInertiaVertical, lockOrigCounterMotion, lockOrigHorizontalOnly, leadFlagsCaptured;
        Vector3 referenceVelocity;
        bool holdingCommanderPoint;
        Vector3 commanderPoint, commanderForward;
        CameraSlot selectedSight;
        SlewableTurret sightTurret;
        float viewMin = -6f, viewMax = 14f;
        Transform pitchFrame;
        readonly SosnaTargetBox targetBox = new SosnaTargetBox();
        readonly List<PostProcessVolume> thermalVolumes = new List<PostProcessVolume>();
        readonly List<PostProcessVolume> replacedNightVolumes = new List<PostProcessVolume>();
        struct RenderState
        {
            internal ShadowCastingMode Shadow;
            internal bool Off;
        }

        readonly Dictionary<Renderer, RenderState> hidden = new Dictionary<Renderer, RenderState>();
        readonly HashSet<Camera> renderPasses = new HashSet<Camera>();
        Renderer[] vehicleRenderers;
        Transform frame, laser;
        UsableOptic day, night;
        FireControlSystem fcs;
        bool installed, failed;
        float born, nextRenderScan;
        int hiddenFrame = -1;
        Vehicle vehicle;
        Transform guidanceAim;
        WeaponSystem mainWeapon;
        bool ownershipKnown, wasPlayerOwned;
        Transform stableSightRoot;
        FireControlSystem commanderOverride;
        static SosnaFireControl commanderOwner;
        static readonly FieldInfo AimOverrideFrames = typeof(FireControlSystem).GetField("_aimOverrideFrameBuffer", Private);
        static readonly MethodInfo SetOverriding = typeof(FireControlSystem).GetProperty("IsOverridingNow").GetSetMethod(true);
        internal void IsolateGunnerSlots()
        {
            if (stableSightRoot == null)
            {
                stableSightRoot = new GameObject("BVM stabilized sight roots").transform;
                stableSightRoot.SetParent(transform, false);
            }

            foreach (var optic in new[]
            {
                day,
                night
            })
                if (optic != null && optic.slot != null)
                {
                    var pupil = optic.slot.transform;
                    if (pupil.GetComponentsInChildren<WeaponSystem>(true).Length != 0 || pupil.GetComponentsInChildren<AimablePlatform>(true).Length != 0)
                        throw new InvalidOperationException("Optic slot contains a weapon mount; refusing to reparent it");
                    pupil.SetParent(stableSightRoot, true);
                    optic.Transform = pupil;
                }

        }

        void Update()
        {
            if (!installed || failed)
                return;
            if (wasPlayerOwned || IsPlayerVehicle())
            {
                RefreshPitchLimits();
                UpdateGunnerPose();
            }
            else
                ownershipKnown = true;
        }

        internal void UpdateGunnerPose()
        {
            SynchronizeOwnership();
            Place(day, DayWindow + WindowNormal * .035f);
            Place(night, ThermalWindow + WindowNormal * .035f);
            StabilizeView(day);
            StabilizeView(night);
            var camera = CameraManager.MainCam;
            var active = CameraSlot.ActiveInstance;
            if (camera != null && active != null && (active == day.slot || active == night.slot) && camera.transform.parent == active.transform && CanAlignPupil(CameraManager.Instance != null ? CameraManager.Instance.CameraFollow : null))
            {
                camera.transform.localRotation = Quaternion.identity;
                camera.transform.localPosition = Vector3.zero;
            }
        }

        static readonly FieldInfo CameraSuspended = typeof(GHPC.Camera.BufferedCameraFollow).GetField("suspendMovement", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static bool CanAlignPupil(GHPC.Camera.BufferedCameraFollow follow)
        {
            return follow == null || CameraSuspended != null && (bool)CameraSuspended.GetValue(follow);
        }

        internal bool IsInstalled
        {
            get
            {
                return installed;
            }
        }

        internal FireControlSystem MainFireControl => fcs;

        internal AimablePlatform MainGunPlatform
        {
            get
            {
                if (!installed || fcs == null || fcs.Mounts == null)
                    return null;
                for (int i = fcs.Mounts.Length - 1; i >= 0; --i)
                {
                    var mount = fcs.Mounts[i];
                    if (mount != null && mount.Transform != null && mount != fcs.TurretPlatform)
                        return mount;
                }

                return null;
            }
        }

        internal bool IsScopeRendering
        {
            get
            {
                return ScopeView();
            }
        }

        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static SosnaFireControl Arm(Vehicle vehicle, ExteriorRig rig)
        {
            if (vehicle.TryGetComponent<SosnaFireControl>(out var existing))
                return existing;
            var control = vehicle.gameObject.AddComponent<SosnaFireControl>();
            control.vehicle = vehicle;
            control.rig = rig;
            control.born = Time.time;
            return control;
        }

        // Native FLIR matches horizontal FOV. A 16:9 target on a 4:3 display
        // leaves unrendered strips at the top and bottom of the sight glass.
        static int SensorWidth()
        {
            float aspect = Screen.width / Mathf.Max(1f, Screen.height);
            return Mathf.Clamp(2 * Mathf.CeilToInt(540f * aspect), 2, 1920);
        }

        void OnEnable()
        {
            Camera.onPreCull += BeforeRender;
            Camera.onPreRender += BeforeDraw;
            Camera.onPostRender += AfterRender;
            CameraSlot.ActiveInstanceChanged += OnSlotChanged;
        }

        void OnDisable()
        {
            Camera.onPreCull -= BeforeRender;
            Camera.onPreRender -= BeforeDraw;
            Camera.onPostRender -= AfterRender;
            CameraSlot.ActiveInstanceChanged -= OnSlotChanged;
            scopeCanvas.Hide();
            StopCommanderSight();
            ReleaseLock("disabled");
            ReleaseCommander();
            RestoreRendering();
            foreach (var volume in thermalVolumes)
                if (volume != null)
                    volume.enabled = false;
        }

        void LateUpdate()
        {
            if (hidden.Count > 0 && hiddenFrame != Time.frameCount)
                RestoreRendering();
            if (failed)
                return;
            if (!installed)
            {
                if (Time.time - born < .1f)
                    return;
                frame = rig["bone_turret"].joint;
                var optics = GetComponentsInChildren<UsableOptic>(true);
                day = optics.FirstOrDefault(o => o.FCS != null && o.slot != null && o.slot.name.StartsWith("1G42", StringComparison.Ordinal) && o.slot.LinkedNightSight != null);
                if (day != null)
                    night = optics.FirstOrDefault(o => o.slot == day.slot.LinkedNightSight);
                if (frame == null || day == null || night == null)
                {
                    if (Time.time - born > 30f)
                    {
                        failed = true;
                        MelonLoader.MelonLogger.Msg("[SOSNA] Missing native gunner slots or new turret frame; original sights retained");
                    }

                    return;
                }

                try
                {
                    Install();
                    installed = true;
                    if (MelonLoader.MelonDebug.IsEnabled())
                        MelonLoader.MelonLogger.Msg(Remote ? "[T80BVRM] installed 1G46 day/thermal, commander day/thermal, tracking off" : "[SOSNA] installed day=day_NOFOV gunnerThermal=TV_nofov commanderDayNVSlots=" + commanders.Count + " ownerScoped=1");
                }
                catch (Exception e)
                {
                    failed = true;
                    MelonLoader.MelonLogger.Msg("[SOSNA] installation failed: " + e);
                    return;
                }
            }

            if (!IsPlayerVehicle())
            {
                if (wasPlayerOwned)
                    SynchronizeOwnership();
                return;
            }

            var shotInput = PlayerInput.Instance;

            var active = CameraSlot.ActiveInstance;
            AlignCommander();
            bool commanderView = CommanderView(CameraManager.Instance?.CameraFollow);
            if (!commanderView && commanderOverride != null)
                GiveBack();
            // BufferedCameraFollow consumes mouse input in LateUpdate, after
            // PlayerInput.Update. Commit the actual displayed pose before the
            // next frame can fire. A lock owns its own point below.
            if (commanderView && commanderOverride == fcs)
                AimCommander(shotInput);
            if (lockedTarget != null)
                UpdateReferenceVelocity();
            if (!Remote) UpdateLockTracking();
            ClampAimLimits();
            if (lockedTarget != null && fcs != null)
                lockLastSetAim = fcs.AimPoint;
            UpdateGunnerPose();
            // Never let the old optic's LookAt drive the weapon mounts back
            // from a camera transform parented to that same moving weapon.
            bool rendering = ScopeView();
            bool showThermal = rendering && active.VisionType == NightVisionType.Thermal;
            RefreshLaserPose(fcs);
            if (showThermal)
            {
                var thermal = GHPC.Thermals.FLIRCamera.Instance;
                if (thermal != null)
                {
                    active.FLIRWidth = SensorWidth();
                    thermal.WidthOverride = active.FLIRWidth;
                    thermal.HeightOverride = 1080;
                    thermal.TextureFiltering = FilterMode.Bilinear;
                    thermal.DoMechanicalScan = false;
                }
            }

            foreach (var volume in thermalVolumes)
                if (volume != null)
                    volume.enabled = showThermal;
            if (OwnSlot(active) && active.VisionType == NightVisionType.Thermal)
                foreach (var volume in replacedNightVolumes)
                    if (volume != null)
                        volume.enabled = false;
            if (!Remote && showThermal && lockedTarget == null && !vehicle.Neutralized)
                targetBox.Scan(CameraManager.MainCam, vehicle);
            else
                targetBox.Clear();
            if (Time.time >= nextRenderScan)
            {
                nextRenderScan = Time.time + 2f;
                vehicleRenderers = GetComponentsInChildren<Renderer>(true).Where(IsVehicleMesh).ToArray();
            }

            if (isActiveAndEnabled)
                UpdateScopeCanvas();
        }

        void Install()
        {
            string folder = Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", rig.Variant.Key, "Sights");

            // Parse before touching the working native sights.
            var dayTree = Remote ? SosnaReticle.Build(Path.Combine(folder, "1g46_day.blk"), false, day.reticleMesh.reticleSO, name: "BVRM_1G46_day") :
                SosnaReticle.Build(Path.Combine(folder, "sosna_day_NOFOV.blk"), false, day.reticleMesh.reticleSO);
            var tvTree = Remote ? SosnaReticle.Build(Path.Combine(folder, "1g46_tv.blk"), true, day.reticleMesh.reticleSO, name: "BVRM_1G46_thermal") :
                SosnaReticle.Build(Path.Combine(folder, "sosna_u_TV_nofov.blk"), true, day.reticleMesh.reticleSO);
            fcs = day.FCS;
            CameraSlot donor = null;
            dayDisplay = dayTree;
            tvDisplay = tvTree;
            ConfigureOptic(day);
            ConfigureOptic(night);
            typeof(CameraSlot).GetProperty("FovIndex").GetSetMethod(true).Invoke(night.slot, new object[] { 0 });
            day.slot.DefaultFov = Remote ? 14f : 12f;
            day.slot.OtherFovs = Remote ? new[] { 8f, 4f } : new[]
            {
                4f
            };
            day.slot.fovAspect = false;
            typeof(CameraSlot).GetProperty("FovIndex").GetSetMethod(true).Invoke(day.slot, new object[] { 0 });
            day.slot.NightSightAtNightOnly = false;
            day.slot.LinkedNightSight = night.slot;
            night.slot.LinkedDaySight = day.slot;
            night.slot.IsLinkedNightSight = true;
            night.RegisterAtStart = false;
            ApplyReticle(day, dayTree);
            ApplyReticle(night, tvTree);
            MakeThermal(night.slot, night, donor);
            BindCommander();
            fcs.ReferenceTransform = day.slot.transform;
            fcs.AuthoritativeOptic = null;
            fcs.WeaponAuthoritative = false;
            laser = new GameObject(rig.Variant.Key + " laser origin").transform;
            laser.SetParent(frame, false);
            fcs.LaserOrigin = laser;
            guidanceAim = new GameObject(rig.Variant.Key + " guidance LOS").transform;
            guidanceAim.SetParent(transform, false);
            foreach (var guidance in GetComponentsInChildren<MissileGuidanceUnit>(true))
                BindGuidance(guidance);
            fcs.LaserAim = LaserAimMode.Reference;
            fcs.SuperelevateWeapon = true;
            fcs.SuperleadWeapon = true;
            fcs.RefreshAimOnAmmoChange = true;
            fcs.RecordTraverseRateBuffer = true;
            fcs.TraverseBufferSeconds = 1;
            fcs.DynamicLead = true;
            fcs.InertialCompensation = false;
            // GHPC's doTrackingUpdate adds its own point-stab counter-motion
            // angular rate (PointStabAffectsLead) and vertical inertia rate on
            // top of _lastAngleAdjust. We inject the target-relative velocity
            // for a target lock, so those extras must be off ONLY while locked
            // (double-counting own motion is what made moving-vs-moving miss).
            // Keep the native values for manual aiming and restore them on
            // unlock.
            if (!leadFlagsCaptured)
            {
                lockOrigPointStab = GetPrivateBool(fcs, "PointStabAffectsLead");
                lockOrigInertiaVertical = GetPrivateBool(fcs, "InertiaLeadIncludesVertical");
                lockOrigCounterMotion = GetPrivateBool(fcs, "_counterMotionLeadAlwaysOn");
                lockOrigHorizontalOnly = GetPrivateBool(fcs, "_horizontalLeadOnly");
                leadFlagsCaptured = true;
            }

            fcs.ImperfectFixedRangePointStab = false;
            fcs.ImperfectDeltaD = false;
            fcs.UseDeltaD = true;
            fcs.PointStabIncludesVertical = true;
            fcs.EnableRangeInterpolation = false;
            fcs.RangeInterpolationSmoothTime = .03f;
            fcs.MaxLaserRange = 5000;
            fcs.RegisteredRangeLimits = new Vector2(25, 5000);
            fcs.RangeGranularity = 0;
            SetPrivate(fcs, "_originalRangeLimits", new Vector2(25, 5000));
            if (fcs.CurrentRange < 25)
            {
                SetPrivate(fcs, "_currentRange", 800f);
                fcs.TargetRange = 800;
                SetPrivate(fcs, "<DefaultRange>k__BackingField", 800f);
            }

            if (fcs.UseDeltaD && !fcs.ActiveDeltaD)
                SosnaManualRange.ActiveDeltaD.SetValue(fcs, true);
            // Accurate Delta-D holds AimPoint. Vector-mode input updates only
            // AimWorldVector, so the following native update undoes every input.
            // Use point-mode input with point-mode stabilization as one system.
            fcs.CurrentStabMode = StabilizationMode.WorldPoint;
            var initialDirection = fcs.AimWorldVector.sqrMagnitude > .01f ? fcs.AimWorldVector.normalized : PhysicalGunDirection();
            SetPrivate(fcs, "<AimPoint>k__BackingField", day.slot.transform.position + initialDirection * fcs.CurrentRange);
            SetPrivate(fcs, "_originalSuperelevationMode", true);
            SetPrivate(fcs, "_originalSuperleadMode", true);
            SetPrivate(fcs, "_originalMainOpticAlign", OpticAlignment.Fixed);
            SetPrivate(fcs, "_fixParallaxForVectorMode", true);
            ConfigureFireGate();
            IsolateGunnerSlots();
            SosnaDefaultSight.Refresh(day.slot);
            vehicleRenderers = GetComponentsInChildren<Renderer>(true).Where(IsVehicleMesh).ToArray();
            var active = CameraSlot.ActiveInstance;
            selectedSight = OwnSlot(active) ? active : null;
            if (OwnSlot(active) && CameraManager.Instance != null)
            {
                if (active.VisionType == NightVisionType.Thermal && GHPC.Thermals.FLIRCamera.Instance != null)
                    CameraSlot.SetActiveSlot(active);
                CameraManager.Instance.UpdateLightMode(active.VisionType);
                active.ForceUpdateFov();
            }

        }

        internal void ConfigureFireGate()
        {
            // Keep the existing mount-based behaviour for AI-controlled vehicles.
            fcs.FireGateOverrideTransform = null;
            if (fcs.Mounts != null && fcs.Mounts.Length > 0)
                fcs.GatedAimablePlatforms = fcs.Mounts.Where(m => m != null).ToArray();
        }

        void ConfigureOptic(UsableOptic optic)
        {
            SetPrivate(optic, "_waitLaser", new WaitForSeconds(.15f));
            optic.RangeBlinkInterval = .1f;
            optic.OverrideRangeLimits = new Vector2(25, 5000);
            SetPrivate(optic, "<HasOverrideRangeLimits>k__BackingField", true);
            optic.Alignment = OpticAlignment.Fixed;
            optic.RotateElevation = false;
            optic.RotateAzimuth = false;
            optic.Mounts = new AimablePlatform[0];
            optic.UseRotationForShake = false;
            optic.CantCorrect = false;
            optic.LevelTransform = frame;
            optic.ForceHorizontalReticleAlign = true;
            optic.slot.NightSightAtNightOnly = false;
            optic.slot.VibrationShakeMultiplier = 0;
            optic.slot.AdditiveJiggler = null;
            if (optic == day)
                optic.slot.VibrationBlurScale = 0f;
            if (optic == night)
            {
                optic.LocalElevationLimits = day.LocalElevationLimits;
                optic.LocalAzimuthLimits = day.LocalAzimuthLimits;
                optic.CantCorrectMaxSpeed = day.CantCorrectMaxSpeed;
            }
        }

        void StabilizeView(UsableOptic optic)
        {
            optic.Alignment = OpticAlignment.Fixed;
            var direction = wasPlayerOwned ? SightDirection(optic.slot.transform.position) : PhysicalGunDirection();
            if (direction.sqrMagnitude > .01f)
                optic.slot.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (wasPlayerOwned)
                ClampViewPitch(optic.slot.transform);
        }

        internal bool IsDaySlot(CameraSlot slot) => day != null && slot == day.slot;
        internal bool IsGunnerOpticActive
        {
            get
            {
                var slot = CameraSlot.ActiveInstance;
                return slot != null && (slot == day?.slot || slot == night?.slot) && ScopeView();
            }
        }

        // Keep the gunner-only HUD predicate separate. Neither the commander
        // observation camera nor an arbitrary interior slot is a firing sight.
        internal bool IsFiringSightActive
        {
            get
            {
                var slot = CameraSlot.ActiveInstance;
                if (!enabled || failed || slot == null || !IsPlayerVehicle() || !ScopeView() || !CanAim(PlayerInput.Instance))
                    return false;
                if (commanders.Contains(slot))
                    return HasControl;
                // A slot can remain selected while the camera has detached.
                return CameraManager.MainCam.transform.parent == slot.transform && CanAlignPupil(CameraManager.Instance?.CameraFollow) && (slot == day.slot || slot == night.slot);
            }
        }

        internal Vector3 PhysicalGunDirection()
        {
            if (mainWeapon == null || mainWeapon.MuzzleIdentity == null)
                mainWeapon = fcs.LinkedWeaponSystems?.FirstOrDefault(w => w != null && w.MuzzleIdentity != null);
            return mainWeapon != null ? mainWeapon.MuzzleIdentity.forward : frame.forward;
        }

        bool IsPlayerVehicle() => PlayerInput.Instance != null && PlayerInput.Instance.CurrentPlayerUnit == (vehicle != null ? vehicle : vehicle = GetComponent<Vehicle>());
        Vector3 SightDirection(Vector3 origin)
        {
            if (!fcs.StabsActive)
                return PhysicalGunDirection();
            if (fcs.CurrentStabMode == StabilizationMode.WorldPoint && fcs.ActiveDeltaD)
            {
                var direction = fcs.AimPoint - origin;
                if (direction.sqrMagnitude > 1f)
                    return direction;
            }

            return fcs.AimWorldVector;
        }

        internal void SynchronizeOwnership()
        {
            bool owned = IsPlayerVehicle();
            if (owned && (!ownershipKnown || !wasPlayerOwned))
            {
                var optic = CameraSlot.ActiveInstance == night.slot ? night : day;
                fcs.ReferenceTransform = optic.slot.transform;
                // Keep the new vehicle's current sight direction and discard
                // pending input and the AI's previous tracking correction.
                var direction = fcs.StabsActive && fcs.AimWorldVector.sqrMagnitude > .5f ? fcs.AimWorldVector : PhysicalGunDirection();
                fcs.ZeroOutLead();
                SetPrivate(fcs, "_trackingEnabled", false);
                SetPrivate(fcs, "_leadUpdatesLocked", false);
                SetPrivate(fcs, "_lastAngleAdjust", Vector2.zero);
                SetPrivate(fcs, "_laseQueued", false);
                AimOverrideFrames.SetValue(fcs, 0);
                SetOverriding.Invoke(fcs, new object[] { false });
                if (fcs.StabsActive)
                    fcs.SetAimWorldPosition(optic.slot.transform.position + direction * fcs.CurrentRange);
                else
                    fcs.SetAimVector(direction, true);
            }

            if (!owned && wasPlayerOwned)
            {
                selectedSight = null;
                waitForRelease = false;
                SetPrivate(fcs, "_laseQueued", false);
                scopeCanvas.Hide();
                targetBox.Clear();
                foreach (var volume in thermalVolumes)
                    if (volume != null)
                        volume.enabled = false;
                StopCommanderSight();
                ReleaseLock("lost vehicle");
                ReleaseCommander();
                fcs.ReferenceTransform = day.slot.transform;
            }

            wasPlayerOwned = owned;
            ownershipKnown = true;
        }

        internal static SosnaFireControl CommanderControl(NativeCameraFollow follow = null)
        {
            var slot = CameraSlot.ActiveInstance;
            if (slot == null)
                return null;
            var control = slot.GetComponentInParent<SosnaFireControl>(true);
            return control != null && control.CommanderView(follow ?? CameraManager.Instance?.CameraFollow) ? control : null;
        }

        bool CommanderView(NativeCameraFollow follow)
        {
            var slot = CameraSlot.ActiveInstance;
            if (!enabled || !installed || failed || slot == null || !commanders.Contains(slot) || !commanderEnabled || (!Remote && slot.VisionType == NightVisionType.Thermal) || follow == null || !follow.IsCommanderMode || follow.UsingBinoculars || follow.IsInFreeFlyMode || CanAlignPupil(follow) || AarController.InAar || AarController.ShowXray)
                return false;
            var camera = CameraManager.MainCam;
            if (camera == null || camera != follow.BufferedCamera || follow.TargetObject != slot.transform)
                return false;
            return true;
        }

        void OnSlotChanged(CameraSlot slot)
        {
            // Lase() queues the ray until the native LateUpdate. If the player
            // left this sight in between, never cast that request from a new one.
            if (installed && fcs != null && IsPlayerVehicle() && selectedSight != null && selectedSight != slot)
                SetPrivate(fcs, "_laseQueued", false);
            if (commanderEnabled && !changingSlot && !commanders.Contains(slot))
                StopCommanderSight();
            if (commanderEnabled && !changingSlot && slot && selectedSight && slot != selectedSight &&
                commanders.Contains(slot) && commanders.Contains(selectedSight))
                ZoomIndex.SetValue(slot, Mathf.Clamp(selectedSight.FovIndex, 0, slot.OtherFovs.Length));
            else
                holdingCommanderPoint = false;
            selectedSight = OwnSlot(slot) ? slot : null;
            scopeCanvas.Bookmark.Clear();
            ReleaseLock("slot changed");
            if (commanderOverride != null && !commanders.Contains(slot))
                ReleaseCommander();
            if (!installed || fcs == null || !IsPlayerVehicle() || !OwnSlot(slot) || commanders.Contains(slot))
                return;
            // A traverse history in the previous camera's coordinate system
            // must not shift a newly selected view's first measured point.
            fcs.ZeroOutLead();
            SetPrivate(fcs, "_lastAngleAdjust", Vector2.zero);
            RefreshLaserPose(fcs);
        }

        internal void ReleaseCommander()
        {
            takeoverRequested = false;
            holdingCommanderPoint = false;
            if (commanderOwner == this)
                commanderOwner = null;
            if (commanderOverride != null)
            {
                AimOverrideFrames.SetValue(commanderOverride, 0);
                SetOverriding.Invoke(commanderOverride, new object[] { false });
                commanderOverride = null;
            }

            if (installed && fcs != null && day != null && night != null)
            {
                var optic = CameraSlot.ActiveInstance == night.slot ? night : day;
                var reference = optic.slot.transform;
                fcs.ReferenceTransform = reference;
                if (commanders.Any(slot => slot != null && slot.PairedOptic != null && slot.PairedOptic == fcs.MainOptic))
                    fcs.NotifyActiveOpticChanged(optic);
                if (laser != null)
                    laser.SetPositionAndRotation(reference.position, reference.rotation);
            }
        }

        internal static void ReleaseInactiveCommander()
        {
            if (commanderOwner != null)
                commanderOwner.ReleaseCommander();
        }

        internal void RefreshLaserPose(FireControlSystem system)
        {
            if (!installed || system == null || system != fcs || laser == null || day == null || night == null)
                return;
            var active = CameraSlot.ActiveInstance;
            var camera = CameraManager.MainCam;
            if (camera != null && commanderOverride == fcs && IsPlayerVehicle() && CommanderView(CameraManager.Instance?.CameraFollow))
            {
                AlignCommander();
                ClampViewPitch(camera.transform);
                laser.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                fcs.ReferenceTransform = laser;
                return;
            }

            Transform reference;
            {
                var optic = active == night.slot ? night : day;
                Place(optic, optic == night ? ThermalWindow + WindowNormal * .035f : DayWindow + WindowNormal * .035f);
                reference = optic.slot.transform;
                var direction = SightDirection(reference.position);
                if (direction.sqrMagnitude > .01f)
                    reference.rotation = Quaternion.LookRotation(direction, Vector3.up);
                if (wasPlayerOwned)
                    ClampViewPitch(reference);
            }

            fcs.ReferenceTransform = reference;
            laser.SetPositionAndRotation(reference.position, reference.rotation);
        }

        internal void BindGuidance(MissileGuidanceUnit guidance)
        {
            if (guidanceAim == null)
                return;
            guidance.AimElement = guidanceAim;
            guidance.ResetAimOnLaunch = false;
        }

        internal void RefreshGuidancePose(MissileGuidanceUnit guidance)
        {
            if (!installed || guidanceAim == null || guidance.AimElement != guidanceAim)
                return;
            var active = CameraSlot.ActiveInstance;
            var optic = active == night.slot ? night : day;
            var reference = optic.slot.transform;
            Place(optic, optic == night ? ThermalWindow + WindowNormal * .035f : DayWindow + WindowNormal * .035f);
            if (HasControl && IsPlayerVehicle())
                reference = CameraManager.MainCam.transform;
            var direction = SightDirection(reference.position);
            if (direction.sqrMagnitude > .01f)
                guidanceAim.SetPositionAndRotation(reference.position, Quaternion.LookRotation(direction, Vector3.up));
        }

        bool CanAim(PlayerInput input)
        {
            if (input == null || !input.AllowPlayerStrictLiveInput || !input.PlayerCanControlGunnerNow || fcs == null || fcs.FcsFault || vehicle == null || vehicle.Neutralized || input.CurrentPlayerUnit != vehicle)
                return false;
            var crew = input.CurrentPlayerCrewBrain;
            var weapons = crew?.WeaponsModule;
            return weapons?.ActiveWeapon != null && weapons.ActiveWeapon.FCS == fcs && !crew.Suspended && !crew.Incapacitated && !weapons.AimLockedOutManually && !weapons.BusyRestocking;
        }

        internal void RememberCommanderPoint()
        {
            if (commanderOverride != fcs || commanderOwner != this || fcs.ReferenceTransform != laser || !fcs.UseDeltaD || !IsFiringSightActive)
                return;
            commanderPoint = fcs.AimPoint;
            commanderForward = laser.forward;
            holdingCommanderPoint = true;
        }

        internal void AimCommander(GHPC.Player.PlayerInput input)
        {
            if (!takeoverRequested || !CanAim(input) || !CommanderView(CameraManager.Instance?.CameraFollow))
            {
                if (commanderOverride != null)
                    ReleaseCommander();
                return;
            }

            var weapons = input.CurrentPlayerCrewBrain.WeaponsModule;
            commanderOverride = fcs;
            commanderOwner = this;
            RefreshLaserPose(fcs);
            var paired = CameraSlot.ActiveInstance.PairedOptic;
            if (paired != null && fcs.MainOptic != paired)
                fcs.NotifyActiveOpticChanged(paired);
            weapons.NotifyAimOverride(weapons.ActiveWeapon.Role);
            if (lockedTarget != null)
                return;
            // The native free-look input uses an intermediate cursor point.
            // Project the actual reticle at the range accepted by GHPC, using
            // the same origin as DoLase. Keep crew restrictions and mount slew.
            if (!fcs.StabsActive || fcs.CurrentStabMode != StabilizationMode.WorldPoint || fcs.CurrentRange <= 0f)
            {
                holdingCommanderPoint = false;
                weapons.SetAimVector(weapons.ActiveWeapon.Role, laser.forward);
                return;
            }

            bool pointMode = fcs.ActiveDeltaD && !fcs.IsInManualMode;
            if (!pointMode)
                holdingCommanderPoint = false;
            // Translation with no change of look direction must leave the last
            // ranged point in world space. A deliberate pan selects a new point.
            var toPoint = commanderPoint - laser.position;
            if (holdingCommanderPoint && (laser.forward - commanderForward).sqrMagnitude < 1e-12f && Vector3.Dot(toPoint, laser.forward) >= Mathf.Max(1f, fcs.RegisteredRangeLimits.x) && !LimitDirection(toPoint, out _))
            {
                var view = CameraManager.MainCam.transform;
                view.rotation = Quaternion.LookRotation(toPoint, Vector3.up);
                laser.rotation = view.rotation;
            }
            else
                commanderPoint = laser.position + laser.forward * fcs.CurrentRange;
            commanderForward = laser.forward;
            holdingCommanderPoint = pointMode;
            weapons.SetAimPosition(weapons.ActiveWeapon.Role, commanderPoint);
        }

        static void SetPrivate(object obj, string name, object value)
        {
            var field = obj.GetType().GetField(name, Private);
            if (field != null)
                field.SetValue(obj, value);
        }

        static bool GetPrivateBool(object obj, string name)
        {
            var field = obj.GetType().GetField(name, Private);
            if (field == null)
                return false;
            var value = field.GetValue(obj);
            return value is bool && (bool)value;
        }

        static void ApplyReticle(UsableOptic optic, ReticleSO tree)
        {
            var extra = typeof(UsableOptic).GetField("AdditionalReticleMeshes", Private);
            var previous = extra.GetValue(optic) as ReticleMesh[];
            if (previous != null)
                foreach (var mesh in previous)
                    if (mesh != null && mesh != optic.reticleMesh)
                        mesh.gameObject.SetActive(false);
            extra.SetValue(optic, new ReticleMesh[0]);
            SosnaReticle.Apply(optic.reticleMesh, tree);
            SuppressNativeReticle(optic.reticleMesh);
        }

        static Mesh emptyReticle;
        static void SuppressNativeReticle(ReticleMesh mesh)
        {
            // UsableOptic can re-enable its renderer during activation. Keep its
            // alignment/light machinery, but give that renderer no drawable geometry.
            var renderer = mesh.GetComponent<SkinnedMeshRenderer>();
            if (!emptyReticle)
                emptyReticle = new Mesh { name = "T80BVM overlay" };
            renderer.sharedMesh = emptyReticle;
            renderer.enabled = false;
            renderer.forceRenderingOff = true;
        }

        void MakeThermal(CameraSlot slot, UsableOptic optic, CameraSlot donor)
        {
            foreach (var volume in slot.GetComponentsInChildren<PostProcessVolume>(true))
                if (!thermalVolumes.Contains(volume) && !replacedNightVolumes.Contains(volume))
                {
                    volume.enabled = false;
                    replacedNightVolumes.Add(volume);
                }

            slot.VisionType = NightVisionType.Thermal;
            slot.DefaultFov = Remote ? 10f : 6.75f;
            slot.OtherFovs = Remote ? new[] { 5f, 2.5f } : new[]
            {
                2.25f,
                1.125f
            };
            slot.fovAspect = false;
            slot.AllowFreeZoom = true;
            slot.WrapFovLevels = false;
            slot.NightSightAtNightOnly = false;
            slot.OverrideFLIRResolution = true;
            slot.FLIRWidth = SensorWidth();
            slot.FLIRHeight = 1080;
            slot.FLIRFilterMode = FilterMode.Bilinear;
            slot.FLIRBlitMaterialOverride = null;
            slot.SpriteType = CameraSpriteManager.SpriteType.DefaultScope;
            slot.BaseBlur = 0;
            slot.VibrationBlurScale = 0;
            slot.VibrationShakeMultiplier = 0;
            slot.AdditiveJiggler = null;
            slot.CanToggleFlirPolarity = true;
            slot.DoMechanicalFLIR = false;
            if (optic != null)
            {
                if (optic.post != null)
                    optic.post.enabled = false;
                if (optic.AltNightPost != null)
                    optic.AltNightPost.enabled = false;
                foreach (var volume in optic.postAdditional ?? new PostProcessVolume[0])
                    if (volume != null)
                        volume.enabled = false;
                optic.post = null;
                optic.AltNightPost = null;
                optic.postAdditional = new PostProcessVolume[0];
            }
        // Use the native default FLIR pass. Scene donors can be modified by
        // unrelated mods and can carry green intensifier tint or low resolution.
        }

        void Place(UsableOptic optic, Vector3 source)
        {
            // Preserve native stabilized rotation; only relocate the entrance pupil.
            var position = Position(optic.slot, source);
            var camera = optic.slot.transform;
            if (optic.Transform != null && camera != optic.Transform && camera.IsChildOf(optic.Transform))
                optic.Transform.position = position;
            camera.position = position;
            if (optic.Transform != null && camera != optic.Transform && !camera.IsChildOf(optic.Transform))
                optic.Transform.position = position;
        }

        Vector3 Position(CameraSlot slot, Vector3 source)
        {
            var node = rig[commanders.Contains(slot) ? "bone_mg_aa_h_01" : "bone_turret"];
            return node.joint.TransformPoint(Quaternion.Inverse(node.basis) * (source - node.pivot));
        }

        bool OwnSlot(CameraSlot slot)
        {
            return slot != null && (day != null && slot == day.slot || night != null && slot == night.slot || (commanderEnabled && commanders.Contains(slot)));
        }

        bool ScopeView()
        {
            var slot = CameraSlot.ActiveInstance;
            var main = CameraManager.MainCam;
            if (!installed || !OwnSlot(slot) || main == null || AarController.InAar || AarController.ShowXray)
                return false;
            var manager = CameraManager.Instance;
            if (manager != null && manager.CameraFollow != null && (manager.CameraFollow.UsingBinoculars || manager.CameraFollow.IsInFreeFlyMode))
                return false;
            if (commanders.Contains(slot))
                return CommanderView(manager?.CameraFollow);
            if (manager != null && !slot.AllowFreeLook && !manager.ExteriorMode)
                return true;
            // A selected slot can remain set while the player camera is detached
            // or observing externally. Selection alone is not an optic render.
            return (main.transform.position - slot.transform.position).sqrMagnitude < .64f;
        }

        static bool IsVehicleMesh(Renderer r)
        {
            // A UsableOptic may contain window/housing meshes as well as the
            // reticle. Excluding its entire subtree leaves glass in the eye.
            return r != null && (r is MeshRenderer || r is SkinnedMeshRenderer) && r.GetComponentInParent<ReticleMesh>() == null && r.GetComponentInParent<Canvas>() == null;
        }

        static bool TransparentSurface(Renderer r)
        {
            return r.sharedMaterials.Any(m => m != null && (m.renderQueue >= 2450 || m.GetTag("RenderType", false, "").IndexOf("Transparent", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        void BeforeDraw(Camera camera)
        {
            if (!renderPasses.Contains(camera))
                return;
            // Optic/native view scripts can update renderer state between
            // culling and drawing. Reassert only the currently scoped pass.
            foreach (var pair in hidden)
                if (pair.Key != null)
                {
                    if (pair.Value.Shadow == ShadowCastingMode.Off || TransparentSurface(pair.Key))
                        pair.Key.forceRenderingOff = true;
                    else
                        pair.Key.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }

            foreach (var optic in new[]
            {
                day,
                night
            })
                if (optic != null && optic.reticleMesh != null)
                {
                    var r = optic.reticleMesh.GetComponent<Renderer>();
                    if (r != null)
                        r.forceRenderingOff = true;
                }
        }

        void BeforeRender(Camera camera)
        {
            // The cupola looks out over the actual roof. Hiding the whole
            // vehicle here is only appropriate for the gunner's enclosed optics.
            if (commanderEnabled || !ScopeView())
                return;
            var flir = GHPC.Thermals.FLIRCamera.Instance;
            if (camera != CameraManager.MainCam && (flir == null || camera != flir.GetComponent<Camera>()))
                return;
            if (hidden.Count > 0 && hiddenFrame != Time.frameCount)
                RestoreRendering();
            hiddenFrame = Time.frameCount;
            if (!renderPasses.Add(camera))
                return;
            if (vehicleRenderers == null)
                return;
            // Keep the shadow caster present during all passes. Toggling
            // forceRenderingOff also toggled shadows and caused visible pops.
            foreach (var renderer in vehicleRenderers)
                if (renderer != null)
                {

                    if (!hidden.ContainsKey(renderer))
                        hidden.Add(renderer, new RenderState { Shadow = renderer.shadowCastingMode, Off = renderer.forceRenderingOff });
                    if (hidden[renderer].Shadow == ShadowCastingMode.Off || TransparentSurface(renderer))
                        renderer.forceRenderingOff = true;
                    else
                        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
        }

        void AfterRender(Camera camera)
        {
            if (renderPasses.Remove(camera) && renderPasses.Count == 0)
                RestoreRendering();
        }

        void RestoreRendering()
        {
            foreach (var pair in hidden)
                if (pair.Key != null)
                {
                    pair.Key.shadowCastingMode = pair.Value.Shadow;
                    pair.Key.forceRenderingOff = pair.Value.Off;
                }

            hidden.Clear();
            renderPasses.Clear();
        }

        void UpdateReferenceVelocity()
        {
            if (fcs == null)
                return;
            // Use exactly the Rigidbody that the firing WeaponSystem adds to
            // the muzzle velocity (GetComponentInParent<Rigidbody>()), not the
            // FCS's own CurrentWeaponSystem, which can differ from the weapon
            // the player actually fires. If the firing weapon has no rigidbody,
            // projectiles get zero platform velocity and we must NOT subtract
            // chassis speed.
            WeaponSystem ws = null;
            var input = PlayerInput.Instance;
            if (input != null && input.CurrentPlayerWeapon != null)
                ws = input.CurrentPlayerWeapon.Weapon;
            if (ws == null)
                ws = fcs.CurrentWeaponSystem;
            if (ws == null && fcs.LinkedWeaponSystems != null && fcs.LinkedWeaponSystems.Length > 0)
                ws = fcs.LinkedWeaponSystems[0];
            Rigidbody rb = ws != null ? ws.GetComponentInParent<Rigidbody>() : null;
            // No low-pass: a rigidbody velocity is already smooth, and the
            // 0.12s lag previously made the lead wrong while accelerating or
            // turning (the exact moving-vs-moving cases that miss).
            referenceVelocity = rb != null ? rb.velocity : Vector3.zero;
        }

        void EngageLock(Vehicle target)
        {
            if (Remote) return;
            holdingCommanderPoint = false;
            UpdateReferenceVelocity();
            lockedTarget = target;
            lockLostTime = 0f;
            lockLocalPoint = Vector3.zero;
            lockVelocity = Vector3.zero;
            lockVelValid = false;
            lockVisualVelocity = Vector3.zero;
            lockVisualValid = false;
            // Cache the point under the reticle in the target's frame. Visible bounds
            // can change with a moving gun, antenna or a switch of mesh LOD.
            var cam = CameraManager.MainCam.transform;
            var chosen = targetBox.AcquisitionPoint;
            if (targetBox.WorldBounds(target, out var bounds))
            {
                float depth = Vector3.Dot(bounds.center - cam.position, cam.forward);
                if (fcs != null && fcs.StabsActive && bounds.Contains(fcs.AimPoint))
                    depth = Vector3.Dot(fcs.AimPoint - cam.position, cam.forward);
                var projected = cam.position + cam.forward * depth;
                if (depth > 0f && bounds.Contains(projected))
                    chosen = projected;
            }
            lockLocalPoint = target.transform.InverseTransformPoint(chosen);
            lockLastCenter = chosen;
            lockLastCenterTime = Time.time;

            if (fcs != null)
            {
                lockLastSetAim = fcs.AimPoint;
                fcs.ZeroOutLead();
                if (MelonLoader.MelonDebug.IsEnabled())
                    MelonLoader.MelonLogger.Msg("[SOSNA_LOCK] engaged lead tracking for " + (target != null ? target.name : "null"));
            }

        }

        void ReleaseLock(string reason)
        {
            if (fcs != null && lockedTarget != null)
                RestoreNativeLeadExtras();
            if (lockedTarget != null)
            {
                if (MelonLoader.MelonDebug.IsEnabled())
                    MelonLoader.MelonLogger.Msg("[SOSNA_LOCK] " + reason + " " + lockedTarget.name);
                if (fcs != null && IsPlayerVehicle())
                {
                    fcs.ZeroOutLead();
                    if (reason == "unlock")
                        RememberCommanderPoint();
                }
            }

            lockedTarget = null;
            lockLostTime = 0f;
            lockVelocity = Vector3.zero;
            lockVelValid = false;
            lockLocalPoint = Vector3.zero;
            lockVisualVelocity = Vector3.zero;
            lockVisualValid = false;
        }

        void UpdateLockTracking()
        {
            if (lockedTarget == null || fcs == null || !installed)
                return;
            if (!IsPlayerVehicle())
            {
                ReleaseLock("lost vehicle");
                return;
            }

            bool gunnerThermal = CameraSlot.ActiveInstance == night?.slot && ScopeView();
            if (lockedTarget.Neutralized || !HasPlayerLock(fcs) || !gunnerThermal)
            {
                ReleaseLock("target or view unavailable");
                return;
            }

            if (!fcs.StabsActive || fcs.CurrentStabMode != StabilizationMode.WorldPoint)
            {
                ReleaseLock("stabilization off");
                return;
            }
            Vector3 center = lockedTarget.transform.TransformPoint(lockLocalPoint);
            float now = Time.time, dt = now - lockLastCenterTime;
            // The target's visible centre movement is the ground truth for the
            // point we keep on the reticle; its Chassis.Rigidbody.velocity is
            // kept only as a cross-check/fallback. AI/non-physical targets can
            // report a rigidbody velocity that does not match their actual
            // on-screen movement.
            var trb = lockedTarget.Chassis != null ? lockedTarget.Chassis.Rigidbody : null;
            Vector3 rbVel = trb != null ? trb.velocity : Vector3.zero;
            if (dt > 0.0001f && dt < 0.5f)
            {
                Vector3 instant = (center - lockLastCenter) / dt;
                if (instant.sqrMagnitude > 250f * 250f)
                    instant = Vector3.zero;
                lockVisualVelocity = Vector3.Lerp(lockVisualVelocity, instant, 1f - Mathf.Exp(-dt / 0.12f));
                lockVisualValid = true;
            }
            else
            {
                lockVisualVelocity = Vector3.zero;
                lockVisualValid = false;
            }

            lockVelocity = lockVisualValid ? lockVisualVelocity : (trb != null ? rbVel : Vector3.zero);
            lockVelValid = lockVisualValid || trb != null;
            lockLastCenter = center;
            lockLastCenterTime = now;
            var reference = fcs.ReferenceTransform;
            if (reference == null)
                return;
            var delta = fcs.AimPoint - lockLastSetAim;
            if (delta.sqrMagnitude > 1e-10f && delta.sqrMagnitude <= 100f)
                center = MoveLock(center, Vector3.ProjectOnPlane(delta, reference.forward));
            fcs.SetAimWorldPosition(center);
            lockLastSetAim = fcs.AimPoint;
        }

        Vector3 MoveLock(Vector3 pivot, Vector3 motion)
        {
            if (!targetBox.WorldBounds(lockedTarget, out var box))
                return pivot;
            var next = box.ClosestPoint(pivot + motion);
            lockLocalPoint = lockedTarget.transform.InverseTransformPoint(next);
            return next;
        }

        void DisableNativeLeadExtras()
        {
            if (fcs == null || !leadFlagsCaptured)
                return;
            SetPrivate(fcs, "PointStabAffectsLead", false);
            SetPrivate(fcs, "InertiaLeadIncludesVertical", false);
            SetPrivate(fcs, "_counterMotionLeadAlwaysOn", false);
            SetPrivate(fcs, "_horizontalLeadOnly", false);
        }

        void RestoreNativeLeadExtras()
        {
            if (fcs == null || !leadFlagsCaptured)
                return;
            SetPrivate(fcs, "PointStabAffectsLead", lockOrigPointStab);
            SetPrivate(fcs, "InertiaLeadIncludesVertical", lockOrigInertiaVertical);
            SetPrivate(fcs, "_counterMotionLeadAlwaysOn", lockOrigCounterMotion);
            SetPrivate(fcs, "_horizontalLeadOnly", lockOrigHorizontalOnly);
        }

        internal bool TryGetLockMotion(out Vector3 motion)
        {
            motion = Vector3.zero;
            if (!HasPlayerLock(fcs) || fcs.CurrentAmmoType == null || fcs.CurrentAmmoType.NoLeadCompensation)
                return false;
            var flight = BallisticComputerRepository.Instance.GetFlightTime(fcs.CurrentAmmoType, Mathf.Max(fcs.CurrentRange, 25f));
            motion = referenceVelocity * flight;
            return true;
        }

        bool HasPlayerLock(FireControlSystem system) => lockedTarget != null && !lockedTarget.Neutralized && installed && system != null && system == fcs && (CameraSlot.ActiveInstance == night?.slot || commanderOverride == fcs) && IsFiringSightActive;
        internal bool TryLockLeadWorldOffset(FireControlSystem system, out Vector3 lead)
        {
            lead = Vector3.zero;
            if (!HasPlayerLock(system))
                return false;
            if (system.CurrentAmmoType == null || system.CurrentAmmoType.NoLeadCompensation)
                return true;
            float range = Mathf.Max(system.CurrentRange, 25f);
            float flight = BallisticComputerRepository.Instance.GetFlightTime(system.CurrentAmmoType, range);
            // GetLeadWorldOffset is subtracted from the weapon aim point.
            // Desired gun point = aim + (Vtarget - Vown) * flight.
            Vector3 relative = (lockVelValid ? lockVelocity : Vector3.zero) - referenceVelocity;
            lead = -relative * flight;
            return true;
        }

        internal bool TryLockLead(FireControlSystem system, out Vector2 adjust)
        {
            adjust = Vector2.zero;
            if (lockedTarget == null || system != fcs || !installed)
                return false;
            var reference = system.ReferenceTransform;
            if (reference == null)
                return false;
            DisableNativeLeadExtras();
            // Use the firing weapon's rigidbody velocity right now (the lead
            // may be queried before the LateUpdate that refreshes
            // referenceVelocity).
            WeaponSystem ws = null;
            var input = PlayerInput.Instance;
            if (input != null && input.CurrentPlayerWeapon != null)
                ws = input.CurrentPlayerWeapon.Weapon;
            if (ws == null)
                ws = system.CurrentWeaponSystem;
            Rigidbody rb = ws != null ? ws.GetComponentInParent<Rigidbody>() : null;
            Vector3 plat = rb != null ? rb.velocity : Vector3.zero;
            Vector3 v = (lockVelValid ? lockVelocity : Vector3.zero) - plat;
            float range = Mathf.Max(system.CurrentRange, 25f), deg = Mathf.Deg2Rad, dt = Time.deltaTime;
            // FCS GetLeadWorldOffset uses average traverse rate:
            //   x: +right, y: -up  (see GHPC FireControlSystem.GetLeadWorldOffset)
            float rx = Vector3.Dot(v, reference.right) / (range * deg);
            float ry = -Vector3.Dot(v, reference.up) / (range * deg);
            adjust = new Vector2(rx * dt, ry * dt);
            return true;
        }

        void RefreshPitchLimits()
        {
            // AimablePlatform applies its limits in the mount parent's space.
            // Unity positive X looks down unless the mount reverses its axis.
            var gun = MainGunPlatform;
            if (gun != null && !gun.BallTurret && gun.Axis == GHPC.Utility.EnumHelpers.Axis3.X)
            {
                var limits = gun.LocalEulerLimits;
                float lo = Mathf.DeltaAngle(0f, limits.x);
                float hi = Mathf.DeltaAngle(0f, limits.y);
                if (lo < hi && lo > -90f && hi < 90f)
                {
                    pitchFrame = gun.Transform.parent;
                    viewMin = gun.ReverseLocalEuler ? lo : -hi;
                    viewMax = gun.ReverseLocalEuler ? hi : -lo;
                    return;
                }
            }

            if (sightTurret == null)
                sightTurret = GetComponentInChildren<SlewableTurret>(true);
            if (sightTurret == null)
                return;
            pitchFrame = sightTurret.Turret != null ? sightTurret.Turret.transform : sightTurret.TurretIdentity;
            if (sightTurret.MaxDepression < sightTurret.MaxElevation)
            {
                viewMin = sightTurret.MaxDepression;
                viewMax = sightTurret.MaxElevation;
            }
        }

        bool LimitDirection(Vector3 direction, out Vector3 result)
        {
            result = direction;
            if (direction.sqrMagnitude < .01f)
                return false;
            var local = pitchFrame != null ? pitchFrame.InverseTransformDirection(direction) : direction;
            var pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
            var clamped = Mathf.Clamp(pitch, viewMin, viewMax);
            if (Mathf.Abs(pitch - clamped) < .0001f)
                return false;
            var heading = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            var bounded = Quaternion.Euler(-clamped, heading, 0f) * Vector3.forward;
            result = pitchFrame != null ? pitchFrame.TransformDirection(bounded) : bounded;
            return true;
        }

        void ClampAimLimits()
        {
            if (!installed || fcs == null || fcs.ReferenceTransform == null || !IsFiringSightActive)
                return;
            if (LimitDirection(fcs.AimWorldVector, out var clamped))
                fcs.SetAimWorldPosition(fcs.ReferenceTransform.position + clamped * Mathf.Max(fcs.CurrentRange, 25f));
        }

        void ClampViewPitch(Transform pupil)
        {
            if (LimitDirection(pupil.forward, out var clamped))
                pupil.rotation = Quaternion.LookRotation(clamped, Vector3.up);
        }

        void UpdateScopeCanvas()
        {
            var slot = CameraSlot.ActiveInstance;
            var input = PlayerInput.Instance;
            if (fcs == null || !ScopeView() || !SosnaScopeCanvas.CanShow(input))
            {
                scopeCanvas.Hide();
                return;
            }

            scopeCanvas.Begin();
            try
            {
                // The source's animated WT number glyphs cannot read GHPC range.
                // Show the actual native laser/range setting, including ammo changes.
                bool thermal = slot.VisionType == NightVisionType.Thermal;
                string tint = SosnaHud.Tint(thermal), lang = Remote ? Settings.RemoteLanguage : Settings.PanelLanguage;
                bool panelEnabled = Remote ? Settings.RemotePanel : Settings.PanelEnabled;
                bool panel = panelEnabled;
                if (commanders.Contains(slot))
                {
                    DrawCommanderSight(slot);
                    if (Remote) SosnaHud.WarningPanels(vehicle.GetComponent<RemoteArena>(), vehicle.GetComponent<LaserWarning>(), true);
                    return;
                }

                SosnaDisplay.Draw(slot == day.slot ? dayDisplay : tvDisplay, slot == day.slot, slot.CurrentFov, fcs.ReportedRange, !fcs.RangeInvalid, !panel, slot == day.slot && dayLight.Read(slot));
                SosnaHud.DrawScopeFrame(thermal);
                var active = input?.CurrentPlayerWeapon;
                var weapon = active?.Weapon ?? fcs.CurrentWeaponSystem;
                bool coax = active != null ? active.Role == WeaponSystemRole.Coaxial : weapon?.CurrentAmmoType?.Caliber < 20;
                var bearing = SosnaHud.Azimuth(vehicle.RootTransform, PhysicalGunDirection());
                SosnaHud.GunnerConsole(lang, panel, Remote ? Settings.RemoteDial : Settings.DialEnabled, lang,
                    bearing, fcs.ReportedRange, !fcs.RangeInvalid, weapon, coax, thermal);
                if (Remote)
                {
                    scopeCanvas.Bookmark.Clear();
                    SosnaHud.WarningPanels(vehicle.GetComponent<RemoteArena>(), vehicle.GetComponent<LaserWarning>(), false);
                }
                else DrawScopeBookmark(slot, input, tint, panelEnabled, panel, thermal);
            }
            finally
            {
                scopeCanvas.End(transform);
            }
        }

        void DrawScopeBookmark(CameraSlot slot, PlayerInput input, string tint, bool panelEnabled, bool panel, bool thermal)
        {
            var bookmark = scopeCanvas.Bookmark;
            bool commanderView = commanders.Contains(slot) && CommanderView(CameraManager.Instance?.CameraFollow);
            bool playerGunnerView = IsPlayerVehicle() && (slot == day.slot || slot == night.slot || commanderView);
            var camera = CameraManager.MainCam;
            if (!playerGunnerView || camera == null)
            {
                bookmark.Clear();
                ReleaseLock("view changed");
                if (panel && thermal && targetBox.ScreenBounds(camera, out var originalBox))
                    SosnaHud.DrawCandidate(originalBox, tint);
                return;
            }

            bookmark.Clear();
            if (!thermal)
            {
                ReleaseLock("view changed");
                if (targetBox.ScreenBounds(camera, out var dayBox))
                    SosnaHud.DrawCandidate(dayBox, tint);
                return;
            }

            var viewport = SosnaHud.ThermalViewport(Screen.width, Screen.height);
            bool canInput = Application.isFocused && !input.BlockKeyboardInput && IsFiringSightActive && Time.timeScale > 0f;
            if (canInput && fcs.StabsActive && Input.GetKeyDown(KeyCode.X))
            {
                if (lockedTarget != null)
                    ReleaseLock("unlock");
                else
                {
                    // Re-scan immediately instead of using the 50 ms cached
                    // candidate; sweeping onto a target otherwise misses X.
                    var acquired = targetBox.Acquire(camera, GetComponent<Vehicle>());
                    if (acquired != null)
                        EngageLock(acquired);
                    else if (MelonLoader.MelonDebug.IsEnabled())
                        MelonLoader.MelonLogger.Msg("[SOSNA_LOCK] no target at X view=" + (commanderView ? "commander" : "gunner") + " center=" + targetBox.CenterHitInfo(camera, GetComponent<Vehicle>()));
                }
            }

            if (lockedTarget != null)
            {
                if (lockedTarget.Neutralized)
                {
                    ReleaseLock("target neutralized");
                }
                else if (targetBox.BoundsFor(lockedTarget, camera, out var box) && SosnaScopeBookmark.TryClip(box, viewport, out var clipped))
                {
                    lockLostTime = 0f;
                    SosnaHud.DrawBookmarkedBox(clipped);
                    return;
                }
                else
                {
                    if (lockLostTime <= 0f)
                    {
                        lockLostTime = Time.unscaledTime;
                        if (MelonLoader.MelonDebug.IsEnabled())
                            MelonLoader.MelonLogger.Msg("[SOSNA_LOCK] tracking interrupted " + lockedTarget.name);
                    }

                    if (Time.unscaledTime - lockLostTime > 1.25f)
                        ReleaseLock("lost");
                }
            }

            if (!commanderView && targetBox.ScreenBounds(camera, out var detected) && SosnaScopeBookmark.TryClip(detected, viewport, out var candidate))
                SosnaHud.DrawCandidate(candidate, tint);
        }
    }

    [HarmonyPatch(typeof(PlayerInput), "SetPlayerUnit")]
    internal static class SosnaPlayerTakeover
    {
        static void Prefix(PlayerInput __instance, out Unit __state) => __state = __instance.CurrentPlayerUnit;
        static void Postfix(PlayerInput __instance, Unit __state)
        {
            var active = __instance.CurrentPlayerUnit;
            if (__state == active)
                return;
            foreach (var unit in new[]
            {
                __state,
                active
            })
            {
                if (unit == null)
                    continue;
                var control = unit.GetComponent<SosnaFireControl>();
                if (control != null && control.IsInstalled)
                    control.SynchronizeOwnership();
            }
        }
    }

    [HarmonyPatch]
    internal static class SosnaMissilePose
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MissileGuidanceUnit), "PerformGuidance");
            yield return AccessTools.Method(typeof(MissileGuidanceUnit), nameof(MissileGuidanceUnit.AddMissile));
        }

        static void Prefix(MissileGuidanceUnit __instance)
        {
            __instance.AimElement?.GetComponentInParent<SosnaFireControl>()?.RefreshGuidancePose(__instance);
        }
    }
}
