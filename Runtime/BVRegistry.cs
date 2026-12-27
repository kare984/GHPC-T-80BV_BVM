using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GHPC;
using GHPC.AI;
using GHPC.AI.Platoons;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.UI.Menu;
using GHPC.Vehicle;
using GHPC.Weapons;
using GHPC.Weaponry;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.SceneManagement;
using Metadata = GHPC.Mission.UnitPrefabLookupScriptable.UnitPrefabMetadata;
using Random = System.Random;
using NWH.WheelController3D;

namespace Kare.BV
{
    internal static class BVRegistry
    {
        static readonly FieldInfo Unique = AccessTools.Field(typeof(Unit), "_uniqueName");
        static readonly FieldInfo Friendly = AccessTools.Field(typeof(Unit), "_friendlyName");
        static readonly FieldInfo SpawnerCache = AccessTools.Field(typeof(UnitSpawner), "_prefabLookupCached");
        static readonly FieldInfo MenuCache = AccessTools.Field(typeof(MissionConfigMenuPanel), "_unitKeysByClassCached");
        static readonly FieldInfo MenuUnits = AccessTools.Field(typeof(MissionConfigMenuPanel), "_allUnitsScriptable");
        static readonly Random rng = new Random();
        static readonly HashSet<Vehicle> considered = new HashSet<Vehicle>();
        static readonly ConditionalWeakTable<Metadata, VehicleVariant> registered = new ConditionalWeakTable<Metadata, VehicleVariant>();
        [ThreadStatic] static Request request;
        [ThreadStatic] static int groupDepth;
        sealed class Request
        {
            internal Request previous;
            internal VehicleVariant model;
            internal Vehicle claimed;
            internal string key;
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (Unique == null || Friendly == null || SpawnerCache == null || MenuCache == null || MenuUnits == null)
                throw new MissingFieldException("GHPC registration fields");
            HarmonyMethod First(string name) => new HarmonyMethod(typeof(BVRegistry), name) { priority = Priority.First };
            HarmonyMethod Last(string name) => new HarmonyMethod(typeof(BVRegistry), name) { priority = Priority.Last };
            void Before(Type type, string method, string hook) => harmony.Patch(AccessTools.Method(type, method), prefix: First(hook));
            Before(typeof(GHPC.Audio.VehicleAudioController), "FindFrontBackWheels", nameof(PrepareWheelReferences));
            Before(typeof(UnitSpawner), "Awake", nameof(SpawnerReady));
            Before(typeof(UnitSpawner), "GetMetadataByUniqueName", nameof(Lookup));
            Before(typeof(UnitPrefabLookupScriptable), "GetUnitDataByKey", nameof(LookupData));
            Before(typeof(MissionConfigMenuPanel), "OnEnable", nameof(MenuReady));
            Before(typeof(MissionConfigMenuPanel), "GetUnitKeysByClass", nameof(MenuReady));
            Before(typeof(MissionConfigMenuPanel), "GetAmmoSetsByUnit", nameof(OwnAmmo));
            harmony.Patch(AccessTools.Method(typeof(DynamicMissionComposer), "SpawnPlatoon"),
                prefix: First(nameof(BeginGroup)), finalizer: Last(nameof(EndGroup)));
            harmony.Patch(AccessTools.Method(typeof(UnitSpawner), "SpawnUnit",
                new[] { typeof(string), typeof(UnitMetaData), typeof(WaypointHolder), typeof(Transform) }),
                prefix: First(nameof(BeginSpawn)), postfix: Last(nameof(EndSpawn)), finalizer: Last(nameof(Pop)));
            Before(typeof(UnitSpawner), "DoSpawnSetup", nameof(Stamp));
            Before(typeof(LoadoutManager), "Start", nameof(Starting));
        }

