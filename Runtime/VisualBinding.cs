using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using GHPC.Vehicle;
using MelonLoader;
using NWH.WheelController3D;
using UnityEngine;

namespace Kare.BV
{
    [DefaultExecutionOrder(1000)]
    internal sealed class VisualBinding : MonoBehaviour
    {
        Canopy net;
        struct Original
        {
            public Renderer value;
            public bool enabled, off;
            public void Restore()
            {
                if (value == null)
                    return;
                value.enabled = enabled;
                value.forceRenderingOff = off;
            }
        }
        readonly List<Original> hidden = new List<Original>();
        readonly List<Renderer> scan = new List<Renderer>();
        readonly HashSet<Renderer> found = new HashSet<Renderer>();
        Vehicle vehicle;
        GameObject model;
        CompositeView inspection;
        RemoteArena protection;
        LaserWarning receiver;
        Transform nativeTurret, nativeGun;
        ExteriorRig art;
        Quaternion intoRing, fromRing;
        float gunRestPitch;
        GroundFit fit;
        StationBinding stations;
        internal bool UsesScope(GHPC.Camera.CameraSlot slot, IUnit current) =>
            ready && vehicle && ReferenceEquals(vehicle, current) && stations != null && stations.Uses(slot);
        void OnDisable()
        {
            stations?.Suspend();
            convoy?.Suspend();
        }
        SmokeTubes smoke;
        InfraredLamp ir;
        ConvoyLights convoy;
        ThermalSurface surface;
        AmmoInspectionMask ammoMask;
        NativeHitMask nativeHits;
        GameHitBinding gameHits;

        RunningGear left, right;
        float started, nextScan;
        bool scheduled;
        static int lastAuditFrame = -1;
        bool TimeForReview()
        {
            if (Time.unscaledTime < nextScan) return false;
            if (Time.unscaledTime - started < 4f) return true;
            if (lastAuditFrame == Time.frameCount) return false;
            lastAuditFrame = Time.frameCount;
            return true;
        }
        bool ready, reported;
        int inspectionRendererCount = -1;
        int detachedCount = -1;

        TurretSeparation separation;
        string driver = "rig";
        internal NativeHitMask HitMask => nativeHits;
        public int NativeCount => hidden.Count;

        public void Initialize(Vehicle owner, GameObject root, Transform t, Transform g, ExteriorRig rig)
        {
            vehicle = owner;
            model = root;
            nativeTurret = t;
            nativeGun = g;
            inspection = root.GetComponent<CompositeView>();
            art = rig;
            // The bottom edge is a circle in the authored bearing plane. The
            // forward bone lies in that plane, not in the horizontal hull plane.
            var forward = rig["bone_turret"].axis;
            var bore = rig["bone_gun"].axis;
            fromRing = Quaternion.LookRotation(forward, Vector3.up);
            intoRing = Quaternion.Inverse(fromRing);
            gunRestPitch = -Mathf.Atan2(bore.y, bore.z) * Mathf.Rad2Deg;
            surface = new ThermalSurface(owner, inspection);
            fit = new GroundFit(owner.transform, rig.root);
            left = new RunningGear(rig, "l");
            right = new RunningGear(rig, "r");
            ammoMask = new AmmoInspectionMask(owner, root.transform);
            nativeHits = new NativeHitMask(owner, root.transform, ammoMask);
            MelonLogger.Msg("[" + rig.Variant.Key + "] rigid armature bones=" + rig.Count + " meshes=" + rig.Variant.MeshCount);
            started = Time.unscaledTime;
            if (!rig.Variant.Remote)
                ir = new InfraredLamp(vehicle, rig);
            convoy = new ConvoyLights(vehicle, rig);
            stations = new StationBinding(vehicle, rig, this);
            Refresh();
            if (hidden.Count == 0)
                throw new InvalidOperationException("No native exterior found");
            HideOriginals();
            NativeInspection.Step(inspection);
            Pose(true);
            stations.Step();
            smoke = new SmokeTubes(vehicle, rig);
            RoofStation.Attach(vehicle, rig["bone_mg_aa_h_01"].joint, rig["bone_mg_aa_v_01"].joint,
                rig["emtr_mg_aa_flame_01"].joint, "NSVT", "roll_1", "roll_2", rig.Variant.Remote);
            if (rig.Variant.Remote)
            {
                protection = owner.gameObject.AddComponent<RemoteArena>();
                protection.Bind(owner, inspection, surface);
                receiver = owner.gameObject.AddComponent<LaserWarning>();
                receiver.Owner = owner;
            }
            surface.Step(inspection.Inspecting);
            gameHits = new GameHitBinding(owner, inspection);
            gameHits.AttachBelts(left, right);
            foreach (var part in owner.GetComponentsInChildren<GHPC.Effects.DetachableParent>(true))
                if (part.Transform == nativeTurret && nativeTurret != null)
                {
                    separation = new TurretSeparation(owner, part, rig);
                    break;
                }
            net=new Canopy(rig);
            ready = true;
        }

