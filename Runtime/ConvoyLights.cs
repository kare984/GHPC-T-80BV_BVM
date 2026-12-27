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
        readonly Renderer[] lenses = new Renderer[5];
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
            readonly float distance;
            public Emitter(LightBandExclusiveItem circuit, Light l, Transform anchor, float offset)
            {
                control = circuit;
                source = l;
                socket = anchor;
                distance = offset;
                position = l.transform.localPosition;
                rotation = l.transform.localRotation;
                mask = l.cullingMask;
            }
            public void Sync(bool inspecting)
            {
                if (!source || !socket)
                    return;
                source.transform.SetPositionAndRotation(socket.position + socket.forward * distance, socket.rotation);
                int next = inspecting ? 0 : mask;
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
            }
        }


        internal ConvoyLights(Vehicle owner, ExteriorRig rig)
        {
            this.owner = owner;
            panel = new ConvoyPanel();
            var hull = rig["骨骼"];
            var turret = rig["bone_turret"];
            // Lens centres in the BV rest frame, expressed in metres.
            var front = rig.Variant.Modern ? new Vector3(.973f, 1.360f, 2.235f) : new Vector3(.952f, 1.3498f, 2.2771f);
            Place(0, hull, new Vector3(-front.x, front.y, front.z), Vector3.forward);
            Place(1, hull, front, Vector3.forward);
            Place(2, hull, new Vector3(-1.1524f, 1.288f, -3.2552f), Vector3.back);
            Place(3, hull, new Vector3(1.1524f, 1.288f, -3.2552f), Vector3.back);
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
            lenses[index] = Surface(anchor, "GST glass", ConvoyGlass.Lens(), .0375f, .0009f);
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
            foreach (var e in emitters)
                if (e == null || !e.source)
                    return;
            ready = true;
            MelonLogger.Msg("[" + owner.UniqueName + "] Convoy lamps linked, hull x4, turret rear marker and ID");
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
            emitters[5]?.Sync(hide);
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
            panel.Release();
        }
    }
}
