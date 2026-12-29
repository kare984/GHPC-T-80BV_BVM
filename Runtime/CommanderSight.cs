using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Player;
using GHPC.Equipment.Optics;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class SosnaFireControl
    {
        static readonly PropertyInfo ZoomIndex = typeof(CameraSlot).GetProperty(nameof(CameraSlot.FovIndex));
        static readonly MethodInfo RestoreOrbit = typeof(CameraManager).GetMethod("AttachCamToSlot", Private);
        static readonly FieldInfo ExteriorIndex = typeof(CameraManager).GetField("_exteriorSlotIndex", Private);
        static readonly FieldInfo ValidSlots = typeof(CameraManager).GetField("_validCamSlots", Private);
        static readonly PropertyInfo WasOrbit = typeof(CameraManager).GetProperty(nameof(CameraManager.ExteriorSlotWasNull));

        // Keep the two equipment-linked apertures, including their damage state.
        // Save just the parameters that differ from normal hatch observation.
        sealed class ViewState
        {
            readonly CameraSlot slot;
            readonly Vector3 local;
            readonly float def, blur, shake, vibration;
            readonly float[] fovs;
            readonly Transform centre;
            readonly bool aspect, free, linked, wrap, nightOnly;
            readonly CameraSpriteManager.SpriteType sprite;
            readonly int index;
            readonly Action restoreJiggle;

            internal ViewState(CameraSlot s)
            {
                slot = s;
                local = s.transform.localPosition;
                def = s.DefaultFov;
                fovs = s.OtherFovs;
                index = s.FovIndex;
                aspect = s.fovAspect;
                free = s.AllowFreeZoom;
                wrap = s.WrapFovLevels;
                linked = s.WasUsingNightMode;
                nightOnly = s.NightSightAtNightOnly;
                sprite = s.SpriteType;
                centre = s.AutoCenterTransform;
                blur = s.BaseBlur;
                shake = s.VibrationShakeMultiplier;
                vibration = s.VibrationBlurScale;
                var jiggle = s.AdditiveJiggler;
                restoreJiggle = () => s.AdditiveJiggler = jiggle;
                ZoomIndex.SetValue(s, 0);
                s.OtherFovs = new[] { 18f, 8f, 4f };
                s.DefaultFov = 55f;
                s.fovAspect = false;
                s.AllowFreeZoom = false;
                s.WrapFovLevels = false;
                s.WasUsingNightMode = false;
                s.NightSightAtNightOnly = false;
                s.SpriteType = CameraSpriteManager.SpriteType.DefaultScope;
                s.AutoCenterTransform = null;
                s.BaseBlur = s.VibrationBlurScale = s.VibrationShakeMultiplier = 0;
                s.AdditiveJiggler = null;
            }

            internal void Restore()
            {
                if (!slot)
                    return;
                slot.transform.localPosition = local;
                slot.DefaultFov = def;
                slot.OtherFovs = fovs;
                ZoomIndex.SetValue(slot, index);
                slot.fovAspect = aspect;
                slot.AllowFreeZoom = free;
                slot.WrapFovLevels = wrap;
                slot.WasUsingNightMode = linked;
                slot.NightSightAtNightOnly = nightOnly;
                slot.SpriteType = sprite;
                slot.AutoCenterTransform = centre;
                slot.BaseBlur = blur;
                slot.VibrationBlurScale = vibration;
                slot.VibrationShakeMultiplier = shake;
                restoreJiggle();
            }
        }

        CameraSlot head, intensifier, previous, exteriorNight;
        // The exterior NODs must keep their native FOV, light-mode events and
        // intensifier volumes, including when a mission starts at night.
        CameraSlot RemoteThermal(CameraSlot exterior)
        {
            var root = new GameObject("BVRM commander thermal");
            root.SetActive(false);
            root.transform.SetParent(head.transform.parent, false);
            root.transform.localPosition = head.transform.localPosition;
            root.transform.localRotation = head.transform.localRotation;
            var slot = root.AddComponent<CameraSlot>();
            slot.DirectAttachOnly = true;
            slot.IsExterior = slot.AllowFreeLook = true;
            slot.IsLinkedNightSight = true;
            slot.LinkedDaySight = head;
            slot.HitZone = exterior.HitZone;
            slot.ExclusiveItems = Array.Empty<GameObject>();
            slot.ExclusiveWeapons = Array.Empty<GHPC.Weapons.WeaponSystem>();
            slot.ZeroScaleItems = Array.Empty<Transform>();
            MakeThermal(slot, null, null);
            root.SetActive(true);
            return slot;
        }

        void OnDestroy()
        {
            if (exteriorNight && intensifier && exteriorNight != intensifier)
            {
                if (head && head.LinkedNightSight == intensifier) head.LinkedNightSight = exteriorNight;
                Destroy(intensifier.gameObject);
            }
        }
        bool commanderEnabled, changingSlot, returnExterior, returnOrbit;
        int returnIndex;
        ViewState headState, nightState;
        readonly ReticleLight commanderLight = new ReticleLight();
        RoofStation cupola;
        bool faceWindow, takeoverRequested, waitForRelease, machineGun;
        float deniedUntil;
        internal bool UsingCommander => commanderEnabled;

        internal bool HasControl => commanderEnabled && takeoverRequested && commanderOwner == this &&
            commanderOverride && commanderOverride == fcs && fcs.IsOverridingNow &&
            CommanderView(CameraManager.Instance?.CameraFollow) && CanAim(PlayerInput.Instance);

        // 0 observe, 1 gun under commander control, 2 takeover declined.
        int SelectorState => machineGun ? 3 : HasControl ? 1 : Time.unscaledTime < deniedUntil ? 2 : 0;

        internal bool PermitInput(PlayerInput input, bool trigger)
        {
            if (trigger && waitForRelease)
                return false;
            if (!commanderEnabled)
                return true;
            // When in control the window supplies the direction instead of
            // the third-person aim cursor. Only pass a confirmed trigger.
            return trigger && HasControl;
        }

        bool WindowReady => head && head.IsAvailable && intensifier && vehicle && !vehicle.Neutralized &&
            (cupola || (cupola = GetComponentInChildren<RoofStation>(true))) && cupola.HasWindow;

        internal bool TryRemoteView(out Vector3 look, out bool trigger)
        {
            look = Vector3.zero;
            trigger = false;
            if (!Remote || !commanderEnabled || !machineGun || takeoverRequested || faceWindow || commanderOverride ||
                !CommanderView(CameraManager.Instance?.CameraFollow) || !CameraManager.MainCam) return false;
            var input = PlayerInput.Instance;
            if (!input || input.CurrentPlayerUnit != vehicle || !input.AllowPlayerStrictLiveInput ||
                input.BlockKeyboardInput || input.SuspendCameraInputs || input.IsMapActive) return false;
            look = CameraManager.MainCam.transform.forward;
            trigger = Application.isFocused && input.PlayerCanShoot && !waitForRelease &&
                GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
            return true;
        }

        internal void LaseRemote()
        {
            if (cupola && TryRemoteView(out var look, out _))
                cupola.RangeFromWindow(CameraManager.MainCam.transform.position, look);
        }

        void BindCommander()
        {
            head = GetComponentsInChildren<CameraSlot>(true).FirstOrDefault(s =>
                s.name == "commander head" && s.IsExterior && s.AllowFreeLook);
            if (head && head.LinkedNightSight && head.LinkedNightSight.VisionType == NightVisionType.Intensifier)
            {
                exteriorNight = head.LinkedNightSight;
                intensifier = Remote ? RemoteThermal(exteriorNight) : exteriorNight;
                commanders.Add(head);
                commanders.Add(intensifier);
            }
            else
                MelonLoader.MelonLogger.Warning("[T80BVM] Missing cupola day / intensifier link");
        }

        internal void AlignCommander()
        {
            if (!commanderEnabled || !cupola || !cupola.HasWindow || !head || !intensifier)
                return;
            var follow = CameraManager.Instance?.CameraFollow;
            var camera = CameraManager.MainCam;
            bool attached = camera && CommanderView(follow);
            if (attached && !faceWindow)
                cupola.LookThroughWindow(camera.transform.forward);
            var point = cupola.WindowPosition;
            head.transform.position = point;
            intensifier.transform.position = point;
            if (!attached)
                return;
            camera.transform.position = point;
            // The slot-change event arrives before the camera is attached.
            // Initialise only the observer, never the main turret.
            if (faceWindow)
            {
                follow.ForceAimPoint(point + cupola.WindowForward * 500f);
                faceWindow = false;
            }
        }

        void EnterWindow(CameraManager cm, CameraSlot restore)
        {
            previous = restore;
            returnExterior = cm.ExteriorMode;
            returnOrbit = cm.ExteriorSlotWasNull;
            returnIndex = (int)ExteriorIndex.GetValue(cm);
            headState = new ViewState(head);
            if (Remote) head.LinkedNightSight = intensifier;
            nightState = new ViewState(intensifier);
            machineGun = false;
            commanderEnabled = faceWindow = true;
            cupola.ReleaseRemote();
            waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
            takeoverRequested = false;
            deniedUntil = 0;
            AlignCommander();
        }

        void GiveBack()
        {
            takeoverRequested = false;
            if (commanderOverride)
            {
                SetPrivate(fcs, "_laseQueued", false);
                ReleaseLock("commander released");
                ReleaseCommander();
            }
        }

        internal void AlignPupils()
        {
            if (!installed || !isActiveAndEnabled || !wasPlayerOwned)
                return;
            UpdateGunnerPose();
            if (commanderEnabled)
            {
                AlignCommander();
                if (commanderOverride == fcs && holdingCommanderPoint)
                    AimCommander(PlayerInput.Instance);
            }
        }

        internal void ReadCommanderKey()
        {
            if (!installed || !isActiveAndEnabled || failed || !IsPlayerVehicle())
                return;
            var input = PlayerInput.Instance;
            var cm = CameraManager.Instance;
            if (waitForRelease && !GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire"))
                waitForRelease = false;
            if (commanderEnabled && (!WindowReady || !commanders.Contains(CameraSlot.ActiveInstance) ||
                AarController.InAar || (cm && cm.CameraFollow && cm.CameraFollow.IsInFreeFlyMode)))
                StopCommanderSight();
            if (!input || !cm || !cm.CameraFollow || !Application.isFocused || !input.AllowPlayerStrictLiveInput ||
                input.BlockKeyboardInput || input.SuspendCameraInputs || input.IsMapActive || Time.timeScale <= 0 ||
                AarController.InAar || AarController.ShowXray || cm.CameraFollow.IsInFreeFlyMode ||
                cm.CameraFollow.UsingBinoculars || (input.MenuController && input.MenuController.HasActiveMenu))
                return;
            var keys = Remote ? Settings.RemoteBinding : Settings.CommanderBinding;
            bool toggle = Input.GetKeyDown(keys.View);
            if (!toggle)
            {
                if (!commanderEnabled) return;
                if (Remote && Input.GetKeyDown(keys.MachineGun))
                {
                    waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                    if (machineGun)
                        machineGun = false;
                    else if (cupola.RemoteReady && !faceWindow && CommanderView(cm.CameraFollow))
                    {
                        GiveBack();
                        deniedUntil = 0;
                        machineGun = true;
                    }
                    else
                        deniedUntil = Time.unscaledTime + 1.5f;
                    cupola.ReleaseRemote();
                    return;
                }
                if (!Input.GetKeyDown(keys.Control)) return;
                waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                if (machineGun)
                {
                    machineGun = false;
                    cupola.ReleaseRemote();
                }
                if (takeoverRequested)
                    GiveBack();
                else if (!faceWindow && CommanderView(cm.CameraFollow) && CanAim(input))
                {
                    deniedUntil = 0;
                    takeoverRequested = true;
                    holdingCommanderPoint = false;
                    AimCommander(input);
                }
                else
                    deniedUntil = Time.unscaledTime + 1.5f;
                return;
            }

            changingSlot = true;
            try
            {
                if (commanderEnabled)
                {
                    waitForRelease = GHPC.Utility.InputUtil.MainPlayer.GetButton("Fire");
                    var restore = previous;
                    StopCommanderSight();
                    if (!returnExterior)
                    {
                        if (cm.ExteriorMode)
                            cm.ToggleCameraSlotSet();
                        if (restore && restore.IsAvailable && CameraSlot.ActiveInstance != restore)
                            cm.TempAttachToSlot(restore);
                    }
                    else if (restore && restore.IsAvailable)
                        cm.TempAttachToSlot(restore);
                    else
                    {
                        RestoreOrbit.Invoke(cm, new object[] { null });
                        WasOrbit.SetValue(cm, true);
                    }
                    return;
                }

                if (!WindowReady)
                    return;
                EnterWindow(cm, CameraSlot.ActiveInstance);
                if (!cm.ExteriorMode)
                    cm.ToggleCameraSlotSet();
                // T uses ResetTempAttach to get back to the indexed day slot.
                // Selecting a new default here would also schedule automatic
                // night activation and overwrite the player's last exterior view.
                var slots = (System.Collections.Generic.List<CameraSlot>)ValidSlots.GetValue(cm);
                int index = slots.IndexOf(head);
                if (index < 0)
                {
                    StopCommanderSight();
                    if (!returnExterior && cm.ExteriorMode)
                        cm.ToggleCameraSlotSet();
                    return;
                }
                ExteriorIndex.SetValue(cm, index);
                WasOrbit.SetValue(cm, false);
                cm.TempAttachToSlot(head);
                if (CameraSlot.ActiveInstance != head)
                {
                    StopCommanderSight();
                    return;
                }
                AlignCommander();
                head.ForceUpdateFov();
            }
            finally { changingSlot = false; }
        }

        void StopCommanderSight()
        {
            if (!commanderEnabled)
                return;
            var cm = CameraManager.Instance;
            if (cm && IsPlayerVehicle() && (changingSlot || !cm.ExteriorMode || commanders.Contains(CameraSlot.ActiveInstance)))
            {
                // A deliberate cycle to another outside position takes priority.
                ExteriorIndex.SetValue(cm, returnIndex);
                WasOrbit.SetValue(cm, returnOrbit);
            }
            GiveBack();
            if (cupola) cupola.ReleaseRemote();
            commanderEnabled = faceWindow = machineGun = false;
            deniedUntil = 0;
            if (head && head.LinkedNightSight == intensifier && exteriorNight)
                head.LinkedNightSight = exteriorNight;
            headState?.Restore();
            nightState?.Restore();
            headState = nightState = null;
            previous = null;
            scopeCanvas.Hide();
        }

        void DrawCommanderSight(CameraSlot slot)
        {
            scopeCanvas.Bookmark.Clear();
            bool nv = slot == intensifier;
            bool bright = commanderLight.Read(slot);
            if (Remote)
                SosnaHud.RemoteCross(nv, bright, machineGun);
            else
                SosnaDisplay.Draw(dayDisplay, true, Mathf.Min(24f, slot.CurrentFov), fcs.ReportedRange, !fcs.RangeInvalid, false, bright);
            var input = PlayerInput.Instance;
            var weapon = input?.CurrentPlayerWeapon?.Weapon ?? fcs.CurrentWeaponSystem;
            float speed = input?.CurrentPlayerChassis?.GetActualSpeed() * 3.6f ?? 0f;
            if (machineGun && cupola) weapon = cupola.RemoteGun;
            var sightFcs = machineGun && weapon ? weapon.FCS : fcs;
            bool valid = machineGun ? cupola && cupola.HasRoofRange : HasControl && !fcs.RangeInvalid;
            SosnaHud.Periscope(Remote ? Settings.RemoteWindowLanguage : Settings.CommanderLanguage, nv,
                sightFcs ? sightFcs.ReportedRange : 0, valid, machineGun && cupola ? cupola.RemoteStabilized : fcs.StabsActive,
                speed, vehicle.RootTransform, fcs.TurretPlatform?.Transform ?? transform, weapon, SelectorState, Remote);
        }
    }
}