        bool Owned(Transform t) => t != null && t.IsChildOf(transform) && !t.IsChildOf(model.transform)
            && t.GetComponentInParent<Vehicle>(true) == vehicle;

        bool SetDriver(Transform t, Transform g, string kind)
        {
            if (!Owned(t) || !Owned(g) || t == g)
                return false;
            nativeTurret = t;
            nativeGun = g;
            driver = kind;
            return true;
        }

        void ResolvePivots()
        {
            var scripts = transform.Find("---TURRET SCRIPTS---");
            var primary = scripts == null ? null : scripts.GetComponent<AimablePlatform>();
            if (primary != null && primary.Transform != null &&
               SetDriver(primary.Transform, primary.Transform.Find("gun"), "primary"))
                return;
            foreach (var p in vehicle.GetComponentsInChildren<AimablePlatform>(true))
            {
                if (p == null || p.Transform == null || !p.isActiveAndEnabled)
                    continue;
                if (p.Transform.name == "TURRET" && SetDriver(p.Transform, p.Transform.Find("gun"), "platform"))
                    return;
            }
            foreach (var s in vehicle.GetComponentsInChildren<SlewableTurret>(true))
            {
                if (s == null || s.Turret == null || s.Gun == null || s.Turret.name != "TURRET")
                    continue;
                if (SetDriver(s.Turret.transform, s.Gun.transform, "slew"))
                    return;
            }
        }

        void Refresh()
        {
            float now = Time.unscaledTime;
            nextScan = now + (now - started < 4f ? .25f : 1.5f);
            if (now - started >= 4f && !scheduled)
            {
                // Phase the periodic audit across packs and instances. Never delay
                // the initial binding, spawn events, hit or camera updates.
                scheduled = true;
                nextScan = now + .25f + .31f * 0 + (Mathf.Abs(vehicle.GetInstanceID()) % 13) * .021f;
            }
            if (!reported || nativeTurret == null || nativeGun == null || driver == "rig")
                ResolvePivots();
            if (!reported || left.SourceCount < 6 || right.SourceCount < 6)
            {
                var wheels = vehicle.GetComponentsInChildren<WheelController>(true);
                left.Bind(wheels, vehicle);
                right.Bind(wheels, vehicle);
            }
            // Reconcile delayed attachments and LOD renderers on this vehicle only.
            // Never suppress an effect renderer, world label, other unit or our own exterior.
            found.Clear();
            vehicle.GetComponentsInChildren<Renderer>(true, scan);
            foreach (var r in scan)
            {
                if (r == null || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) ||
                   r.gameObject.layer == 5 || !Owned(r.transform))
                    continue;
                if (r is MeshRenderer && r.GetComponent<MeshFilter>() == null)
                    continue;
                found.Add(r);
            }
            // AarVisual/AarModel can re-enable native crew markers and internal
            // components. Track their explicit renderers even on special layers.
            var interior = NativeInspection.Collect(vehicle, model.transform);
            found.UnionWith(interior);
            // Retain the masks and glass owned by the original optic slots.
            found.RemoveWhere(r => r.GetComponentInParent<GHPC.Camera.CameraSlot>(true) != null && !interior.Contains(r));
            var ammoCurrent = ammoMask?.Collect();
            if (ammoCurrent != null)
            {
                found.RemoveWhere(r => ammoCurrent.ContainsKey(r) || AmmoInspectionMask.IsAmmoHierarchy(r));
                // Transfer any already captured pooled objects to slot ownership.
                for (int i = hidden.Count - 1; i >= 0; --i)
                    if (ammoCurrent.ContainsKey(hidden[i].value) || AmmoInspectionMask.IsAmmoHierarchy(hidden[i].value))
                    {
                        hidden[i].Restore();
                        hidden.RemoveAt(i);
                    }
            }
            if (inspectionRendererCount != interior.Count)
            {
                inspectionRendererCount = interior.Count;
                MelonLogger.Msg("[T80BV] native inspection renderers tracked=" + inspectionRendererCount);
            }
            ReconcileHidden(found);
            if (ammoCurrent != null)
                ammoMask.Refresh(ammoCurrent);
            nativeHits?.Refresh();

