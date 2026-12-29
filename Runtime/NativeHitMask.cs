using System;
using System.Collections.Generic;
using System.Linq;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.BV
{
    // Disable only the retired template's game raycast proxies. Physical driving,
    // ground contacts, broadphase groups and replacement artwork are not edited.
    internal sealed class NativeHitMask
    {
        sealed class Saved
        {
            internal bool enabled; internal RaycastColliderGroup group;
        }
        // The renderer and physical hull can be detached from the vehicle at runtime.
        // Index both the owning vehicle and its captured game groups, not display names.
        static readonly Dictionary<Vehicle, NativeHitMask> owners = new Dictionary<Vehicle, NativeHitMask>();
        static readonly Dictionary<RaycastColliderGroup, NativeHitMask> byGroup = new Dictionary<RaycastColliderGroup, NativeHitMask>();
        static readonly Dictionary<Collider, NativeHitMask> byHit = new Dictionary<Collider, NativeHitMask>();
        static readonly System.Reflection.FieldInfo members = AccessTools.Field(typeof(RaycastColliderGroup), "childColliders");
        static readonly System.Reflection.FieldInfo children = AccessTools.Field(typeof(RaycastColliderGroup), "childGroups");
        static readonly System.Reflection.FieldInfo state = AccessTools.Field(typeof(RaycastColliderGroup), "currentState");
        static bool installed;
        readonly Vehicle owner;
        readonly Transform art;
        readonly AmmoInspectionMask ammo;

        readonly Dictionary<Collider, Saved> tracked = new Dictionary<Collider, Saved>();
        readonly HashSet<RaycastColliderGroup> groups = new HashSet<RaycastColliderGroup>();
        readonly List<RaycastColliderGroup> groupBuffer = new List<RaycastColliderGroup>();
        readonly List<Collider> colliderBuffer = new List<Collider>();
        readonly List<Collider> stale = new List<Collider>();
        int last = -1;
        internal IEnumerable<RaycastColliderGroup> Groups => groups;
        internal IEnumerable<Collider> Members(RaycastColliderGroup group) =>
            members.GetValue(group) as List<Collider> ?? Enumerable.Empty<Collider>();

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var enable = AccessTools.Method(typeof(RaycastColliderGroup), "EnableChildren");
            if (enable == null || members == null || state == null)
                throw new MissingMethodException("Game raycast group lifecycle unavailable");
            harmony.Patch(enable, prefix: new HarmonyMethod(typeof(NativeHitMask), nameof(BeforeEnable)),
                postfix: new HarmonyMethod(typeof(NativeHitMask), nameof(AfterEnable)));

            installed = true;
        }
        internal NativeHitMask(Vehicle owner, Transform art, AmmoInspectionMask ammo)
        {
            if (!installed)
                throw new InvalidOperationException("Native hit filter not installed");
            this.owner = owner;
            this.art = art;
            this.ammo = ammo;
            owners[owner] = this;
        }
        bool Peer(Transform t)
        {
            var v = t ? t.GetComponentInParent<Vehicle>(true) : null;
            return v && v != owner;
        }
        bool OwnGroup(RaycastColliderGroup g) => g && owner && art && !Peer(g.transform) &&
            !g.transform.IsChildOf(art) && (groups.Contains(g) || g.GetComponentInParent<Vehicle>(true) == owner);
        bool fittedHull;
        internal void UseFittedHull()
        {
            fittedHull = true;
            Refresh();
        }

        // Only the raycast surfaces rebuilt on our rig are superseded.
        bool Replaced(Collider c)
        {
            switch (c.name)
            {
                case "side plate variable":
                case "side plate variable002":
                case "lower glacis":
                case "hull rear":
                    return fittedHull;
                case "hull floor":
                case "hull upper":
                case "skirt":
                case "skirt 1":
                case "mud flap":
                case "mud flap 1":
                case "mud flap 2":
                case "mud flap 3":
                case "tinwork":
                case "tinwork001":
                case "ZIP box":
                case "ZIP box001":
                case "plow":
                case "plow attachments top":
                case "plow attachments bottom":
                case "sight armour":
                case "sight hood":
                case "night sight armour":
                case "Commander_Cupola_Ring":
                case "Commander_Periscope_TNPA-65A_001":
                case "Commander_Periscope_TNPA-65A_002":
                case "Commander_Sight_TKN-3M":
                case "Commnader_Periscope_TNPO-160_001":
                case "Commnader_Periscope_TNPO-160_002":
                case "Gunner_Periscope_TNPA-65A_001":
                case "Driver_Periscope_TNPO-160_001":
                case "Driver_Periscope_TNPO-160_002":
                case "Driver_Periscope_TNPO-160_003":
                case "peri armour":
                case "gunner's hatch":
                case "hatch":
                case "TurretRingNotSureAboutTheCrossection":
                case "IdlerWheel_001":
                case "IdlerWheel_002":
                case "SprocketWheel_001":
                case "SprocketWheel_002":
                case "16mm applique":
                case "45mm plate":
                case "50mm texolite insert":
                case "60mm plate":
                case "cheek inserts":
                case "turret casting":
                case "mantlet":
                case "Gun_2A46-2":
                case "Gun_Breach_Gun_Breach_BitsThatRecoil":
                case "Gun_Breach_BitsThatDontRecoil":
                case "MG_Coax_PKT_7.62mm":
                case "Autoloader_MZ":
                case "luna cover --r--":
                case "Luna":
                case "Gun_Elevation_ManualDrive":
                case "Turret_ManualDrive":
                case "Gunner_Sight_1G42":
                case "Gunner_Sight_TPN‑3‑49":
                case "LRF hit zone":
                case "Engine_GTD-1000TF":
                case "Gearbox_001":
                case "Gearbox_002":
                case "Radiator_EngineOil_001":
                case "Radiator_TransmissionOil_001":
                case "Tracks_Left_001":
                case "Tracks_Left_002":
                    return true;
                default:
                    return c.name.StartsWith("hitzone ", StringComparison.Ordinal) ||
                        c.name.StartsWith("RoadWheel_", StringComparison.Ordinal);
            }
        }
        bool Eligible(Collider c) => owner && art && c && c.gameObject.layer == CodeUtils.LAYER_INDEX_RAYCAST_ONLY &&
            !GameHitBinding.Owns(c) && !c.transform.IsChildOf(art) && !Peer(c.transform) && !(ammo?.OwnsHit(c) ?? false);
        void Mask(Collider c, RaycastColliderGroup g)
        {
            if (!Eligible(c) || !Replaced(c))
                return;
            if (!tracked.TryGetValue(c, out var saved))
                tracked[c] = saved = new Saved { enabled = c.enabled, group = g };
            else if (g)
                saved.group = g;
            byHit[c] = this;
            if (c.enabled)
                c.enabled = false;
        }
        void MaskGroup(RaycastColliderGroup g)
        {
            if (!OwnGroup(g))
                return;
            groups.Add(g);
            byGroup[g] = this;
            if (members.GetValue(g) is List<Collider> list)
                foreach (var c in list)
                    Mask(c, g);
        }
        void Forget(Collider c, RaycastColliderGroup current = null)
        {
            if (!tracked.TryGetValue(c, out var saved))
                return;
            tracked.Remove(c);
            if (byHit.TryGetValue(c, out var binding))
            {
                if (binding != this) return;
                byHit.Remove(c);
            }
            if (!c || ammo?.OwnsHit(c) == true)
                return;
            var g = current ? current : saved.group;
            c.enabled = g && members.GetValue(g) is List<Collider> list && list.Contains(c) &&
                state.GetValue(g) is RaycastColliderGroup.State s ? s == RaycastColliderGroup.State.Enabled : saved.enabled;
        }
        // At mission start GHPC can detach its hull/turret before our first
        // Update. Its grouped raycast tree keeps the authoritative references.
        // Follow this instance's tree only, never search by vehicle name.
        void Gather(RaycastColliderGroup group)
        {
            if (!group || Peer(group.transform) || group.transform.IsChildOf(art))
                return;
            groups.Add(group);
            byGroup[group] = this;
            if (!(children?.GetValue(group) is List<RaycastColliderGroup> nested))
                return;
            foreach (var child in nested)
                if (child && !groups.Contains(child))
                    Gather(child);
        }
        bool LostGroup(RaycastColliderGroup g)
        {
            if (OwnGroup(g)) return false;
            if (byGroup.TryGetValue(g, out var active) && active == this)
                byGroup.Remove(g);
            return true;
        }
        internal void Refresh()
        {
            if (!owner || !art)
                return;
            groups.RemoveWhere(LostGroup);
            groupBuffer.Clear();
            owner.GetComponentsInChildren(true, groupBuffer);
            foreach (var g in groupBuffer)
                if (OwnGroup(g))
                    Gather(g);
            var crew = owner.CrewManager;
            if (crew && crew.CrewMembers != null)
                foreach (var person in crew.CrewMembers)
                {
                    if (person == null || !person.BodyPartRegistry)
                        continue;
                    var group = person.BodyPartRegistry.GetComponentInParent<RaycastColliderGroup>(true);
                    if (group && CodeUtils.GetParentUnitFollowAware(group.transform) == owner)
                        Gather(group);
                }
            foreach (var g in groups)
                MaskGroup(g);
            colliderBuffer.Clear();
            owner.GetComponentsInChildren(true, colliderBuffer);
            foreach (var c in colliderBuffer)
                if (Eligible(c) && c.GetComponentInParent<Vehicle>(true) == owner)
                    Mask(c, null);
            Enforce(true);
            if (last != tracked.Count)
            {
                last = tracked.Count;
                MelonLogger.Msg("[T80BV] template game hit filter masked=" + last + " enabled=" + EnabledCount() + " groups=" + groups.Count);
            }
        }
        int EnabledCount()
        {
            int n = 0;
            foreach (var c in tracked.Keys)
                if (c && c.enabled)
                    ++n;
            return n;
        }
        internal void Step() => Enforce(false);
        void Enforce(bool audit)
        {
            // Ownership and eligibility are fully reconciled by Refresh. Check an
            // override immediately if anything actually makes it hittable again.
            stale.Clear();
            foreach (var c in tracked.Keys)
            {
                if (!c) stale.Add(c);
                else if (audit || c.enabled)
                {
                    if (!Eligible(c)) stale.Add(c);
                    else if (c.enabled) c.enabled = false;
                }
            }
            foreach (var c in stale) Forget(c);
            stale.Clear();
        }
        static void BeforeEnable(RaycastColliderGroup.State ___currentState, out bool __state)
        {
            __state = ___currentState != RaycastColliderGroup.State.Enabled;
        }
        static void AfterEnable(RaycastColliderGroup __instance, bool __state, List<Collider> ___childColliders)
        {
            // Repeated requests only extend GHPC's four-frame lease. No collider
            // changed. Do not walk the fleet on a camera ray or every projectile.
            if (!__state || owners.Count == 0 || !__instance || ___childColliders == null) return;
            byGroup.TryGetValue(__instance, out var mask);
            var current = __instance.GetComponentInParent<Vehicle>(true);
            if (current && (mask == null || mask.owner != current))
                owners.TryGetValue(current, out mask);
            bool owned = mask != null && mask.OwnGroup(__instance);
            if (owned)
            {
                mask.groups.Add(__instance);
                byGroup[__instance] = mask;
            }
            foreach (var c in ___childColliders)
            {
                if (!c) continue;
                if (byHit.TryGetValue(c, out var previous))
                {
                    if (previous == mask && owned && mask.Eligible(c))
                    {
                        previous.tracked[c].group = __instance;
                        if (c.enabled) c.enabled = false;
                        continue;
                    }
                    if (current || !previous.Eligible(c))
                        previous.Forget(c, __instance);
                    else if (!owned && c.enabled) c.enabled = false;
                }
                if (owned) mask.Mask(c, __instance);
            }
        }
        internal void Release()
        {
            if (owners.TryGetValue(owner, out var active) && active == this)
                owners.Remove(owner);
            foreach (var g in groups)
                if (byGroup.TryGetValue(g, out var bound) && bound == this)
                    byGroup.Remove(g);
            stale.Clear();
            stale.AddRange(tracked.Keys);
            foreach (var c in stale)
                Forget(c);
            stale.Clear();
            groups.Clear();
        }
    }
}
