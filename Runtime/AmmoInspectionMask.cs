using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Vehicle;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Weaponry;
using GHPC.Weapons;
using GameAmmoRack = GHPC.Weapons.AmmoRack;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.BV
{
    // The game's rack slots can remain valid after visual hierarchies are detached.
    // Ammo visuals are pooled, so suppress rendering only while a particular slot owns them.
    internal sealed class AmmoInspectionMask
    {
        sealed class Original
        {
            public Transform slot;
            public bool off;
        }
        sealed class OriginalHit
        {
            public Transform slot;
            public bool enabled;
        }
        static readonly HashSet<AmmoInspectionMask> all = new HashSet<AmmoInspectionMask>();
        static bool installed;
        readonly Vehicle owner;
        readonly Transform replacement;
        readonly HashSet<GameAmmoRack> racks = new HashSet<GameAmmoRack>();
        readonly Dictionary<Renderer, Original> hidden = new Dictionary<Renderer, Original>();
        readonly List<Renderer> stale = new List<Renderer>();
        readonly Dictionary<Collider, OriginalHit> suppressedHits = new Dictionary<Collider, OriginalHit>();
        readonly List<Collider> staleHits = new List<Collider>();
        static readonly System.Reflection.FieldInfo groupState = AccessTools.Field(typeof(RaycastColliderGroup), "currentState");
        static readonly System.Reflection.FieldInfo groupMembers = AccessTools.Field(typeof(RaycastColliderGroup), "childColliders");
        int reported = -1;
        int reportedHits = -1;

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            try
            {
                var method = AccessTools.Method(typeof(GameAmmoRack), "SpawnVisualPrefab",
                    new[] { typeof(GameObject), typeof(Transform), typeof(AmmoType) });
                var enable = AccessTools.Method(typeof(RaycastColliderGroup), "EnableChildren");
                if (method == null || method.ReturnType != typeof(GameObject))
                    throw new MissingMethodException("AmmoRack.SpawnVisualPrefab");
                if (enable == null || enable.ReturnType != typeof(bool) || groupState == null || groupMembers == null)
                    throw new MissingMethodException("RaycastColliderGroup.EnableChildren/state");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(AmmoInspectionMask), nameof(AfterSpawn)));
                harmony.Patch(enable, postfix: new HarmonyMethod(typeof(AmmoInspectionMask), nameof(AfterEnableChildren)));
                installed = true;
                MelonLogger.Msg("[T80BV] ammo visual and hit proxy filters ready");
            }
            catch (Exception e) { MelonLogger.Warning("[T80BV] ammo visual spawn filter unavailable: " + e.Message); }
        }
        internal AmmoInspectionMask(Vehicle vehicle, Transform model)
        {
            owner = vehicle;
            replacement = model;

            all.Add(this);
            RefreshRacks();
        }
        bool Peer(Transform t)
        {
            var v = t ? t.GetComponentInParent<Vehicle>(true) : null;
            return v && v != owner;
        }
        bool OwnedRack(GameAmmoRack r) => r && !Peer(r.transform) &&
            (racks.Contains(r) || r.GetComponentInParent<Vehicle>(true) == owner);
        void RefreshRacks()
        {
            if (!owner)
                return;
            racks.RemoveWhere(r => !r || Peer(r.transform));
            var manager = owner.LoadoutManager;
            if (manager && manager.RackLoadouts != null)
                foreach (var entry in manager.RackLoadouts)
                    if (entry != null && entry.Rack && !Peer(entry.Rack.transform))
                        racks.Add(entry.Rack);
            foreach (var r in owner.GetComponentsInChildren<GameAmmoRack>(true))
                if (r && !Peer(r.transform))
                    racks.Add(r);
        }
        internal static bool IsAmmoHierarchy(Renderer r) => r &&
            (r.GetComponentInParent<AmmoStoredVisual>(true) != null ||
             r.GetComponentInParent<AmmoVisualPlaceholder>(true) != null);
        bool Valid(Renderer r, Transform slot) => owner && replacement && slot && r &&
            r.transform.IsChildOf(slot) && !r.transform.IsChildOf(replacement) &&
            !Peer(slot) && !Peer(r.transform) && !(r is ParticleSystemRenderer) && !(r is TrailRenderer);
        bool ValidHit(Collider c, Transform slot) => owner && replacement && slot && c &&
            c.gameObject.layer == CodeUtils.LAYER_INDEX_RAYCAST_ONLY &&
            c.transform.IsChildOf(slot) && !c.transform.IsChildOf(replacement) && !Peer(slot) && !Peer(c.transform);
        void AddHitRoot(Transform root, Transform slot, Dictionary<Collider, Transform> found)
        {
            if (!root || !slot || !root.IsChildOf(slot) || Peer(root) || Peer(slot))
                return;
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
                if (ValidHit(c, slot))
                    found[c] = slot;
        }
        void AddPairHits(Transform slot, Dictionary<Collider, Transform> found)
        {
            if (!slot || Peer(slot))
                return;
            // Only the instantiated round/charge visual, never the slot or rack
            // structure itself. Only the engine's game raycast proxy layer.
            Transform paired = null;
            if (slot.TryGetComponent<AmmoVisualPlaceholder>(out var placeholder))
                paired = placeholder.PairedChargeSlot;
            foreach (var visual in slot.GetComponentsInChildren<AmmoStoredVisual>(true))
            {
                if (!visual || visual.transform == slot)
                    continue;
                AddHitRoot(visual.transform, slot, found);
                if (visual.ChargeVisual && paired)
                    AddHitRoot(visual.ChargeVisual, paired, found);
            }
        }
        Dictionary<Collider, Transform> CollectHits()
        {
            var found = new Dictionary<Collider, Transform>();
            foreach (var rack in racks)
            {
                if (!OwnedRack(rack))
                    continue;
                if (rack.VisualSlots != null)
                    foreach (var slot in rack.VisualSlots)
                        AddPairHits(slot, found);
                foreach (var placeholder in rack.GetComponentsInChildren<AmmoVisualPlaceholder>(true))
                    if (placeholder)
                        AddPairHits(placeholder.transform, found);
            }
            return found;
        }
        void TrackHit(Collider c, Transform slot)
        {
            if (!ValidHit(c, slot))
                return;
            if (!suppressedHits.TryGetValue(c, out var original))
                suppressedHits.Add(c, original = new OriginalHit { enabled = c.enabled });
            original.slot = slot;
            if (c.enabled)
                c.enabled = false;
        }
        void ForgetHit(Collider c)
        {
            if (!suppressedHits.TryGetValue(c, out var original))
                return;
            if (c)
            {
                // A pooled visual may now be registered in a different game's
                // collider group. Respect that group's current state on release.
                bool enabled = original.enabled;
                for (var t = c.transform; t; t = t.parent)
                    if (t.TryGetComponent<RaycastColliderGroup>(out var group) &&
                        groupMembers?.GetValue(group) is List<Collider> members && members.Contains(c) &&
                        groupState?.GetValue(group) is RaycastColliderGroup.State state)
                    {
                        enabled = state == RaycastColliderGroup.State.Enabled;
                        break;
                    }
                c.enabled = enabled;
            }
            suppressedHits.Remove(c);
        }
        void RefreshHits()
        {
            var current = CollectHits();
            staleHits.Clear();
            foreach (var entry in suppressedHits)
                if (!current.ContainsKey(entry.Key))
                    staleHits.Add(entry.Key);
            foreach (var c in staleHits)
                ForgetHit(c);
            staleHits.Clear();
            foreach (var entry in current)
                TrackHit(entry.Key, entry.Value);
            if (reportedHits != suppressedHits.Count)
            {
                reportedHits = suppressedHits.Count;
                MelonLogger.Msg("[T80BV] native ammo game hit proxies suppressed=" + reportedHits);
            }
        }
        void StepHits()
        {
            staleHits.Clear();
            foreach (var entry in suppressedHits)
                if (!ValidHit(entry.Key, entry.Value.slot))
                    staleHits.Add(entry.Key);
                else if (entry.Key.enabled)
                    entry.Key.enabled = false;
            foreach (var c in staleHits)
                ForgetHit(c);
            staleHits.Clear();
        }
        static void AfterEnableChildren()
        {
            // GHPC explicitly re-enables its raycast proxy layer before queries.
            // Only re-mask tracked native round/charge proxies of this vehicle.
            foreach (var mask in all)
                mask.StepHits();
        }
        void AddSlot(Transform slot, Dictionary<Renderer, Transform> found)
        {
            if (!slot || Peer(slot))
                return;
            foreach (var r in slot.GetComponentsInChildren<Renderer>(true))
                if (Valid(r, slot))
                    found[r] = slot;
        }
        void AddPair(Transform slot, Dictionary<Renderer, Transform> found)
        {
            AddSlot(slot, found);
            if (slot && slot.TryGetComponent<AmmoVisualPlaceholder>(out var p))
                AddSlot(p.PairedChargeSlot, found);
        }
        internal Dictionary<Renderer, Transform> Collect()
        {
            RefreshRacks();
            var found = new Dictionary<Renderer, Transform>();
            foreach (var rack in racks)
            {
                if (!OwnedRack(rack))
                    continue;
                if (rack.VisualSlots != null)
                    foreach (var slot in rack.VisualSlots)
                        AddPair(slot, found);
                // Account for placeholders before the game has finished indexing slots.
                foreach (var placeholder in rack.GetComponentsInChildren<AmmoVisualPlaceholder>(true))
                    if (placeholder)
                        AddPair(placeholder.transform, found);
            }
            return found;
        }
        void Track(Renderer r, Transform slot)
        {
            if (!Valid(r, slot))
                return;
            if (!hidden.TryGetValue(r, out var original))
                hidden.Add(r, original = new Original { off = r.forceRenderingOff });
            original.slot = slot;
            if (!r.forceRenderingOff)
                r.forceRenderingOff = true;
        }
        void Forget(Renderer r)
        {
            if (!hidden.TryGetValue(r, out var original))
                return;
            if (r)
                r.forceRenderingOff = original.off;
            hidden.Remove(r);
        }
        internal void Refresh(Dictionary<Renderer, Transform> current)
        {
            stale.Clear();
            foreach (var entry in hidden)
                if (!current.ContainsKey(entry.Key))
                    stale.Add(entry.Key);
            foreach (var r in stale)
                Forget(r);
            stale.Clear();
            foreach (var entry in current)
                Track(entry.Key, entry.Value);
            RefreshHits();
            if (reported != hidden.Count)
            {
                reported = hidden.Count;
                MelonLogger.Msg("[T80BV] ammo visual renderers suppressed=" + reported + " racks=" + racks.Count);
            }
        }
        internal void Step()
        {
            stale.Clear();
            foreach (var entry in hidden)
                if (!Valid(entry.Key, entry.Value.slot))
                    stale.Add(entry.Key);
                else if (!entry.Key.forceRenderingOff)
                    entry.Key.forceRenderingOff = true;
            foreach (var r in stale)
                Forget(r);
            stale.Clear();
            StepHits();
        }
        static void AfterSpawn(GameAmmoRack __instance, Transform __1, GameObject __result)
        {
            if (!__result)
                return;
            try
            {
                foreach (var mask in all)
                    if (!mask.OwnedRack(__instance))
                        mask.HandleSpawn(__instance, __1, __result);
                foreach (var mask in all)
                    if (mask.OwnedRack(__instance))
                        mask.HandleSpawn(__instance, __1, __result);
            }
            catch (Exception e) { MelonLogger.Warning("[T80BV] ammo visual callback: " + e.Message); }
        }
        internal void HandleSpawn(GameAmmoRack rack, Transform slot, GameObject spawned)
        {
            if (!spawned)
                return;
            if (OwnedRack(rack) && slot)
            {
                racks.Add(rack);
                var current = new Dictionary<Renderer, Transform>();
                AddPair(slot, current);
                foreach (var entry in current)
                    Track(entry.Key, entry.Value);
                var hits = new Dictionary<Collider, Transform>();
                AddPairHits(slot, hits);
                foreach (var entry in hits)
                    TrackHit(entry.Key, entry.Value);
            }
            else
            {
                // A recycled object assigned to another vehicle must inherit none
                // of our visibility overrides. Only restore entries we own.
                foreach (var r in spawned.GetComponentsInChildren<Renderer>(true))
                    Forget(r);
                foreach (var c in spawned.GetComponentsInChildren<Collider>(true))
                    ForgetHit(c);
                if (spawned.TryGetComponent<AmmoStoredVisual>(out var visual) && visual.ChargeVisual)
                {
                    foreach (var r in visual.ChargeVisual.GetComponentsInChildren<Renderer>(true))
                        Forget(r);
                    foreach (var c in visual.ChargeVisual.GetComponentsInChildren<Collider>(true))
                        ForgetHit(c);
                }
                Step();
            }
        }
        internal int Count => hidden.Count;
        internal int HitCount => suppressedHits.Count;
        internal bool OwnsHit(Collider c) => suppressedHits.ContainsKey(c);
        internal void Release()
        {
            foreach (var entry in hidden)
                if (entry.Key)
                    entry.Key.forceRenderingOff = entry.Value.off;
            staleHits.Clear();
            staleHits.AddRange(suppressedHits.Keys);
            foreach (var c in staleHits)
                ForgetHit(c);
            staleHits.Clear();
            hidden.Clear();
            racks.Clear();
            stale.Clear();
            all.Remove(this);
        }
    }
}
