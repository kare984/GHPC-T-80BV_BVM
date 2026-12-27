using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Equipment;
using HarmonyLib;
using GHPC.Utility;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using U = UnityEngine.Object;

namespace Kare.BV
{
    // Runtime adapter to native GHPC game components, not a custom penetration model.
    // Detached kinematic holders avoid modifying the vehicle's driving rigidbody.
    internal sealed partial class GameHitBinding
    {
        sealed class Holder
        {
            internal Rigidbody body;
            internal GameObject root; internal Transform follow;
        }
        static readonly HashSet<Collider> custom = new HashSet<Collider>();
        readonly Vehicle owner;
        readonly CompositeView view;
        readonly Dictionary<Transform, Holder> holders = new Dictionary<Transform, Holder>();
        readonly List<MeshCollider> proxies = new List<MeshCollider>();
        readonly List<Mesh> generated = new List<Mesh>();
        static readonly FieldInfo DamageParent = AccessTools.Field(typeof(GHPC.Equipment.DestructibleComponent), "_parent");
        static readonly FieldInfo DamageChildren = AccessTools.Field(typeof(GHPC.Equipment.DestructibleComponent), "_children");
        readonly Dictionary<string, MeshCollider> shells = new Dictionary<string, MeshCollider>();
        internal static bool Owns(Collider c) => c && custom.Contains(c);
        internal MeshCollider[] Proxies => proxies.ToArray();

        internal GameHitBinding(Vehicle vehicle, CompositeView inspection)
        {
            owner = vehicle;
            view = inspection;
            if (!owner || !view || view.HitArt.Count != view.Rig.Variant.CompositeCount || !ConstantsAndInfoManager.Instance)
                throw new InvalidDataException("Missing own composite art or scene services");
            try
            {
                BuildLayers();
                BuildShells();
                if (view.Rig.Variant.Modern)
                    BuildRelikt();
                else
                    BuildKontakt();
                Step();
                foreach (var h in holders.Values)
                    if (h.root && h.follow)
                        h.root.SetActive(true);
                foreach (var c in proxies)
                    c.GetComponent<UniformArmor>().Unit = owner;
                view.CompositeBound = true;
                MelonLogger.Msg("[" + view.Rig.Variant.Key + "] hit geometry layers=" + view.HitArt.Count + " shell=" + shells.Count + " holders=" + holders.Count);
            }
            catch { Release(); throw; }
        }
        MeshCollider Plate(string name, Transform frame, Vector3 position, Quaternion rotation, Mesh mesh, float ke, float ce, bool angled)
        {
            var holder = GetHolder(frame);
            var go = new GameObject(view.Rig.Variant.Key + "_" + name) { layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY, tag = "Penetrable" };
            go.transform.SetParent(holder.root.transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var hit = go.AddComponent<MeshCollider>();
            hit.sharedMesh = mesh;
            proxies.Add(hit);
            custom.Add(hit);
            var a = go.AddComponent<UniformArmor>();
            a.Unit = owner;
            a.PrimarySabotRha = ke;
            a.PrimaryHeatRha = ce;
            a.AngleMatters = angled;
            a.SetName(view.Rig.Variant.Display + " " + name);
            return hit;
        }
        Holder GetHolder(Transform target)
        {
            if (!target)
                throw new InvalidDataException("Missing game proxy animation target");
            if (holders.TryGetValue(target, out var h))
                return h;
            var root = new GameObject(view.Rig.Variant.Key + "_GameHitHolder") { layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY };
            root.SetActive(false);
            root.transform.SetPositionAndRotation(target.position, target.rotation);
            root.transform.localScale = target.lossyScale;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            h = new Holder { root = root, follow = target };
            h.body = rb;
            holders.Add(target, h);
            return h;
        }
        internal void SyncBodies()
        {
            // Updating the independent kinematic bodies directly makes their
            // shapes queryable immediately, without a global SyncTransforms.
            foreach (var h in holders.Values)
                if (h.body && h.follow)
                {
                    var p = h.follow.position;
                    var q = h.follow.rotation;
                    // Rigidbody setters update the physics scene, while GHPC
                    // also reads the Transform directly during a hit.
                    h.root.transform.SetPositionAndRotation(p, q);
                    h.body.position = p;
                    h.body.rotation = q;
                }
        }

        internal void Step()
        {
            foreach (var h in holders.Values)
                if (h.root && h.follow)
                    h.root.transform.SetPositionAndRotation(h.follow.position, h.follow.rotation);
        }
        internal void Release()
        {
            if (view)
                view.CompositeBound = false;
            ReleaseInterior();
            ReleaseVariableSkin();
            ReleaseLayers();
            ReleaseKontakt();
            foreach (var c in proxies)
                custom.Remove(c);
            proxies.Clear();
            foreach (var h in holders.Values)
                if (h.root)
                {
                    h.root.SetActive(false);
                    U.Destroy(h.root);
                }
            holders.Clear();
            foreach (var mesh in generated)
                if (mesh)
                    U.Destroy(mesh);
            generated.Clear();

        }
    }
}
