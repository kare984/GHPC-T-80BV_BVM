using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using HarmonyLib;
using GHPC.Equipment;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using Slot = GHPC.Equipment.VehicleSmokeManager.SmokeSlot;
using Salvo = GHPC.Equipment.VehicleSmokeManager.SmokePattern;

namespace Kare.BV
{
    // Ports 09..16 on BV and 01..08 on BVM and BVRM use the measured open rings.
    internal sealed class SmokeTubes
    {
        sealed class TubeSlot : Slot { }

        internal static void BindLaunch(HarmonyLib.Harmony harmony)
        {
            try
            {
                var move = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(VehicleSmokeManager), "RunSmokeSequence"));
                if (move == null)
                    throw new MissingMethodException("RunSmokeSequence.MoveNext");
                harmony.Patch(move, transpiler: new HarmonyMethod(typeof(SmokeTubes), nameof(AlignLaunch)));
            }
            catch (Exception e)
            {
                MelonLogger.Warning("[T80BV] Retaining native smoke angles: " + e.Message);
            }
        }

        // GHPC uses the mouth for the origin but computes launch velocity from
        // a common forward reference. Redirect only our own slots, before the
        // game adds chassis velocity. Keep the stock pool, speed and timing.
        static Vector3 AlongTube(Vector3 impulse, Slot slot)
        {
            return slot is TubeSlot && slot.SpawnLocation
                ? slot.SpawnLocation.forward * impulse.magnitude : impulse;
        }

        static IEnumerable<CodeInstruction> AlignLaunch(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var angle = AccessTools.Field(typeof(Slot), nameof(Slot.Angle));
            var launch = AccessTools.Method(typeof(VehicleSmokeManager), "CalculateLaunchImpulse",
                new[] { typeof(float), typeof(float), typeof(float) });
            int read = code.FindIndex(c => c.LoadsField(angle));
            int call = code.FindIndex(c => c.Calls(launch));
            if (read < 1 || !code[read - 1].IsLdloc() || call <= read ||
                code.FindLastIndex(c => c.LoadsField(angle)) != read || code.FindLastIndex(c => c.Calls(launch)) != call)
            {
                MelonLogger.Warning("[T80BV] Unrecognized native smoke sequence, keeping game angles");
                return code;
            }
            // Load the same local whose Angle the coroutine just read.
            code.Insert(call + 1, code[read - 1].Clone());
            code.Insert(call + 2, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SmokeTubes), nameof(AlongTube))));
            return code;
        }

        readonly Dictionary<FieldInfo, object> saved = new Dictionary<FieldInfo, object>();
        void Change(string key, object value)
        {
            var field = typeof(VehicleSmokeManager).GetField(key, flags);
            if (!saved.ContainsKey(field))
                saved.Add(field, field.GetValue(manager));
            field.SetValue(manager, value);
        }
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo Slots = typeof(VehicleSmokeManager).GetField("_smokeSlots", flags),
            Groups = typeof(VehicleSmokeManager).GetField("_smokeGroups", flags);
        readonly Vehicle vehicle;
        readonly ExteriorRig rig;
        readonly Transform[] mounts = new Transform[8];
        VehicleSmokeManager manager;
        Slot[] previous, installed;
        Salvo[] patterns;
        bool failed, crewLinked;
        static readonly FieldInfo Crew = typeof(VehicleSmokeManager).GetField("_smokeGrenadeCrewBrains", flags),
            Positions = typeof(VehicleSmokeManager).GetField("_smokeGrenadeRequiredCrewPositions", flags);
        static readonly MethodInfo ResolveCrew = typeof(VehicleSmokeManager).GetMethod("GetCrewBrainsArrayFromFlag", flags);
        static bool HasCrew(object value)
        {
            return value is Array entries && entries.Cast<object>().Any(item => item != null);
        }

        void LinkCrew()
        {
            // A runtime spawn may initialize smoke before the crew is available.
            // Rebind the very same crew positions and retain native casualty checks.
            if (Crew == null || Positions == null || ResolveCrew == null ||
                HasCrew(Crew.GetValue(manager)))
            {
                crewLinked = true;
                return;
            }
            if (!vehicle.CrewManager) return;
            var crew = ResolveCrew.Invoke(manager, new[] { Positions.GetValue(manager) });
            if (!HasCrew(crew)) return;
            Change("_smokeGrenadeCrewBrains", crew);
            crewLinked = true;
        }
        float next;
        internal SmokeTubes(Vehicle owner, ExteriorRig frame)
        {
            vehicle = owner;
            rig = frame;
        }

        internal void Step(bool hidden)
        {
            if (failed)
                return;
            if (installed == null)
            {
                if (Time.unscaledTime < next)
                    return;
                next = Time.unscaledTime + .4f;
                if (!manager)
                    manager = vehicle.GetComponentsInChildren<VehicleSmokeManager>(true)
                    .FirstOrDefault(s => s.PoolObject);
                if (!manager || !manager.IsInitialized)
                    return;
                try
                {
                    Install();
                }
                catch (Exception ex)
                {
                    failed = true;
                    Release();
                    MelonLogger.Warning("[" + rig.Variant.Key + "] Smoke rack unavailable: " + ex.Message);
                    return;
                }
            }
            if (!crewLinked && manager && Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + .4f;
                LinkCrew();
            }
            for (int i = 0; i < installed.Length; i++)
            {
                var slot = installed[i];
                if (!slot.DisplayBone)
                    continue;
                var scale = !hidden && slot.Rounds > 0 ? Vector3.one : Vector3.zero;
                if (slot.DisplayBone.localScale != scale)
                    slot.DisplayBone.localScale = scale;
            }
        }
        void Install()
        {
            previous = (Slot[])Slots.GetValue(manager);
            patterns = (Salvo[])Groups.GetValue(manager);
            var order = rig.Variant.Modern ? new[] { 7, 5, 4, 6, 3, 1, 0, 2 } : new[] { 0, 1, 4, 5, 2, 3, 6, 7 };
            var groups = new Salvo[2];
            for (int j = 0; j < 2; j++)
                groups[j] = new Salvo
                {
                    SmokePatternData = Enumerable.Range(0, 4)
                .Select(i => new VehicleSmokeManager.SmokePatternData { SmokeSlotIndex = order[4 * j + i], TimeOffset = i > 0 ? .06f : 0 }).ToArray()
                };
            var slots = new Slot[8];
            for (int i = 0; i < 8; i++)
            {
                var node = rig["emtr_mortar_flame_" + (i + (rig.Variant.Modern ? 1 : 9)).ToString("00")];
                var t = mounts[i] = new GameObject(rig.Variant.Key + " smoke mouth " + (i + 1)).transform;
                node.Mount(t, node.pivot + node.axis * .004f);
                t.localRotation *= Quaternion.LookRotation(node.axis, Vector3.up);
                t.gameObject.layer = rig.root.gameObject.layer;
                var display = Visual(manager.PoolObject, t);
                slots[i] = new TubeSlot
                {
                    SpawnLocation = t,
                    DisplayBone = display,
                    ScaleBoneToZero = true,
                    DisableVisualOnUse = false,
                    Angle = Mathf.Atan2(node.axis.x, node.axis.z) * Mathf.Rad2Deg,
                    Rounds = 1
                };
            }
            installed = slots;
            Slots.SetValue(manager, slots);
            Groups.SetValue(manager, groups);
            Change("_currentSmokeGroupIndex", 0);
            Change("_forwardReference", rig["bone_turret"].joint);
            MelonLogger.Msg("[" + rig.Variant.Key + "] smoke " + manager.PoolObject.name + " loaded=" + slots.Sum(p => p.Rounds) + " native salvos=4+4");
        }
        // Copy only the visible mesh. The game's own pool launches real rounds.
        static Transform Visual(GameObject prefab, Transform mouth)
        {
            Transform root = new GameObject("Loaded smoke grenade").transform;
            root.SetParent(mouth, false);
            root.gameObject.layer = mouth.gameObject.layer;
            Bounds box = new Bounds();
            bool found = false;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = f.GetComponent<MeshRenderer>();
                if (!f.sharedMesh || !renderer || !renderer.enabled || renderer.forceRenderingOff)
                    continue;
                var matrix = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var child = new GameObject(f.name).transform;
                child.SetParent(root, false);
                child.gameObject.layer = mouth.gameObject.layer;
                child.localPosition = matrix.GetColumn(3);
                child.localRotation = matrix.rotation;
                child.localScale = matrix.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                var b = f.sharedMesh.bounds;
                for (int j = 0; j < 8; j++)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((j & 1) == 0 ? -1 : 1, (j & 2) == 0 ? -1 : 1, (j & 4) == 0 ? -1 : 1)));
                    if (!found)
                    {
                        box = new Bounds(p, Vector3.zero);
                        found = true;
                    }
                    else
                        box.Encapsulate(p);
                }
            }
            if (!found)
                throw new InvalidOperationException("Smoke prefab has no mesh");
            root.localPosition = new Vector3(-box.center.x, -box.center.y, -box.max.z - .006f);
            return root;
        }
        internal void Release()
        {
            if (manager && installed != null && ReferenceEquals(Slots.GetValue(manager), installed))
            {
                foreach (var item in saved)
                    item.Key.SetValue(manager, item.Value);
                Slots.SetValue(manager, previous);
                Groups.SetValue(manager, patterns);
            }
            installed = null;
            crewLinked = false;
            foreach (var t in mounts)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
        }
    }
}
