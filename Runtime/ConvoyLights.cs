using System;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.BV
{
    // Model-space glass centres. Keep the game's electrical circuits, damage
    // states, vision bands and range clipping. Only the fixtures move.
    internal sealed class ConvoyLights
    {
        static readonly System.Reflection.FieldInfo LightList = AccessTools.Field(typeof(LightBandExclusiveItem), "_lights");
        static readonly System.Reflection.FieldInfo Values = AccessTools.Field(typeof(MergedVehicleNumberControl), "_allValues");
        readonly Vehicle owner;
        readonly Transform[] sockets = new Transform[6];
        readonly Renderer[] lenses;
        readonly Emitter[] emitters = new Emitter[6];
        readonly ConvoyPanel panel;
        readonly Transform plate;
        readonly Renderer numberFace;

        MergedVehicleNumberControl numberSource;
        int lastNumber = -2;
        float nextCheck;
        bool ready;


        sealed class Emitter
        {
            internal readonly Light source;
            readonly Transform socket;
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly LightBandExclusiveItem control;
            internal bool Lit => control && control.isActiveAndEnabled && control.SwitchedOn && source && source.isActiveAndEnabled;
            readonly int mask;
            readonly float distance, intensity;
            public Emitter(LightBandExclusiveItem circuit, Light l, Transform anchor, float offset)
            {
                control = circuit;
                source = l;
                socket = anchor;
                distance = offset;
                position = l.transform.localPosition;
                rotation = l.transform.localRotation;
                mask = l.cullingMask;
                intensity = l.intensity;
            }
            public void Sync(bool inspecting)
            {
                if (!source)
                    return;
                // The donor has a turret marker and a number lamp even on
                // variants without those fittings. Leave the real headlamp alone.
                if (socket)
                    source.transform.SetPositionAndRotation(socket.position + socket.forward * distance, socket.rotation);
                else if (source.intensity != 0)
                    source.intensity = 0;
                int next = inspecting || !socket ? 0 : mask;
                if (source.cullingMask != next)
                    source.cullingMask = next;
            }
            public void Restore()
            {
                if (!source)
                    return;
                source.transform.localPosition = position;
                source.transform.localRotation = rotation;
                source.cullingMask = mask;
                if (!socket)
                    source.intensity = intensity;
            }
        }


        internal ConvoyLights(Vehicle owner, ExteriorRig rig)
        {
            this.owner = owner;
            bool modern = rig.Variant.Modern;
            lenses = new Renderer[rig.Variant.Remote ? 4 : 5];
            // Each glass is relative to its own housing. The BVRM port tail
            // lamp sits farther aft and farther outboard than the starboard one.
            var left = rig[modern ? "ex_lantern_01" : "ex_lantern_03"];
            var right = rig[modern ? "ex_lantern_02" : "ex_lantern_04"];
            var front = modern ? new Vector3(-.00003f, .00545f, .05401f) : new Vector3(-.00006f, .00545f, .05468f);
            Place(0, left, left.pivot + front, Vector3.forward);
            Place(1, right, right.pivot + front, Vector3.forward);
            left = rig["ex_lantern_b_02"];
            right = rig["ex_lantern_b_03"];
            var rear = modern ? new Vector3(.00542f, .00004f, -.05369f) : new Vector3(.00546f, .00001f, -.05465f);
            Place(2, left, left.pivot + new Vector3(-rear.x, rear.y, rear.z), Vector3.back);
            Place(3, right, right.pivot + rear, Vector3.back);
            if (rig.Variant.Remote)
                return;
            panel = new ConvoyPanel();
            var turret = rig["bone_turret"];
            Place(4, turret, new Vector3(-.1834f, 2.3642f, -1.113f), Vector3.back);
            plate = sockets[5] = Mount(7, turret, new Vector3(-.312f, 2.352f, -1.132f), Vector3.back);
            numberFace = Surface(plate, "Convoy stencil", panel.mesh, 1f, 0);
        }
        static Transform Mount(int index, ExteriorRig.Node node, Vector3 center, Vector3 normal)
        {
            var anchor = new GameObject(index == 7 ? "Convoy identification" : "Convoy marker " + index).transform;
            anchor.gameObject.layer = node.joint.gameObject.layer;
            node.Mount(anchor, center);
            anchor.localRotation = Quaternion.Inverse(node.basis) * Quaternion.LookRotation(normal, Vector3.up);
            return anchor;
        }
        void Place(int index, ExteriorRig.Node node, Vector3 center, Vector3 normal)
        {
            var anchor = sockets[index] = Mount(index, node, center, normal);
            lenses[index] = Surface(anchor, "GST glass", ConvoyGlass.Lens(), .0375f, index < 4 ? .00035f : .0009f);
        }
        static Renderer Surface(Transform parent, string name, Mesh mesh, float width, float depth)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = parent.gameObject.layer;
            t.SetParent(parent, false);
            t.localPosition = Vector3.forward * depth;
            t.localScale = Vector3.one * width;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }
        static int Socket(string name)
        {
            switch (name)
            {
                case "front marker lamp L":
                    return 0;
                case "front marker lamp R":
                    return 1;
                case "tail lamp L":
                    return 2;
                case "tail lamp R":
                    return 3;
                case "GST light red":
                    return 4;
                case "numbers glow":
                    return 5;
                default:
                    return -1;
            }
        }

        void Bind()
        {
            foreach (var manager in owner.GetComponentsInChildren<EquipmentManager>(true))
            {
                if (manager.AllLamps == null)
                    continue;
                foreach (var info in manager.AllLamps)
                {
                    if (info == null || info.Lamps == null ||
                       (info.Type != LampType.ConvoyMarker && info.Type != LampType.ConvoyNumber))
                        continue;
                    foreach (var c in info.Lamps)
                    {
                        if (!c)
                            continue;
                        var lights = LightList?.GetValue(c) as Light[];
                        if (lights == null)
                            continue;
                        foreach (var lamp in lights)
                        {
                            if (!lamp || lamp.GetComponentInParent<Vehicle>(true) != owner)
                                continue;
                            int i = Socket(lamp.name);
                            if (i < 0 || emitters[i]?.source)
                                continue;
                            emitters[i] = new Emitter(c, lamp, sockets[i], i == 5 ? .033f : .021f);
                        }
                    }
                }
            }
            if (panel != null)
                BindNumber();
            foreach (var e in emitters)
                if (e == null || !e.source)
                    return;
            ready = true;
            MelonLogger.Msg("[" + owner.UniqueName + "] Convoy lamps linked, hull x4" +
                (panel == null ? "" : ", turret rear marker and ID"));
        }
        void BindNumber()
        {
            foreach (var nc in owner.GetComponentsInChildren<MergedVehicleNumberControl>(true))
            {
                if (!nc || nc.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                if (!numberSource)
                    numberSource = nc;
                if (nc.Meshes == null)
                    continue;
                foreach (var mesh in nc.Meshes)
                    if (mesh && mesh.name.StartsWith("march light", StringComparison.Ordinal))
                    {
                        numberSource = nc;
                        break;
                    }
            }
        }
        void RefreshNumber()
        {
            var values = numberSource ? Values?.GetValue(numberSource) as int[] : null;
            int id = -1;
            if (values != null && (values.Length == 3 || values.Length == 4))
            {
                id = 1;
                foreach (int d in values)
                {
                    if ((uint)d > 9)
                    {
                        id = -1;
                        break;
                    }
                    id = id * 10 + d;
                }
            }
            if (id == lastNumber)
                return;
            // With no valid number the glass lights up without inventing an ID.
            panel.Stamp(id >= 0 ? values : null);
            lastNumber = id;
        }
        internal void Step(bool hide)
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + (ready ? 1f : 2f);
                if (!ready)
                    Bind();
                if (panel != null)
                    RefreshNumber();
            }
            for (int i = 0; i < lenses.Length; i++)
            {
                var e = emitters[i];
                e?.Sync(hide);
                var r = lenses[i];
                if (!r)
                    continue;
                if (!hide)
                {
                    var mat = ConvoyGlass.Surface(i < 2 ? 1 : 0, e != null && e.Lit);
                    if (r.sharedMaterial != mat)
                        r.sharedMaterial = mat;
                }
                if (r.enabled == hide)
                    r.enabled = !hide;
            }
            for (int i = lenses.Length; i < emitters.Length; i++)
                emitters[i]?.Sync(hide);
            if (!numberFace)
                return;
            if (!hide)
            {
                var mat = panel.Surface(emitters[5] != null && emitters[5].Lit);
                if (numberFace.sharedMaterial != mat)
                    numberFace.sharedMaterial = mat;
            }
            if (numberFace.enabled == hide)
                numberFace.enabled = !hide;
        }
        internal void Suspend()
        {
            foreach (var e in emitters)
                e?.Restore();
            foreach (var r in lenses)
                if (r)
                    r.enabled = false;
            if (numberFace)
                numberFace.enabled = false;
        }
        internal void Release()
        {
            Suspend();
            foreach (var t in sockets)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
            panel?.Release();
        }
    }
}
