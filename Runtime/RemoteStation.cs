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
                Train(look);
                Trigger(fire && Vector3.Dot(elevation.forward, look) > .9998f);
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
            Vector3 aim = (candidate.Center.position - elevation.position).normalized;
            Train(aim);
            bool aligned = Vector3.Dot(emitter.forward, aim) > .99996f;
            if (Trigger(aligned && Time.time >= nextBurst, candidate) && ++burstShots >= 5)
            {
                burstShots = 0;
                nextBurst = Time.time + .65f;
            }
        }
    }
}
