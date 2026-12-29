using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using Reticle;
using UnityEngine;

namespace Kare.BV
{
    // Rebind the native slots and keep the game's damage, night processing
    // and linked sight transitions.
    internal sealed class StationBinding
    {
        static readonly Dictionary<WeaponSystem, VisualBinding> owners = new Dictionary<WeaponSystem, VisualBinding>();
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var method = AccessTools.Method(typeof(WeaponSystem), "Fire", new[] { typeof(IUnit) });
            if (method == null)
                throw new MissingMethodException("WeaponSystem.Fire");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(StationBinding), nameof(PrepareFire)));

            installed = true;
        }
        // A shot can precede LateUpdate. Never touch a weapon belonging to
        // the template or to any other vehicle.
        static void PrepareFire(WeaponSystem __instance)
        {
            if (owners.TryGetValue(__instance, out var binding) && binding)
                binding.BeforeFire();
        }

        sealed class Anchor
        {
            readonly Transform source, parent, target;
            readonly Vector3 offset, saved;
            internal Anchor(Transform source, Transform target, Vector3 offset)
            {
                this.source = source;
                this.target = target;
                this.offset = offset;
                parent = source.parent;
                saved = source.localPosition;
            }
            internal void Align()
            {
                if (source && target && source.parent == parent)
                    source.position = target.TransformPoint(offset);
            }
            internal void Restore()
            {
                if (source && source.parent == parent)
                    source.localPosition = saved;
            }
        }
        readonly List<Anchor> anchors = new List<Anchor>();
        readonly Vehicle owner;
        readonly VisualBinding binding;
        readonly ExteriorRig rig;
        readonly List<WeaponSystem> guns = new List<WeaponSystem>();
        readonly ExteriorRig.Node barrel;
        readonly Vector3 rest;
        float recoil;
        readonly CameraSlot day, night;
        readonly SosnaFireControl sosna;
        readonly Anchor head;
        readonly FireControlSystem fcs;
        readonly GunnerThermal thermal;
        readonly SightDisplay display = new SightDisplay();
        readonly ReticleLight illumination = new ReticleLight();
        readonly List<PostMeshComp> original = new List<PostMeshComp>();
        readonly List<bool> enabled = new List<bool>();
        readonly List<Canvas> indicators = new List<Canvas>();
        readonly List<bool> visible = new List<bool>();
        AmmoType lastLoaded;
        void Remember(CameraSlot slot)
        {
            if (!slot)
                return;
            foreach (var pass in slot.GetComponentsInChildren<PostMeshComp>(true))
            {
                if (!pass || original.Contains(pass))
                    continue;
                original.Add(pass);
                enabled.Add(pass.enabled);
            }
            foreach (var c in slot.GetComponentsInChildren<Canvas>(true))
            {
                if (!c || indicators.Contains(c))
                    continue;
                indicators.Add(c);
                visible.Add(c.enabled);
            }
        }
        WeaponSystem gun, pkt;
        WeaponSystemInfo linkedCoax;
        bool oldCoaxExclusion;
        internal bool Uses(CameraSlot slot) => slot && (slot == day || slot == night || (sosna && sosna.IsScopeRendering));
        void Position(CameraSlot slot, Vector3 glass)
        {
            if (!slot)
                return;
            var node = rig["bone_turret"];
            anchors.Add(new Anchor(slot.transform, node.joint, Quaternion.Inverse(node.basis) * (glass - node.pivot)));
        }
        internal StationBinding(Vehicle v, ExteriorRig model, VisualBinding link)
        {
            owner = v;
            rig = model;
            binding = link;
            barrel = rig["bone_gun_barrel"];
            rest = barrel.joint.localPosition;
            var commander = rig["bone_mg_aa_h_01"];
            foreach (var slot in owner.GetComponentsInChildren<CameraSlot>(true))
            {
                if (slot.GetComponentInParent<Vehicle>(true) != v)
                    continue;
                if (slot.name.StartsWith("1G42", StringComparison.Ordinal))
                    day = slot;
                if (slot.name == "commander head")
                    // Look over the left shoulder of the NSVT receiver. The K-10T
                    // support runs up the other side of the cupola.
                    head = new Anchor(slot.transform, commander.joint, new Vector3(-.205f, .572f, -.055f));
            }
            if (day && rig.Variant.Modern)
            {
                night = day.LinkedNightSight;
                Remember(day);
                Remember(night);
                sosna = SosnaFireControl.Arm(owner, rig);
            }
            else if (day)
            {
                night = day.LinkedNightSight;
                Remember(day);
                Remember(night);
                if (night)
                    thermal = new GunnerThermal(day, night);
                Position(day, rig["bone_camera_gunner"].pivot + Vector3.forward * .075f);
                Position(night, new Vector3(-.739f, 2.166f, .396f));
                fcs = day.GetComponent<FireControlSystem>();
                MelonLogger.Msg("[T80BV] sight " + day.name + " + " + night?.name + " laser=" + fcs?.MaxLaserRange);
            }
            Register();
        }
        void Register()
        {
            if (!owner.WeaponsManager || owner.WeaponsManager.Weapons == null)
                return;
            foreach (var info in owner.WeaponsManager.Weapons)
            {
                if (info == null)
                    continue;
                var weapon = info.Weapon;
                if (!weapon || !weapon.MuzzleIdentity || owners.ContainsKey(weapon))
                    continue;
                bool main = info.Role == WeaponSystemRole.MainGun;
                if (!main && info.Role != WeaponSystemRole.Coaxial)
                    continue;
                var target = rig[main ? "emtr_gun_flame" : "emtr_mg_flame_01"].joint;
                anchors.Add(new Anchor(weapon.MuzzleIdentity, target, Vector3.zero));
                owners.Add(weapon, binding);
                guns.Add(weapon);
                if (main)
                {
                    gun = weapon;
                    weapon.Fired += Recoil;
                }
                else
                {
                    pkt = weapon;
                    // The BV donor excludes the PKT from the crew's selection
                    // callback. Let GHPC bind the selected feed and restore the
                    // main round through the same path on the way back.
                    if (info.FCS && info.FCS == weapon.FCS)
                    {
                        linkedCoax = info;
                        oldCoaxExclusion = info.ExcludeFromFcsUpdates;
                        info.ExcludeFromFcsUpdates = false;
                    }
                }
            }
        }
        void Recoil(AmmoType round, LiveRound shot)
        {
            recoil = .34f;
        }
        internal void Align()
        {
            if (sosna && sosna.UsingCommander)
                sosna.AlignCommander();
            else
                head?.Align();
            foreach (var a in anchors)
                a.Align();
        }
        internal void Step()
        {
            thermal?.Step();
            if (guns.Count < 2)
                Register();
            if (recoil > 0)
            {
                float t = .34f - recoil;
                float value = t < .047f ? Mathf.Sin(Mathf.PI * .5f * t / .047f) : Mathf.SmoothStep(1, 0, (t - .047f) / .293f);
                recoil = Mathf.Max(0, recoil - Time.deltaTime);
                barrel.joint.localPosition = rest - barrel.axis * (recoil > 0 ? value * .23f : 0);
            }
            Align();
            if (rig.Variant.Modern)
            {
                if (sosna && sosna.IsInstalled)
                {
                    sosna.AlignPupils();
                    if (sosna.IsGunnerOpticActive)
                        HideTemplate();
                }
                return;
            }
            var eye = CameraSlot.ActiveInstance;
            if (!Uses(eye) || !fcs)
            {
                display.Hide();
                return;
            }
            var input = PlayerInput.Instance;
            var cam = CameraManager.MainCam;
            if (!cam || cam.transform.parent != eye.transform || !input || input.CurrentPlayerUnit != owner ||
                input.IsMapActive || input.SuspendCameraInputs || WorldScript.HideHud || AarController.InAar ||
                (input.MenuController != null && input.MenuController.HasActiveMenu))
            {
                display.Hide();
                return;
            }
            HideTemplate();
            bool coaxial = pkt && input.CurrentPlayerWeapon?.Weapon == pkt;
            // Do not turn the drum just for a queued round. During the
            // reload use the last loaded type until the native breech changes.
            if (gun && gun.Feed && gun.Feed.AmmoTypeInBreech != null)
                lastLoaded = gun.Feed.AmmoTypeInBreech;
            var ammo = coaxial ? pkt.CurrentAmmoType : lastLoaded ?? gun?.CurrentAmmoType ?? fcs.CurrentAmmoType;
            string code = ammo?.Name ?? "";
            int mode = coaxial ? 4 : code.Contains("9M") || ammo != null && ammo.Guidance != AmmoType.GuidanceType.Unguided ? 3 :
                code.Contains("3BK") || code.Contains("HEAT") ? 2 : code.Contains("3OF") || code.Contains("HE-") ? 1 : 0;
            var feed = gun ? gun.Feed : null;
            bool loaded = feed && feed.AmmoTypeInBreech != null && !feed.Reloading && !feed.Cycling;
            display.Show(cam.fieldOfView, fcs.CurrentRange, eye == night, mode, fcs.ReportedRange, fcs.RangeInvalid || fcs.FcsFault, loaded, eye == day && illumination.Read(eye));
        }
        void HideTemplate()
        {
            foreach (var c in indicators)
                if (c && c.enabled)
                    c.enabled = false;
            foreach (var pass in original)
                if (pass && pass.enabled)
                {
                    pass.enabled = false;
                    NativeInspection.Suppress(pass.GetComponent<Renderer>());
                }
        }
        internal void Suspend()
        {
            display.Hide();
        }
        internal void Release()
        {
            display.Release();
            for (int i = 0; i < original.Count; i++)
                if (original[i])
                    original[i].enabled = enabled[i];
            for (int i = 0; i < indicators.Count; i++)
                if (indicators[i])
                    indicators[i].enabled = visible[i];
            if (linkedCoax != null) linkedCoax.ExcludeFromFcsUpdates = oldCoaxExclusion;
            thermal?.Release();
            if (sosna)
                UnityEngine.Object.Destroy(sosna);
            head?.Restore();
            foreach (var a in anchors)
                a.Restore();
            foreach (var weapon in guns)
            {
                owners.Remove(weapon);
                if (weapon)
                    weapon.Fired -= Recoil;
            }
        }
    }
}