        static readonly MethodInfo SetWheelTransform = AccessTools.PropertySetter(typeof(WheelController), "transform");
        // During a late spawn GameReady has already fired. The template asks
        // for wheel positions before NWH.Awake caches Component.transform.
        // Populate only the missing references on this new vehicle.
        static void PrepareWheelReferences(GHPC.Audio.VehicleAudioController __instance, WheelController[] __0)
        {
            if (request?.model == null || SetWheelTransform == null || __0 == null)
                return;
            var unit = __instance.GetComponent<Vehicle>();
            if (!unit || unit.UniqueName != request.model.Template && unit.UniqueName != request.model.Key)
                return;
            foreach (var wheel in __0)
            {
                if (!wheel || wheel.transform)
                    continue;
                Transform tr = ((Component)wheel).transform;
                if (tr && tr.IsChildOf(__instance.transform))
                    SetWheelTransform.Invoke(wheel, new object[] { tr });
            }
        }
        internal static void Discover()
        {
            foreach (var table in Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>())
                Register(table);
            considered.RemoveWhere(v => !v);
        }
        internal static void Register(UnitPrefabLookupScriptable table)
        {
            if (!table || table.AllUnits == null)
                return;
            var list = table.AllUnits;
            foreach (var model in VehicleVariant.All)
            {
                var basis = list.FirstOrDefault(m => m?.Name == model.Template);
                if (basis?.PrefabReference == null || basis.BaseAmmoClipsReference == null)
                    continue;
                var other = Array.Find(list, m => m?.Name == model.Key);
                if (other != null)
                    continue;
                var entry = new Metadata
                {
                    Name = model.Key,
                    FriendlyName = model.Display,
                    PrefabReference = basis.PrefabReference,
                    // Addressables keeps state on AssetReference. The menu loads
                    // and releases each row, so those handles must be distinct.
                    BaseAmmoClipsReference = new AssetReference(basis.BaseAmmoClipsReference.AssetGUID)
                    {
                        SubObjectName = basis.BaseAmmoClipsReference.SubObjectName
                    },
                    UseDecalLayout = basis.UseDecalLayout,
                    DecalLayout = basis.DecalLayout,
                    Army = basis.Army,
                    Class = basis.Class,
                    AlternativeClasses = basis.AlternativeClasses,
                    AllowInCustomizer = true
                };
                registered.Add(entry, model);
                Array.Resize(ref list, list.Length + 1);
                list[list.Length - 1] = entry;
                MelonLogger.Msg("[T80BV] registered " + entry.Name + " = " + entry.FriendlyName);
            }
            if (ReferenceEquals(table.AllUnits, list))
                return;
            table.AllUnits = list;
            (MenuCache.GetValue(null) as System.Collections.IDictionary)?.Clear();
            foreach (var s in Resources.FindObjectsOfTypeAll<UnitSpawner>())
                if (s && s.PrefabLookup == table)
                    SpawnerCache.SetValue(s, null);
        }
        static void MenuReady(MissionConfigMenuPanel __instance) => Register(MenuUnits.GetValue(__instance) as UnitPrefabLookupScriptable);
        static void SpawnerReady(UnitSpawner __instance) => Register(__instance.PrefabLookup);
        static void Lookup(UnitSpawner __instance, string __0)
        {
            if (VehicleVariant.Find(__0) != null)
                Register(__instance.PrefabLookup);
        }
        static void LookupData(UnitPrefabLookupScriptable __instance, string __0)
        {
            if (VehicleVariant.Find(__0) != null)
                Register(__instance);
        }
        static bool OwnAmmo(string __0, ref List<int> __1, ref List<AmmoLogisticsScriptable> __result)
        {
            if (VehicleVariant.Find(__0) == null)
                return true;
            __1 = new List<int>();
            __result = null;
            return false;
        }
        internal static bool Ours(UnitPrefabLookupScriptable table, VehicleVariant model)
        {
            if (!table || table.AllUnits == null)
                return false;
            var entry = Array.Find(table.AllUnits, m => m?.Name == model.Key);
            return entry != null && registered.TryGetValue(entry, out var owner) && owner == model;
        }
        static bool Showcase => SceneManager.GetSceneByName(ShowcasePolicy.Scene).isLoaded;
        static bool Eligible(string key) => key == VehicleVariant.BV.Template && Settings.Chance + Settings.BvmChance + Settings.BvrmChance > 0;
        // Roll once for a platoon. Only replace the original T-80B entries.
        // Explicitly selected units stay intact even when all weights are 100.
        internal static string[] Draw(string[] keys, int bv, int bvm, int bvrm, Random random)
        {
            int total = bv + bvm + bvrm;
            if (total == 0 || keys == null || Array.IndexOf(keys, VehicleVariant.BV.Template) < 0)
                return keys;
            int roll = random.Next(Math.Max(total, 100));
            if (roll >= total)
                return keys;
            string id = roll < bv ? VehicleVariant.BV.Key :
                roll < bv + bvm ? VehicleVariant.BVM.Key : VehicleVariant.BVRM.Key;
            var result = (string[])keys.Clone();
            for (int i = 0; i < keys.Length; i++)
                if (keys[i] == VehicleVariant.BV.Template)
                    result[i] = id;
            return result;
        }
        static string[] Plan(string[] keys)
        {
            if (Showcase)
                return keys;
            var result = Draw(keys, Settings.Chance, Settings.BvmChance, Settings.BvrmChance, rng);
            if (!ReferenceEquals(result, keys))
                MelonLogger.Msg("[T80BV] platoon " + string.Join(",", keys) + " -> " + string.Join(",", result));
            return result;
        }
        static void BeginGroup(ref string[] __1, out bool __state)
        {
            __state = true;
            groupDepth++;
            __1 = Plan(__1);
        }
        static void EndGroup(bool __state)
        {
            if (__state)
                groupDepth--;
        }
        static void BeginSpawn(UnitSpawner __instance, ref string __0, out Request __state)
        {
            if (groupDepth == 0 && Eligible(__0))
                __0 = Plan(new[] { __0 })[0];
            var model = VehicleVariant.Find(__0);
            if (model != null)
            {
                Register(__instance.PrefabLookup);
                if (!Ours(__instance.PrefabLookup, model))
                    model = null;
            }
            __state = request = new Request { previous = request, model = model, key = __0 };
        }
        static void Pop(Request __state)
        {
            if (__state != null && request == __state)
                request = __state.previous;
        }
        static void Identity(Vehicle v, VehicleVariant model)
        {
            Unique.SetValue(v, model.Key);
            Friendly.SetValue(v, model.Display);
            // Scripted scenario names may be referenced by mission logic.
            if (v.name == model.Key || v.name.StartsWith(model.Key + " ", StringComparison.Ordinal))
                v.gameObject.name = model.Display + v.name.Substring(model.Key.Length);
        }
        static void Stamp(GameObject __0)
        {
            var r = request;
            if (r == null || r.claimed || !__0)
                return;
            var v = __0.GetComponent<Vehicle>();
            if (!v)
                return;
            if (r.key == VehicleVariant.BV.Template)
                considered.Add(v);
            if (r.model == null || v.UniqueName != r.model.Template && v.UniqueName != r.model.Key)
                return;
            r.claimed = v;
            Identity(v, r.model);
        }
        static void EndSpawn(Request __state, IUnit __result)
        {
            if (__state?.model == null || !(__result is Vehicle v) || !v)
                return;
            if (v != __state.claimed || v.UniqueName != __state.model.Key)
            {
                MelonLogger.Warning("[T80BV] another provider claimed " + __state.key + " as " + v.UniqueName);
                return;
            }
            considered.Add(v);
            VehicleMod.Track(v, __state.model);
        }

