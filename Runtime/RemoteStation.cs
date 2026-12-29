using GHPC;
using GHPC.AI;
using GHPC.AI.Sensors;
using GHPC.Camera;
using GHPC.Crew;
using GHPC.Player;
using GHPC.Utility;
using GHPC.Weapons;
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class RoofStation
    {
        static readonly Vector3 RemoteGlass = new Vector3(.0259f, .117f, .3059f);
        static readonly FieldInfo Contacts = AccessTools.Field(typeof(TargetSensor), "_activeTargets");
        bool remote, driving, pressing, held;
        SosnaFireControl observer;
        Unit candidate;
        float checkAgain, resumeAt, nextBurst;
        int burstShots;
        internal bool RemoteReady => remote && registered && owner && !owner.Neutralized &&
            azimuth && azimuth.IsChildOf(owner.transform) && gun && gun.Feed && !info.IsUnusable &&
            control && !control.FcsFault && control.TurretPlatform && !control.TurretPlatform.IsDetached &&
            control.TurretPlatform.PowerEnabled && control.WeaponAuthoritativeAimable.PowerEnabled &&
            owner.CrewManager && owner.CrewManager.GetCrewBrain(CrewPosition.Commander) is ICrewBrain brain &&
            !brain.Incapacitated && !brain.Suspended;
        internal WeaponSystem RemoteGun => remote ? gun : null;
        internal bool RemoteStabilized => control && control.StabsActive;

        static readonly FieldInfo Queued = AccessTools.Field(typeof(FireControlSystem), "_laseQueued");
        float nextMeasure;
        int requestedFrame = -1;
        bool measured, automaticPulse;
        Ray queuedRay;
        Unit pulseContact;
        float surfaceReturn;
        internal bool HasRoofRange => measured && RemoteReady && !control.Damaged &&
            !control.RangeInvalid && control.ReportedRange > 0f &&
            Mathf.Abs(control.ReportedRange - control.TargetRange) < .02f;

        internal void RangeFromWindow(Vector3 origin, Vector3 look)
        {
            if (!RemoteReady || control.Damaged || look.sqrMagnitude < .01f || !control.LaserOrigin) return;
            queuedRay = new Ray(origin, look);
            pulseContact = candidate;
            automaticPulse = candidate != null;
            surfaceReturn = -1;
            requestedFrame = Time.frameCount;
            control.Lase();
        }

        internal static bool UsesRoofLaser(FireControlSystem system) =>
            system && mounts.TryGetValue(system, out var station) && station && station.remote;

        // GHPC queues this request. The cupola is free to turn in the meantime.
        // Restore the player's sight line just before the native pulse, or read
        // the current position of the same contact for an automatic request.
        internal static bool PreparePulse(FireControlSystem system)
        {
            if (!mounts.TryGetValue(system, out var s) || !s || !s.remote) return true;
            var target = s.pulseContact;
            if (s.requestedFrame < 0 || !s.RemoteReady || system.Damaged ||
                (s.automaticPulse && (target != s.candidate || !Eligible(s.owner, target))))
            {
                s.ClearRange();
                Queued?.SetValue(system, false);
                return false;
            }
            Vector3 origin = s.automaticPulse ? s.emitter.position : s.queuedRay.origin;
            Vector3 direction = s.automaticPulse ? target.Center.position - origin : s.queuedRay.direction;
            system.LaserOrigin.SetPositionAndRotation(origin, Quaternion.LookRotation(direction, s.azimuth.up));
            return true;
        }

        // Only the distance from the game's actual surface hit can be used.
        // A closer smoke return or a ray that passed the target cannot authorize fire.
        internal static void CheckContact(FireControlSystem system, RaycastHit hit)
        {
            if (!mounts.TryGetValue(system, out var s) || !s || !s.automaticPulse || !s.pulseContact) return;
            Unit struck = CodeUtils.GetParentUnitFollowAware(hit.collider.transform);
            if (!struck) struck = SosnaTargetBox.ResolveOwner(hit.collider);
            if (struck == s.pulseContact) s.surfaceReturn = hit.distance;
        }

        internal static bool RoofReturn(FireControlSystem system, float distance)
        {
            if (!mounts.TryGetValue(system, out var s) || !s || !s.remote) return false;
            if (s.requestedFrame < 0 || !s.RemoteReady || system.Damaged ||
                (s.automaticPulse && (s.pulseContact != s.candidate ||
                    !s.pulseContact || Mathf.Abs(distance - s.surfaceReturn) > .01f))) return true;
            system.TargetRange = distance;
            s.measured = true;
            s.nextMeasure = Time.time + 1.25f;
            s.requestedFrame = -1;
            s.pulseContact = null;
            return true;
        }

        internal static void FinishPulse(FireControlSystem system)
        {
            if (mounts.TryGetValue(system, out var s) && s && s.remote && s.requestedFrame >= 0)
            {
                s.ClearRange();
                s.nextMeasure = Time.time + .38f;
            }
        }
        void ClearRange()
        {
            if (requestedFrame >= 0 && control) Queued?.SetValue(control, false);
            requestedFrame = -1;
            pulseContact = null;
            automaticPulse = false;
            if (measured && control) control.TargetRange = 0;
            measured = false;
            nextMeasure = 0;
        }
        // Always compare to the actual aim requested of the mount by the game.
        Vector3 TrainedDirection(Vector3 look) => HasRoofRange && control.CurrentRange > 0f ?
            control.CompensatedWeaponVector(false).normalized : look;

        void EnableRemote()
        {
            observer = owner.GetComponent<SosnaFireControl>();
            control.SetStabsActive(true);
            Train(elevation.forward);
            if (Contacts == null)
                MelonLoader.MelonLogger.Warning("[T80BVRM] No compatible spotted list, NSVT remains manual.");
        }

        internal void ReleaseRemote()
        {
            if (!remote) return;
            ClearRange();
            Trigger(false);
            ForgetContact();
            resumeAt = Time.time + .4f;
            if (registered && control && elevation && !AarController.InAar)
                Train(elevation.forward);
        }

        void Train(Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return;
            driving = true;
            try { control.SetAimVector(direction.normalized, true); }
            finally { driving = false; }
        }

        // This is the sole trigger for this mount. Never enter the gunner's
        // cycle or replace the weapon used for a pending main-gun reload.
        bool Trigger(bool down, Unit target = null)
        {
            if (!down)
            {
                if (held && gun) gun.StopFiring();
                held = false;
                return false;
            }
            pressing = held = true;
            try { return gun.Fire(target); }
            finally { pressing = false; }
        }

        void ForgetContact()
        {
            if (!ReferenceEquals(candidate, null)) ClearRange();
            candidate = null;
            burstShots = 0;
            nextBurst = 0;
        }

        static bool Eligible(Unit self, Unit other)
        {
            if (!other || other == self || !other.isActiveAndEnabled || other.Neutralized ||
                other.Abandoned || !other.Targetable || self.Allegiance == Faction.Neutral ||
                other.Allegiance == Faction.Neutral || self.Allegiance == other.Allegiance) return false;
            if (other.Type == UnitType.Infantry) return true;
            return other.Type == UnitType.GroundVehicle &&
                (other.ShortNameUs == TargetShortNameUs.Truck || other.ShortNameUs == TargetShortNameUs.Pc);
        }

        bool Clear(Unit target, float reach, Vector3 point)
        {
            return VisibilityManager.IsPositionVisible(owner, emitter.position, target, point, reach,
                reach * reach, out _, out var struck, grassBlocks: true, treatTreesAsOpaque: true)
                && (!struck || struck == target);
        }

        // The game's crew sensor owns recognition and its spotting delays.
        // Read its confirmed contacts without changing the main AI target.
        void Scan(HashSet<Unit> spotted, float reach)
        {
            Unit choice = null;
            float best = reach * reach;
            foreach (var other in spotted)
            {
                if (!Eligible(owner, other)) continue;
                var point = other.Center.position;
                var offset = point - elevation.position;
                float score = offset.sqrMagnitude;
                if (score < 1 || score > best) continue;
                float incline = Vector3.Dot(offset.normalized, azimuth.up);
                if (incline < -.087f || incline > .866f || !Clear(other, reach, point)) continue;
                best = score;
                choice = other;
            }
            if (choice != candidate)
            {
                if (!choice) Train(elevation.forward);
                Trigger(false);
                ForgetContact();
                candidate = choice;
                nextBurst = Time.time + .35f;
            }
            checkAgain = Time.time + (candidate ? .65f : .2f);
        }

        void RemoteUpdate()
        {
            if (!registered) return;
            var player = PlayerInput.Instance;
            bool local = player && player.CurrentPlayerUnit == owner;
            if (!RemoteReady || AarController.InAar || AarController.ShowXray || Time.timeScale <= 0 ||
                (local && (player.IsMapActive || player.SuspendCameraInputs ||
                 player.MenuController && player.MenuController.HasActiveMenu ||
                 CameraManager.Instance && CameraManager.Instance.CameraFollow &&
                 CameraManager.Instance.CameraFollow.IsInFreeFlyMode)))
            {
                ReleaseRemote();
                return;
            }
            if (!observer) observer = owner.GetComponent<SosnaFireControl>();
            if (observer && observer.UsingCommander)
            {
                // Even an idle day or thermal window has exclusive use of
                // the rotating cupola. AI cannot rotate or shoot from it.
                ForgetContact();
                if (!local || !observer.TryRemoteView(out var look, out bool fire))
                {
                    Trigger(false);
                    Train(elevation.forward);
                    return;
                }
                if (HasRoofRange)
                    look = (CameraManager.MainCam.transform.position + look * control.ReportedRange - emitter.position).normalized;
                Train(look);
                Trigger(fire && Vector3.Dot(emitter.forward, TrainedDirection(look)) > .9998f);
                return;
            }
            var ai = owner.InfoBroker?.AI;
            var sensor = ai ? ai.TargetSensor : null;
            if (!Settings.AllowRemoteAI || Time.time < resumeAt || !sensor ||
                (!local && (!ai.isActiveAndEnabled || !ai.GetCrewAIEnabled(CrewPosition.Commander))) ||
                (local && (!player.AllowPlayerStrictLiveInput || !player.PlayerCanShoot)) ||
                !(Contacts?.GetValue(sensor) is HashSet<Unit> spotted) || spotted.Count == 0)
            {
                if (candidate) Train(elevation.forward);
                Trigger(false);
                ForgetContact();
                return;
            }

            var data = gun.WeaponTargetData;
            float reach = data && data.RangeBounds.y > 0 ? data.RangeBounds.y : 800f;
            if (ai.DistanceToFire >= 0)
                reach = Mathf.Min(reach, Mathf.Max(ai.DistanceToFire, ai.DistanceToMaintain));
            if (Time.time >= checkAgain) Scan(spotted, reach);
            if (!Eligible(owner, candidate) || !spotted.Contains(candidate) ||
                !Clear(candidate, reach, candidate.Center.position))
            {
                if (candidate) Train(elevation.forward);
                Trigger(false);
                ForgetContact();
                return;
            }
            Vector3 aim = (candidate.Center.position - emitter.position).normalized;
            Train(aim);
            bool aligned = Vector3.Dot(emitter.forward, TrainedDirection(aim)) > .99996f;
            // The existing confirmed-contact and visibility checks remain in
            // charge. Request a native return only after the mount has slewed.
            if (aligned && Time.time >= nextMeasure && requestedFrame < 0 && !control.Damaged)
            {
                RangeFromWindow(emitter.position, aim);
                nextMeasure = Time.time + (HasRoofRange ? 1.25f : .38f);
            }
            if (control.Damaged || !HasRoofRange) aligned = false;
            if (Trigger(aligned && Time.time >= nextBurst, candidate) && ++burstShots >= 5)
            {
                burstShots = 0;
                nextBurst = Time.time + .65f;
            }
        }
    }
}
