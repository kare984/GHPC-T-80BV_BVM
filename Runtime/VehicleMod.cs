using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.State;
using UnityEngine.SceneManagement;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: MelonInfo(typeof(Kare.BV.VehicleMod), "T-80BV / T-80BVM / T-80BVRM", "0.3.3", "kare984")]
[assembly: MelonGame("Radian Simulations LLC", "GHPC")]

namespace Kare.BV
{
    public sealed class VehicleMod : MelonMod
    {
        sealed class Pending
        {
            internal Vehicle unit;
            internal VehicleVariant model;
            internal bool mounted;
            internal VisualBinding visual;
            internal float timeout;
        }
        static readonly List<Pending> units = new List<Pending>();
        static readonly Dictionary<string, AssetSet> sets = new Dictionary<string, AssetSet>();
        readonly ShowcasePolicy[] bays = VehicleVariant.All.Select(m => new ShowcasePolicy()).ToArray();
        bool initialized, waiting;
        float nextCheck, nextLookup;
        int triesRemaining;

        public override void OnInitializeMelon()
        {
            try
            {
                Settings.Register();
                NativeInspection.Install(HarmonyInstance);
                AmmoInspectionMask.Install(HarmonyInstance);
                NativeHitMask.Install(HarmonyInstance);
                BindMovingHits(HarmonyInstance);
                GameHitBinding.Install(HarmonyInstance);
                ScopeRendering.Install(HarmonyInstance);
                StationBinding.Install(HarmonyInstance);
                RoofStation.Install(HarmonyInstance);
                MainMagazine.Install(HarmonyInstance);
                SmokeTubes.BindLaunch(HarmonyInstance);
                HarmonyInstance.Patch(AccessTools.Method(typeof(GHPC.Weapons.LiveRound), "DoUpdate"),
                    prefix: new HarmonyMethod(typeof(RemoteArena).GetMethod("BeforeRound")));
                BVRegistry.Install(HarmonyInstance);
                initialized = true;
                MelonLogger.Msg("[T80BV] T-80BV, T-80BVM and T-80BVRM ready.");
            }
            catch (Exception ex) { MelonLogger.Error("[T80BV] initialization failed " + ex); }
        }
        // The chassis has already moved when GHPC runs its round batch in
        // Update. LateUpdate alone would leave the separate query bodies one
        // frame behind. Update only this pack's vehicles, once per active batch.
        static void BindMovingHits(HarmonyLib.Harmony harmony)
        {
            try
            {
                var batch = typeof(GHPC.Weapons.LiveRoundBatchHandler);
                harmony.Patch(AccessTools.Method(batch, "Update"),
                    prefix: new HarmonyMethod(typeof(VehicleMod), nameof(BeforeRoundBatch)));
            }
            catch (Exception e) { MelonLogger.Warning("Moving hit sync unavailable: " + e.Message); }
        }

        static void BeforeRoundBatch(List<GHPC.Weapons.LiveRound> ____liveRounds,
            List<GHPC.Weapons.LiveRound> ____unbornRounds)
        {
            if (units.Count == 0 || Time.timeScale == 0 ||
                (____liveRounds == null || ____liveRounds.Count == 0) &&
                (____unbornRounds == null || ____unbornRounds.Count == 0)) return;

            foreach (var task in units)
            {
                var visual = task.visual;
                if (!visual || !visual.isActiveAndEnabled) continue;
                try { visual.BeforeRoundBatch(); }
                catch (Exception e)
                {
                    task.visual = null;
                    MelonLogger.Warning("Moving hit sync suspended for " + task.model.Key + ": " + e.Message);
                }
            }
        }

