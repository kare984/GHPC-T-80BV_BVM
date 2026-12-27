using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Vehicle;
using GHPC.Player;
using GHPC.Weapons;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.Events;
using Rack = GHPC.Weapons.AmmoRack;

namespace Kare.BV
{
    // Instances are installed after SpawnUnit and before Start. Never edit a
    // prefab, a shared ammo list, a neighbouring tank or B3A's preferences.
    internal sealed class MainMagazine : MonoBehaviour
    {
        static readonly Dictionary<LoadoutManager, MainMagazine> managers = new Dictionary<LoadoutManager, MainMagazine>();
        static readonly HashSet<Rack> owned = new HashSet<Rack>();
        static readonly MethodInfo addButton = typeof(PlayerInput).GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(m => m.Name == "AddMenuButton" && !m.IsGenericMethod && m.GetParameters().Length == 2);
        CarouselStop stop;
        internal LoadoutManager Manager;
        internal WeaponSystem Gun;
        internal Rack[] Racks;
        internal MagazinePlan Plan;
        VehicleVariant variant;
        internal event Action<LoadoutSnapshot> Review;
        AmmoClipCodexScriptable[] clips;
        bool[] initialized;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            void Prefix(Type t, string method, string hook) => harmony.Patch(AccessTools.Method(t, method),
                prefix: new HarmonyMethod(typeof(MainMagazine), hook));
            harmony.Patch(AccessTools.Method(typeof(LiveRound), "Start"),
                prefix: new HarmonyMethod(typeof(RoundCatalog), nameof(RoundCatalog.SetFuze)));
            Prefix(typeof(LoadoutManager), "RestoreRackLoadoutsFromSnapshot", nameof(ShowReview));
            Prefix(typeof(LoadoutManager), "SpawnRackLoadout", nameof(Seed));
            Prefix(typeof(LoadoutManager), "RackHasRestockSpace", nameof(OnlyReady));
            Prefix(typeof(Rack), "RetrieveClipWithPattern", nameof(CheckSlot));
            Prefix(typeof(Rack), "HideAmmoVisualInSlot", nameof(Once));
            Prefix(typeof(Rack), "DelayedRemoveRoundByFlammableItem", nameof(BurnPair));
            harmony.Patch(AccessTools.Method(typeof(PlayerInput), "AddRestockButtons"),
                postfix: new HarmonyMethod(typeof(MainMagazine), nameof(Selection)));
        }
        internal static void Attach(Vehicle owner)
        {
            if (!owner || VehicleVariant.Find(owner.UniqueName) == null || owner.GetComponent<MainMagazine>())
                return;
            var item = owner.gameObject.AddComponent<MainMagazine>();
            try
            {
                item.Configure(owner);
            }
            catch (Exception ex)
            {
                MelonLogger.Error("[T80BV] [Loadout] setup failed " + ex);
                Destroy(item);
            }
        }
        void Configure(Vehicle owner)
        {
            variant = VehicleVariant.Find(owner.UniqueName);
            Gun = owner.WeaponsManager.Weapons.Single(w => w.Role == WeaponSystemRole.MainGun).Weapon;
            var feed = Gun.Feed;
            Manager = owner.GetComponentsInChildren<LoadoutManager>(true).Single(m => m.RackLoadouts.Any(r => r.Rack == feed.ReadyRack));
            var rows = MagazinePlan.Racks.Select(name => Manager.RackLoadouts.Single(r => r.Rack && r.Rack.name == name)).ToArray();
            Racks = rows.Select(r => r.Rack).ToArray();
            if (!feed.Carousel || feed.Carousel.Rack != Racks[0] || feed.ReadyRack != Racks[0] ||
                Racks.Any(r => !r.UseVisibleRounds || r.StoredClips.Count != 0) || feed.CurrentClipRemainingCount != 0)
                throw new InvalidOperationException("Unexpected rack initialization order");
            Plan = new MagazinePlan(Settings.Magazine(variant));
            if (Plan.Fallback)
                MelonLogger.Warning("[T80BV] [Loadout] invalid selection, using the validated preset");
            clips = RoundCatalog.Create(Plan.Types, Manager, variant.Key);
            Manager.LoadedAmmoList.AmmoClips = clips;
            Manager.LoadedAmmoTypes = clips;
            Manager.TotalAmmoCounts = (int[])Plan.Counts.Clone();
            Manager.NoAmmoLogiReplacements = true;
            Manager.RackLoadouts = rows;
            initialized = new bool[rows.Length];
            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                Resize(row.Rack, MagazinePlan.Sizes[r]);
                row.AmmoCounts = Enumerable.Range(0, clips.Length).Select(i => Plan.Layout[r].Count(t => t == i)).ToArray();
                row.FixedChoices = Array.Empty<LoadoutManager.RackLoadoutFixedChoice>();
                row.OverrideInitialClips = null;
                row.ForbiddenAmmoIndices = Array.Empty<int>();
                row.Interleave = false;
                row.Rack.ClipTypes = clips.Select(c => c.ClipType).ToArray();
                owned.Add(row.Rack);
            }