            scan.Clear();
            found.Clear();
        }

        void ReconcileHidden(HashSet<Renderer> current)
        {
            int detached = 0;
            for (int i = hidden.Count - 1; i >= 0; --i)
            {
                var original = hidden[i];
                if (original.value != null && current.Remove(original.value))
                    continue;
                if (NativeInspection.KeepDetached(vehicle, model.transform, original.value))
                {
                    detached++;
                    continue;
                }
                original.Restore();
                hidden.RemoveAt(i);
            }
            if (detachedCount != detached)
            {
                detachedCount = detached;
                MelonLogger.Msg("[T80BV] native detached renderers retained=" + detached);
            }
            foreach (var r in current)
                hidden.Add(new Original { value = r, enabled = r.enabled, off = r.forceRenderingOff });
        }

        void HideOriginals()
        {
            foreach (var old in hidden)
            {
                var r = old.value;
                if (r == null)
                    continue;
                NativeInspection.Suppress(r);
            }
        }

        void Pose(bool initial)
        {
            if (separation?.InFlight == true || nativeTurret == null || nativeGun == null)
                return;
            var yaw = art["bone_turret"];
            // Resolve the game direction in the tilted race. Both the rendered
            // shell and all its local contact frames inherit this one rotation.
            var direction = intoRing * yaw.joint.parent.InverseTransformDirection(nativeGun.forward);
            float heading = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            yaw.Pose(fromRing * Quaternion.AngleAxis(heading, Vector3.up) * intoRing);
            var dir = yaw.joint.InverseTransformDirection(nativeGun.forward);
            float pitch = -Mathf.Atan2(dir.y, dir.z) * Mathf.Rad2Deg - gunRestPitch;
            art["bone_gun"].Pitch(pitch);
            ir?.Pose(pitch);
        }

        internal void BeforeRoundBatch()
        {
            if (!ready || gameHits == null || !model || !vehicle) return;
            if (separation?.InFlight != true && nativeTurret && nativeGun)
                Pose(false);
            gameHits.SyncBodies();
        }

        internal void BeforeFire()
        {
            if (!ready || separation?.InFlight == true || !isActiveAndEnabled || !nativeTurret || !nativeGun || !model || !vehicle)
                return;
            Pose(false);
            stations?.Align();
            gameHits?.Step();
        }

        void LateUpdate()
        {
            if (!ready)
                return;
            if (model == null || vehicle == null)
            {
                Destroy(this);
                return;
            }
            try
            {
                separation?.Sync();
                if (TimeForReview())
                    Refresh();
                HideOriginals();
                ammoMask?.Step();
                nativeHits?.Step();
                NativeInspection.Step(inspection);
                surface.Step(inspection.Inspecting);
                fit.Step(left, right, Time.deltaTime);
                Pose(false);
                separation?.RecordPose();
                stations?.Step();
                gameHits?.StepInterior(nativeHits);
                if (gameHits != null && gameHits.Failed)
                {
                    RestoreDamage();
                }
                gameHits?.Step();
                ir?.Step(inspection.Inspecting || AarController.InAar || AarController.ShowXray);
                convoy?.Step(inspection.Inspecting || AarController.InAar || AarController.ShowXray);
                smoke?.Step(inspection.Inspecting || AarController.InAar);
                net?.Step(inspection.Inspecting || AarController.InAar || AarController.ShowXray,gameHits);
                if (!reported && Time.unscaledTime - started > 4f)
                {
                    reported = true;
                    MelonLogger.Msg("[" + art.Variant.Key + "] wheel controllers " + left.SourceCount + "/" + right.SourceCount + " supports " + fit.Samples + " offset " + fit.Offset + " native=" + hidden.Count);
                }
            }
            catch (Exception ex) { enabled = false; RestoreDamage(); MelonLogger.Error("[T80BV] animation " + ex); }
        }

        void RestoreDamage()
        {
            gameHits?.Release();
            gameHits = null;
            nativeHits?.Release();
            nativeHits = null;
        }
        void OnDestroy()
        {
            ready = false;
            net?.Release();
            separation?.Dispose();
            stations?.Release();

            smoke?.Release();
            ir?.Release();
            convoy?.Release();

            foreach (var original in hidden)
                original.Restore();
            hidden.Clear();
            gameHits?.Release();
            nativeHits?.Release();
            if (protection) Destroy(protection);
            if (receiver) Destroy(receiver);
            ammoMask?.Release();

            left?.Release();
            right?.Release();
            if (model != null)
                Destroy(model);
        }
    }
}