        internal static void Track(Vehicle v, VehicleVariant model)
        {
            if (!v || units.Any(t => t.unit == v))
                return;
            units.Add(new Pending { unit = v, model = model });
            if (v.isActiveAndEnabled)
                MainMagazine.Attach(v);
        }
        static AssetSet Models(VehicleVariant model)
        {
            if (!sets.TryGetValue(model.Key, out var data))
            {
                var root = Path.Combine(MelonEnvironment.ModsDirectory, model.Key);
                sets[model.Key] = data = new AssetSet(root, model);
            }
            return data;
        }
        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!initialized)
                return;
            nextLookup = 0;
            NativeInspection.Install(HarmonyInstance);
            BVRegistry.Discover();
            if (!bays[0].Enter(sceneName))
                return;

            for (int i = 1; i < bays.Length; i++)
                bays[i].Enter(sceneName);
            int ticket = bays[0].Generation;
            try
            {
                var status = StateController.RunOrDefer(GameState.PlayerReady, state => PlayerReady(ticket), GameStatePriority.Lowest);
                if (status == GameStateInvocationStatus.Fail)
                    BeginWait(ticket, 2f);
            }
            catch (Exception e) { MelonLogger.Error("[T80BV] showcase scene init " + e); }
        }
        System.Collections.IEnumerator PlayerReady(int generation)
        {
            BeginWait(generation, 0f);
            Tick();
            yield break;
        }
        void BeginWait(int generation, float delay)
        {
            if (!bays[0].Current(generation, ShowcasePolicy.Scene) || waiting)
                return;
            nextCheck = Time.realtimeSinceStartup + delay;
            triesRemaining = 180;
            waiting = true;
        }
        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            foreach (var policy in bays)
                if (policy.Leave(sceneName))
                    waiting = false;
            Prune();
        }
        static void Prune()
        {
            units.RemoveAll(t => !t.unit);
            if (units.Count != 0)
                return;
            foreach (var item in sets.Values)
                item.Release();
            sets.Clear();
            RoundCatalog.Release();
            Loom.Clear();

            ConvoyGlass.Release();
        }

        public override void OnUpdate()
        {
            if (!initialized)
                return;
            float now = Time.realtimeSinceStartup;
            if(sets.Count>0 && Wardrobe.Check(now))
                foreach(var data in sets.Values)data.CheckCoat();
            if (now >= nextLookup)
            {
                nextLookup = now + (Time.timeSinceLevelLoad < 5f ? .7f : 6f);
                BVRegistry.Discover();
                Prune();
            }
            Tick();
        }
        void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (waiting && now >= nextCheck)
            {
                nextCheck = now + .25f;
                if (--triesRemaining <= 0)
                {
                    waiting = false;
                    MelonLogger.Warning("[T80BV] showcase timed out");
                }
                else if (SceneManager.GetSceneByName(ShowcasePolicy.Scene).isLoaded)
                {
                    var spawner = UnityEngine.Object.FindObjectOfType<UnitSpawner>();
                    if (spawner && spawner.PrefabLookup && spawner.PrefabLookup.AllUnits != null)
                    {
                        BVRegistry.Register(spawner.PrefabLookup);
                        if (VehicleVariant.All.All(m => BVRegistry.Ours(spawner.PrefabLookup, m)))
                        {
                            waiting = false;
                            for (int i = 0; i < bays.Length; i++)
                            {
                                try
                                {
                                    Showcase(spawner, VehicleVariant.All[i], bays[i]);
                                }
                                catch (Exception e) { MelonLogger.Error("[T80BV] showcase " + i + " " + e); }
                            }
                        }
                    }
                }
            }
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var task = units[i];
                var v = task.unit;
                if (!v || task.mounted || !v.isActiveAndEnabled)
                    continue;
                if (task.timeout <= 0)
                    task.timeout = now + 45f;
                try
                {
                    if (v.UniqueName != task.model.Key)
                        throw new InvalidOperationException("Vehicle key changed " + v.UniqueName);
                    if (v.GetComponent<VisualBinding>() || Mount(v, task.model))
                    {
                        task.visual = v.GetComponent<VisualBinding>();
                        task.mounted = true;
                        continue;
                    }
                    if (now > task.timeout)
                        throw new TimeoutException("Waiting for native pivots");
                }
                catch (Exception ex)
                {
                    task.mounted = true;
                    MelonLogger.Error("[" + task.model.Key + "] mount failed " + ex);
                }
            }
        }

        static Vector3 FixedPosition(VehicleVariant model)
        {
            Vector3 spot = new Vector3(model.BayX, 23f, model.BayZ);
            int mask = 1 << GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN;
            if (Physics.Raycast(spot + Vector3.up * 30f, Vector3.down, out var hit, 65f, mask, QueryTriggerInteraction.Ignore))
                spot.y = hit.point.y + .12f;
            return spot;
        }
        static void Showcase(UnitSpawner spawner, VehicleVariant model, ShowcasePolicy policy)
        {
            var vehicles = UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
            bool present = vehicles.Any(v => v && (v.UniqueName == model.Key || v.name == model.Key || v.name == model.Display));
            if (!policy.Claim(policy.Generation, SceneManager.GetSceneByName(ShowcasePolicy.Scene).name, present))
                return;
            Vector3 point = FixedPosition(model);
            Models(model);
            var data = new UnitMetaData
            {
                Name = model.Display,
                Allegiance = (Faction)0,
                Position = point,
                Rotation = Quaternion.Euler(0, ShowcasePolicy.Heading, 0),
                UnitType = (UnitType)0
            };
            var v = spawner.SpawnUnit(model.Key, data, (GHPC.AI.WaypointHolder)null, (Transform)null) as Vehicle;
            if (!v || vehicles.Contains(v) || v.UniqueName != model.Key)
                throw new InvalidOperationException("Spawn failed " + model.Key);
            MelonLogger.Msg("[" + model.Key + "] showcase nativeSpawn=True key=" + v.UniqueName +
                " instance=" + v.GetInstanceID() + " fixedPosition=" + point + " heading=" + ShowcasePolicy.Heading);
        }

        static bool Mount(Vehicle vehicle, VehicleVariant variant)
        {
            // Shared native game armor initializes using the scene's own constants.
            // Wait for the actual scene service instead of supplying fallback values.
            if (!ConstantsAndInfoManager.Instance)
                return false;
            var v = vehicle.transform;
            var nativeTurret = v.Find(variant.TurretPath);
            var nativeGun = nativeTurret ? nativeTurret.Find("gun") : null;
            if (!nativeGun)
                return false;
            var renderers = vehicle.GetComponentsInChildren<Renderer>(true)
                .Where(x => x && (x is MeshRenderer || x is SkinnedMeshRenderer) && x.GetComponentInParent<Vehicle>(true) == vehicle).ToArray();
            var original = renderers.FirstOrDefault(r => r.enabled && r.sharedMaterial != null);
            if (original == null)
                return false;
            GameObject model = null;
            try
            {
                var template = VehicleFinish.Find(renderers);
                if (!template)
                    MelonLogger.Warning("[T80BV] No compatible vehicle paint found, using Standard.");
                model = Models(variant).CreateExterior(template, nativeTurret.gameObject.layer, out var art);
                model.name = variant.Key + "_Exterior";
                model.transform.SetParent(v, false);
                model.transform.localPosition = new Vector3(0, -.022f, -1.17f); // Measured against the track soles in LateUpdate.
                var follower = vehicle.gameObject.AddComponent<VisualBinding>();
                try
                {
                    follower.Initialize(vehicle, model, nativeTurret, nativeGun, art);
                }
                catch { UnityEngine.Object.Destroy(follower); throw; }
                MelonLogger.Msg("[" + variant.Key + "] attached exterior to unit " + vehicle.GetInstanceID() + "; display=[" + vehicle.FriendlyName + "] object=[" + vehicle.name + "] native visual renderers=" + follower.NativeCount + " meshes=" + model.GetComponentsInChildren<Renderer>(false).Length);
                return true;
            }
            catch { if (model != null) UnityEngine.Object.Destroy(model); throw; }
        }
    }

}