            stop = new CarouselStop(feed.Carousel);
            managers.Add(Manager, this);
            MelonLogger.Msg("[" + variant.Key + "] [Loadout] " + string.Join(" ", Plan.Types.Select((id, i) => id + "=" + Plan.Counts[i])) +
                " racks=" + string.Join("/", Plan.Layout.Select(a => a.Length)) + " total=" + Plan.Total + " incl. chamber");
        }
        static void Resize(Rack rack, int capacity)
        {
            var slots = rack.VisualSlots;
            if (slots.Count < 1)
                throw new InvalidOperationException("No slots in " + rack.name);
            while (slots.Count > capacity)
                slots.RemoveAt(slots.Count - 1);
            while (slots.Count < capacity)
            {
                var t = new GameObject("BV reserve " + slots.Count).transform;
                t.SetParent(rack.transform, false);
                var p = t.gameObject.AddComponent<AmmoVisualPlaceholder>();
                p.RackIndex = slots.Count;
                p.PairedChargeSlot = new GameObject("BV paired charge " + slots.Count).transform;
                p.PairedChargeSlot.SetParent(rack.transform, false);
                slots.Add(t);
            }
            rack.ManualSlotSetup = true;
            rack.ClipCapacity = capacity;
        }
        // The original replay replaces each live slot with an inert donor mesh.
        // Our art is already in place. Never return live charges to that pool.
        static bool ShowReview(LoadoutManager __instance, LoadoutSnapshot __0)
        {
            if (!AarController.InAar || !managers.TryGetValue(__instance, out var item))
                return true;
            if (__0.AllVisibleRounds != null)
                item.Review?.Invoke(__0);
            return false;
        }
        static bool Seed(LoadoutManager __instance, int __0, LoadoutManager.RackLoadout __1, bool __2, bool __3)
        {
            if (!__3 || !managers.TryGetValue(__instance, out var item) || item.initialized[__0])
                return true;
            item.initialized[__0] = true;
            var layout = item.Plan.Layout[__0];
            for (int i = 0; i < layout.Length; i++)
                __1.Rack.AddVisibleClip(i, item.clips[layout[i]].ClipType, __2);
            return false;
        }
        static bool OnlyReady(LoadoutManager __instance, LoadoutManager.RackLoadout __0, ref bool __result)
        {
            if (!managers.TryGetValue(__instance, out var item) || __0.Rack == item.Racks[0])
                return true;
            __result = false;
            return false;
        }
        // Don't decrement a different slot if a fire consumed the selected
        // cassette while the loader was travelling. Skip any burnt visual.
        static bool CheckSlot(Rack __instance, AmmoType.AmmoClip __0, ref int __1, ref bool __result)
        {
            if (!owned.Contains(__instance))
                return true;
            __result = false;
            if (__0 == null || !__instance.RackSafeToUse)
                return false;
            var target = __0.MinimalPattern[0].AmmoType;
            if (__1 < 0)
            {
                var indices = __instance.GetSlotIndicesByAmmoType(target);
                if (indices.Count == 0)
                    return false;
                __1 = indices[0];
            }
            return __1 < __instance.VisualSlots.Count && __instance.GetAmmoTypeInSlot(__1) == target;
        }
        static bool Once(Rack __instance, Transform __0)
        {
            if (!owned.Contains(__instance))
                return true;
            var sv = __0 ? __0.GetComponentInChildren<AmmoStoredVisual>() : null;
            return sv && !sv.Hidden;
        }
        static bool BurnPair(Rack __instance, GHPC.Effects.FlammableItem __0, float __1, ref System.Collections.IEnumerator __result)
        {
            if (!owned.Contains(__instance))
                return true;
            __result = AfterBurn(__instance, __0, __1);
            return false;
        }
        static System.Collections.IEnumerator AfterBurn(Rack rack, GHPC.Effects.FlammableItem item, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!rack || !item || !owned.Contains(rack))
                yield break;
            foreach (var slot in rack.VisualSlots)
            {
                var sv = slot ? slot.GetComponentInChildren<AmmoStoredVisual>() : null;
                if (!sv || sv.Hidden)
                    continue;
                if (item.transform.IsChildOf(sv.transform) || (sv.ChargeVisual && item.transform.IsChildOf(sv.ChargeVisual)))
                {
                    AccessTools.Method(typeof(Rack), "HideAmmoVisualInSlot").Invoke(rack, new object[] { slot });
                    yield break;
                }
            }
        }
        static void Selection(PlayerInput __instance, LoadoutManager ____loadoutManager)
        {
            if (!____loadoutManager || !managers.TryGetValue(____loadoutManager, out var item) ||
                __instance.CurrentPlayerWeapon?.Weapon != item.Gun || ____loadoutManager.IsRestocking)
                return;
            var rack = item.Racks[0];
            for (int i = 0; i < item.clips.Length; i++)
            {
                var clip = item.clips[i].ClipType;
                int n = rack.GetCurrentStoredAmmoCount(clip);
                if (n == 0)
                    continue;
                int index = i;
                var id = item.Plan.Types[i];
                int family = Array.FindIndex(item.Plan.Families, f => f.Contains(id));
                var path = item.variant.Display + " · Ammo/" + (item.clips.Length > 5 ? MagazinePlan.Names[family] + "/" : "") + id + " (" + n + ")";
                UnityAction choose = () =>
                {
                    if (item && item.Gun && __instance && __instance.CurrentPlayerWeapon?.Weapon == item.Gun && rack.HasClipWithPattern(clip))
                        __instance.QueueAmmoIndex(index);
                };
                addButton.Invoke(__instance, new object[] { path, choose });
            }
        }
        void OnDestroy()
        {
            stop?.Release();
            if (!ReferenceEquals(Manager, null))
                managers.Remove(Manager);
            if (Racks != null)
                foreach (var rack in Racks)
                    owned.Remove(rack);
            if (clips != null)
                foreach (var c in clips)
                    if (c)
                    {
                        var codex = c.ClipType.MinimalPattern[0];
                        Destroy(codex);
                        Destroy(c);
                    }
        }
    }
}
