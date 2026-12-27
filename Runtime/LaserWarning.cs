using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.AI;
using GHPC.AI.Targeting;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace Kare.BV
{
    // An independent game LWR. Arena's radar does not supply laser detections.
    internal sealed class LaserWarning : MonoBehaviour
    {
        internal sealed class Pulse
        {
            internal int Source;
            internal Vector3 Position;
            internal float Time;
        }

        readonly List<Pulse> pulses = new List<Pulse>();
        internal Vehicle Owner;
        AudioSource sound;
        AudioClip tone;
        float nextSound;
        internal static void Arm(Vehicle v)
        {
            if (v != null && v.GetComponent<LaserWarning>() == null)
                v.gameObject.AddComponent<LaserWarning>().Owner = v;
        }

        internal static int Sector(Vector3 direction, Transform hull)
        {
            var v = hull.InverseTransformDirection(direction);
            return Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, 360) / 45f) % 8;
        }

        internal void Receive(int source, Vector3 position, float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            var pulse = pulses.FirstOrDefault(p => p.Source == source);
            if (pulse == null)
            {
                pulse = new Pulse
                {
                    Source = source
                };
                pulses.Add(pulse);
            }

            pulse.Position = position;
            pulse.Time = time;
        }

        internal int ActiveMask(float time)
        {
            pulses.RemoveAll(p => time - p.Time > 4f);
            int mask = 0;
            foreach (var p in pulses)
                mask |= 1 << Sector(p.Position - transform.position, Owner != null ? Owner.RootTransform : transform);
            return mask;
        }

        internal int SourceCount(float time)
        {
            ActiveMask(time);
            return pulses.Count;
        }

        bool PlayerOwns()
        {
            return Owner != null && GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == Owner;
        }

        void Update()
        {
            if (!PlayerOwns() || Owner.Neutralized || AarController.InAar || Time.timeScale <= 0 || !RemotePreferences.InstrumentEnabled("Laser Warning Enabled") || !RemotePreferences.InstrumentEnabled("Laser Warning Sound"))
            {
                if (sound != null)
                    sound.Stop();
                return;
            }

            int mask = ActiveMask(Time.time);
            if (mask == 0 || Time.time < nextSound)
                return;
            if (sound == null)
            {
                sound = gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = 0;
                sound.volume = .28f;
                const int rate = 22050;
                var data = new float[rate / 7];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1, t / .008f) * Mathf.Min(1, (data.Length - i) / (rate * .015f));
                    data[i] = Mathf.Sin(t * 2 * Mathf.PI * 1050) * envelope * .4f;
                }

                tone = AudioClip.Create("BVRM LWR pulse", data.Length, 1, rate, false);
                tone.SetData(data, 0);
            }

            sound.PlayOneShot(tone);
            nextSound = Time.time + (pulses.Count > 1 ? .32f : .85f);
        }

        readonly SosnaScopeCanvas warning = new SosnaScopeCanvas();
        void LateUpdate()
        {
            if (!PlayerOwns() || AarController.InAar || AarController.ShowXray ||
                !SosnaScopeCanvas.CanShow(GHPC.Player.PlayerInput.Instance) ||
                !RemotePreferences.InstrumentEnabled("Laser Warning Enabled") ||
                ActiveMask(Time.time) == 0 || GetComponent<SosnaFireControl>()?.IsScopeRendering == true ||
                CameraManager.Instance?.CameraFollow?.IsInFreeFlyMode == true)
            {
                warning.Hide();
                return;
            }
            warning.Begin();
            try { SosnaHud.ExternalWarning(this); }
            finally { warning.End(transform); }
        }

        void OnDisable()
        {
            warning.Hide();
            pulses.Clear();
            if (sound != null)
                sound.Stop();
        }

        void OnDestroy()
        {
            if (tone != null)
                Destroy(tone);
        }

    }

    internal static class LaserEvents
    {
        static readonly FieldInfo Destroyed = AccessTools.Field(typeof(FireControlSystem), "_laserDestroyed");
        static readonly Dictionary<GunnerAI, float> aiDue = new Dictionary<GunnerAI, float>();
        internal static bool Available(FireControlSystem fcs)
        {
            return fcs != null && fcs.MaxLaserRange > 0 && fcs.LaserOrigin != null && Destroyed != null && !Equals(Destroyed.GetValue(fcs), true);
        }

        internal static bool Unobscured(float targetDistance, float smokeDistance)
        {
            return smokeDistance < 0 || targetDistance <= smokeDistance;
        }

        internal static void Deliver(FireControlSystem fcs, Ray ray)
        {
            if (!Available(fcs) || AarController.InAar || Time.timeScale <= 0 || ConstantsAndInfoManager.Instance == null || !RemotePreferences.InstrumentEnabled("Laser Warning Enabled"))
                return;
            if (!SosnaRangefinder.Cast(ray, out var hit, fcs.MaxLaserRange, ConstantsAndInfoManager.Instance.LaserRangefinderLayerMask, fcs))
                return;
            float smoke = -1;
            if (Physics.Raycast(ray, out var obscurer, fcs.MaxLaserRange, 1 << CodeUtils.LAYER_INDEX_VISIBILITYONLY) && obscurer.collider.CompareTag("Smoke"))
                smoke = obscurer.distance;
            if (!Unobscured(hit.distance, smoke))
                return;
            // The independent hull and turret colliders live on separate physics roots.
            // Their armour records still carry the vehicle that owns the hit.
            var target = SosnaTargetBox.ResolveOwner(hit.collider);
            var source = CodeUtils.GetParentUnitFollowAware(fcs.transform);
            if (target == null || target == source || target.Neutralized)
                return;
            var receiver = target.GetComponent<LaserWarning>();
            if (receiver != null)
                receiver.Receive(fcs.GetInstanceID(), ray.origin, Time.time);
        }

        [HarmonyPatch(typeof(FireControlSystem), "DoLase")]
        internal static class ActualPulse
        {
            // Read the final beam after the game fires its laser.
            static void Postfix(FireControlSystem __instance)
            {
                if (Available(__instance))
                    Deliver(__instance, new Ray(__instance.LaserOrigin.position, __instance.LaserOrigin.forward));
            }
        }

        [HarmonyPatch(typeof(GunnerAI), "RunTask")]
        internal static class AiMeasurement
        {
            static void Postfix(GunnerAI __instance, AIVehicleBase.VehicleAITasks task)
            {
                // GHPC's AI LASE task computes ranges directly and never calls DoLase.
                // Emit only while that real task is running, aimed, laser-equipped and unobscured.
                if (task != AIVehicleBase.VehicleAITasks.LASE || !__instance.isActiveAndEnabled || AarController.InAar || Time.timeScale <= 0)
                    return;
                var ai = __instance.GetComponent<UnitAI>();
                if (ai == null || ai.Unit == null || ai.Unit.Neutralized || ai.RangefinderType != AimTimeCalculator.RangeFinderType.Laser || ai.Target == null || !ai.IsAimingAtTarget)
                    return;
                if (GHPC.Player.PlayerInput.Instance != null && GHPC.Player.PlayerInput.Instance.CurrentPlayerUnit == ai.Unit)
                    return;
                if (aiDue.TryGetValue(__instance, out var due) && Time.time < due)
                    return;
                if (aiDue.Count > 256)
                {
                    foreach (var dead in aiDue.Keys.Where(k => k == null).ToArray())
                        aiDue.Remove(dead);
                }

                var info = ai.UCI?.GunnerBrain?.WeaponsModule?.ActiveWeapon;
                var fcs = info != null ? info.Weapon?.FCS : null;
                var target = ai.Target.Owner;
                var receiver = target != null ? target.GetComponent<LaserWarning>() : null;
                if (receiver == null || !Available(fcs))
                    return;
                var point = target.Center != null ? target.Center.position : target.transform.position;
                var direction = point - fcs.LaserOrigin.position;
                if (direction.sqrMagnitude < 1)
                    return;
                aiDue[__instance] = Time.time + 3.5f;
                Deliver(fcs, new Ray(fcs.LaserOrigin.position, direction.normalized));
            }
        }
    }
}