        // Older authored missions can contain already placed GameObjects.
        // Make a single choice for the whole group before the first magazine
        // loads. Members spawned through SpawnUnit already have a decision.
        static void StaticGroup(Vehicle first)
        {
            var group = first.Platoon;
            if (!group || group.Units == null || !group.Units.Contains(first))
            {
                group = Resources.FindObjectsOfTypeAll<PlatoonData>().FirstOrDefault(p => p &&
                    p.gameObject.scene == first.gameObject.scene && p.Units != null && p.Units.Contains(first));
            }
            var members = group ? group.Units.OfType<Vehicle>().Where(v => v && v.gameObject.scene.IsValid() &&
                (!considered.Contains(v) && Eligible(v.UniqueName) || VehicleVariant.Find(v.UniqueName) != null)).Distinct().ToArray() : new[] { first };
            var result = Plan(members.Select(v => v.UniqueName).ToArray());
            for (int i = 0; i < members.Length; i++)
            {
                var v = members[i];
                if (VehicleVariant.Find(v.UniqueName) != null)
                    continue;
                considered.Add(v);
                var model = VehicleVariant.Find(result[i]);
                if (model != null)
                    Identity(v, model);
            }
        }
        static void Starting(LoadoutManager __instance)
        {
            var v = __instance.GetComponent<Vehicle>();
            if (!v)
                return;
            if (!considered.Contains(v) && Eligible(v.UniqueName) && !Showcase)
                StaticGroup(v);
            var model = VehicleVariant.Find(v.UniqueName);
            if (model == null || !considered.Contains(v))
                return;
            VehicleMod.Track(v, model);
            MainMagazine.Attach(v);
        }
    }
}
