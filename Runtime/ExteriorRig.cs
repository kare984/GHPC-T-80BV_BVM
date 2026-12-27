using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kare.BV
{
    // Blender rigid bone parenting. Mesh vertices are already in model-aligned axes.
    // The inverse rest frame below prevents a second rotation on import.
    internal sealed class ExteriorRig
    {
        [Serializable]
        internal class Entry
        {
            public string parent;
            public float[] pivot, tail;
        }
        internal sealed class Node
        {
            public readonly Transform joint;
            public readonly Vector3 pivot;
            public readonly Quaternion basis, rest;
            public readonly Vector3 axis;
            public Node(Transform root, string name, Entry entry, Node parent)
            {
                joint = new GameObject(name).transform;
                joint.gameObject.layer = root.gameObject.layer;
                pivot = Vector(entry.pivot);
                axis = (Vector(entry.tail) - pivot).normalized;
                basis = name.StartsWith("emtr_", StringComparison.Ordinal) && axis.sqrMagnitude > .99f ? Quaternion.LookRotation(axis) : Quaternion.identity;
                joint.SetParent(parent == null ? root : parent.joint, false);
                Quaternion inv = parent == null ? Quaternion.identity : Quaternion.Inverse(parent.basis);
                joint.localPosition = inv * (pivot - (parent == null ? Vector3.zero : parent.pivot));
                joint.localRotation = rest = inv * basis;
            }
            public void Pose(Quaternion rotation)
            {
                joint.localRotation = rest * rotation;
            }
            public void Pitch(float angle)
            {
                Pose(Quaternion.AngleAxis(angle, Vector3.right));
            }
            public void Mount(Transform mesh, Vector3 p)
            {
                mesh.SetParent(joint, false);
                mesh.localPosition = Quaternion.Inverse(basis) * (p - pivot);
                mesh.localRotation = Quaternion.Inverse(basis);
            }
        }

        readonly Dictionary<string, Node> nodes = new Dictionary<string, Node>();
        readonly Dictionary<string, Transform> meshes = new Dictionary<string, Transform>();
        public Node this[string key] => nodes[key];
        internal readonly Dictionary<string, Mesh> surface = new Dictionary<string, Mesh>();
        internal Mesh Query(string key) => surface.TryGetValue(key, out var mesh) ? mesh : Mesh(key).GetComponent<MeshFilter>().sharedMesh;
        public Transform Mesh(string key) => meshes[key];
        public readonly Transform root;
        public int Count => nodes.Count;
        static Vector3 Vector(float[] a) => new Vector3(a[0], a[1], a[2]);
        internal readonly VehicleVariant Variant;
        internal readonly int Kit;
        internal bool Includes(int kit) => kit == 0 || kit == Kit;
        public bool Has(string key) => nodes.ContainsKey(key);
        public Transform FindMesh(string key) => meshes.TryGetValue(key, out var t) ? t : null;
        public ExteriorRig(Transform top, VehicleVariant variant, Dictionary<string, Entry> entries)
        {
            root = top;
            Variant = variant;
            Kit = variant == VehicleVariant.BVM ? (Settings.Reinforced ? 2 : 1) : 0;
            while (nodes.Count < entries.Count)
            {
                int start = nodes.Count;
                foreach (var pair in entries)
                {
                    if (nodes.ContainsKey(pair.Key))
                        continue;
                    var e = pair.Value;
                    Node p = null;
                    if (!string.IsNullOrEmpty(e.parent) && !nodes.TryGetValue(e.parent, out p))
                        continue;
                    nodes.Add(pair.Key, new Node(top, pair.Key, e, p));
                }
                if (start == nodes.Count)
                    throw new InvalidDataException("Cyclic or missing joint in " + variant.Key);
            }
        }
        public void Attach(Transform mesh, string bone, Vector3 pivot)
        {
            if (string.IsNullOrEmpty(bone) && mesh.name == "@root")
                bone = "骨骼";
            nodes[bone].Mount(mesh, pivot);
            meshes.Add(mesh.name, mesh);
        }
    }

}
