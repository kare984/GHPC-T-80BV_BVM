using System;
using System.Collections.Generic;
using GHPC;
using LiveRound = GHPC.Weapons.LiveRound;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        enum Zone
        {
            Hull, Left, Right
        }
        sealed class PlateRef
        {
            internal UniformArmor key;
            internal MeshCollider mesh;
            internal int index;
            internal Zone zone;
            internal GameHitBinding set;
        }
        readonly List<PlateRef>[] stacks = { new List<PlateRef>(), new List<PlateRef>(), new List<PlateRef>() };
        Collider[] boundaries = Array.Empty<Collider>();
        static readonly System.Reflection.FieldInfo normalizes = AccessTools.Field(typeof(UniformArmor), "_normalizesHits");
        static readonly Dictionary<UniformArmor, PlateRef> layers = new Dictionary<UniformArmor, PlateRef>();
        static readonly Dictionary<Collider, PlateRef> surfaces = new Dictionary<Collider, PlateRef>();

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            InstallKontakt(harmony);
            harmony.Patch(AccessTools.Method(typeof(LiveRound), "penCheck"),
                prefix: new HarmonyMethod(typeof(GameHitBinding), nameof(EnterContact)),
                finalizer: new HarmonyMethod(typeof(GameHitBinding), nameof(LeaveContact)));
            harmony.Patch(AccessTools.Method(typeof(LiveRound), "createSpall"),
                prefix: new HarmonyMethod(typeof(GameHitBinding), nameof(BackingOnly)));
            harmony.Patch(AccessTools.Method(typeof(UniformArmor), "GetLosThickness"),
                postfix: new HarmonyMethod(typeof(GameHitBinding), nameof(RateStack)));
        }
        void AddLayer(MeshCollider c, Zone z)
        {
            var p = new PlateRef { key = c.GetComponent<UniformArmor>(), mesh = c, index = stacks[(int)z].Count, zone = z, set = this };
            // One laminate is one rated obstruction. Repeated normalisation on
            // internal seams would bend the path away from its own backing.
            normalizes?.SetValue(p.key, false);
            stacks[(int)z].Add(p);
            layers.Add(p.key, p);
            surfaces.Add(c, p);
        }
        void ReleaseLayers()
        {
            foreach (var list in stacks)
                foreach (var entry in list)
                {
                    if (!ReferenceEquals(entry.key, null))
                        layers.Remove(entry.key);
                    if (!ReferenceEquals(entry.mesh, null))
                        surfaces.Remove(entry.mesh);
                }
        }
        void BuildLayers()
        {
            foreach (var pair in view.HitArt)
            {
                string n = pair.Key;
                var a = pair.Value;
                Zone z = n[0] == 'H' ? Zone.Hull : n[1] == 'L' ? Zone.Left : Zone.Right;
                // The primary values describe the package shown on the card.
                // Runtime LOS queries distribute one package across its own leaves.
                var c = Plate("Layer_" + n, a.transform.parent, a.transform.localPosition, Quaternion.identity,
                    view.Query[n], z == Zone.Hull ? 500 : 600, 700, false);
                AddLayer(c, z);
            }
        }

        // Prepare a short-lived record for this projectile only. GHPC pools
        // LiveRounds, but creates a fresh ShotInfo each time. Multiple child
        // projectiles and simultaneous hits therefore have independent state.
        // Only the native contact on one of our surfaces may debit a layer.
        internal sealed class Passage
        {
            internal readonly Span[] zones = { new Span(), new Span(), new Span() };
            internal sealed class Span
            {
                internal Vector3 start, direction;
                internal int seen;
                internal float spent;
                internal void Begin(Vector3 point, Vector3 dir)
                {
                    if ((start - point).sqrMagnitude <= 3.24f && Vector3.Dot(direction, dir) > .90f)
                        return;
                    start = point;
                    direction = dir;
                    spent = 0;
                    seen = 0;
                }
            }
        }
        // No long lived reference to an old mission through the round pool.
        readonly ConditionalWeakTable<GHPC.Weapons.ShotInfo, Passage> crossings = new ConditionalWeakTable<GHPC.Weapons.ShotInfo, Passage>();
        internal struct Contact
        {
            internal UniformArmor surface;
            internal Passage pass;
            internal bool backing;
        }
        [ThreadStatic] static Contact current;
        static void EnterContact(LiveRound __instance, Collider __0, out Contact __state)
        {
            __state = current;
            current = default;
            if (surfaces.Count == 0 || ReferenceEquals(__0, null) || !surfaces.TryGetValue(__0, out var p))
                return;
            var shot = __instance.ShotInfo;
            if (shot == null)
                return;
            current = new Contact { surface = p.key, pass = p.set.crossings.GetValue(shot, NewPassage) };
        }
        static Passage NewPassage(GHPC.Weapons.ShotInfo shot) => new Passage();
        static void LeaveContact(Contact __state)
        {
            current = __state;
        }

        // GHPC calls this after penetration only. Unrelated armour, other
        // vehicles and nested contacts always retain the native behaviour.
        static bool BackingOnly(object __0) => current.pass == null ||
            !ReferenceEquals(current.surface, __0) || current.backing;

        // Standalone inspectors have no shot: they may ask for an isolated
        // leaf. In combat accept a debit only when its mesh is actually hit.
        static void RateStack(UniformArmor __instance, ResistanceType __0, Vector3 __1, Vector3 __3, bool __5, ref float __result)
        {
            if (__5 || !layers.TryGetValue(__instance, out var p))
                return;
            var pass = ReferenceEquals(current.surface, __instance) ? current.pass : null;
            __result = p.set.Rating(p, __0 == ResistanceType.KE, __1, __3, pass);
        }
        // A layer at the silhouette can be thinner than a single step in
        // scene coordinates. Only defer a share if the following surface is
        // stable under rounding the world-space contact to float precision.
        // Otherwise account for that grazing leaf in the current group.
        static bool Stable(MeshCollider c, Ray ray)
        {
            float tolerance = Mathf.Max(.0005f, ray.origin.magnitude * 3e-7f);
            Vector3 d = ray.direction;
            var side = Vector3.Cross(d, Mathf.Abs(d.y) < .8f ? Vector3.up : Vector3.right).normalized;
            var up = Vector3.Cross(side, d);
            var origin = ray.origin;
            bool Test(Vector3 shift) => c.Raycast(new Ray(origin + shift, d), out _, 3.7f);
            return Test(side * tolerance) && Test(-side * tolerance) && Test(up * tolerance) && Test(-up * tolerance);
        }
        // On the stock hull some compartment faces run through the final
        // laminate. Don't defer resistance to a face the game can step over
        // when it enters that compartment. Never change the native volumes.
        float Limit(Ray ray, float depth)
        {
            float limit = 3.7f;
            foreach (var c in boundaries)
            {
                if (!c || !c.enabled || !c.bounds.IntersectRay(ray) || !c.Raycast(ray, out var hit, limit))
                    continue;
                if (hit.distance >= depth - .01f)
                    limit = hit.distance;
            }
            return limit - .015f;
        }
        // Native GHPC advances a projectile by a short step after contact.
        // Some BV seams are closer than this. Rate coincident entry faces
        // together, with a per-shot bit mask to avoid charging the same face twice.
        float Rating(PlateRef leaf, bool kinetic, Vector3 point, Vector3 direction, Passage pass)
        {
            int zone = (int)leaf.zone;
            float target = kinetic ? (zone == 0 ? 500f : 600f) : 700f;
            var group = stacks[zone];
            var state = pass?.zones[zone];
            Vector3 dir = direction.normalized;
            if (dir.sqrMagnitude < .5f)
                return target / group.Count;
            state?.Begin(point, dir);
            if (state != null && (state.seen & (1 << leaf.index)) != 0)
                return 0f;
            // All contacts in this package are measured along the same line.
            var ray = state == null ? new Ray(point - dir * 1.85f, dir) :
                new Ray(state.start - state.direction * 1.85f, state.direction);
            int count = 1, here = 1, mask = 1 << leaf.index;
            bool later = false;
            float depth = Vector3.Dot(point - ray.origin, ray.direction);
            float limit = state == null ? 3.7f : Limit(ray, depth);
            foreach (var item in group)
            {
                if (item == leaf)
                    continue;
                var c = item.mesh;
                if (!c || !c.enabled || !c.bounds.IntersectRay(ray) || !c.Raycast(ray, out var hit, 3.7f))
                    continue;
                ++count;
                if (state == null)
                    continue;
                float step = hit.distance - depth;
                if ((state.seen & (1 << item.index)) != 0)
                    continue;
                if (step > .0105f && hit.distance < limit && Stable(c, ray))
                    later = true;
                else if (step >= -.002f)
                {
                    mask |= 1 << item.index;
                    ++here;
                }
            }
            if (state == null)
                return target / count;
            state.seen |= mask;
            float remaining = Mathf.Max(0, target - state.spent);
            float amount = later ? Mathf.Min(remaining, target * here / count) : remaining;
            state.spent += amount;
            current.backing = amount > 0f && state.spent >= target - .001f;
            return amount;
        }
    }
}
