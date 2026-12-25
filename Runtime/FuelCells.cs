using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        readonly Dictionary<Transform, Transform> fuel = new Dictionary<Transform, Transform>();
        int fuelCount => fuel.Count;
        Transform wetAnchor, wetTank;
        Vector3 tankCenter;
        // Fitting the tracks changes the exterior's vertical offset. The
        // native hull cell stays on the chassis even when X-ray is off.
        // Share a moving frame between the rack and its query colliders.
        void AnchorWetRack(MeshCollider source)
        {
            wetTank = source.transform;
            tankCenter = source.sharedMesh.bounds.center;
            wetAnchor = new GameObject("BV wet rack").transform;
            wetAnchor.SetParent(view.Frame("Hull"), false);
            wetAnchor.position = wetTank.TransformPoint(tankCenter);
            var reference = new Vector3(.75395f, 1.0044f, 1.12825f);
            foreach (var pair in view.InteriorArt)
            {
                if (!AssetSet.WetPart(pair.Key, out _, out _))
                    continue;
                var t = pair.Value.transform;
                t.SetParent(wetAnchor, false);
                t.localPosition -= reference;
            }
        }
        void AlignFuel()
        {
            var toHull = view.Frame("Hull").worldToLocalMatrix;
            foreach (var item in fuel)
            {
                if (!item.Key || !item.Value)
                    continue;
                var relative = toHull * item.Value.localToWorldMatrix;
                item.Key.SetLocalPositionAndRotation(relative.GetColumn(3), relative.rotation);
                item.Key.localScale = relative.lossyScale;
            }
        }
        void BuildFuel(Collider[] cells)
        {
            // These thirteen VariableArmor colliders, their flammable items and
            // all damage references stay owned by the active T-80B chassis.
            // Use their current shared meshes and full relative transforms for
            // the BV inspection display. Nothing is exported from the game.
            foreach (var c in cells)
            {
                if (!(c is MeshCollider source) || !source.sharedMesh)
                    continue;
                if (!c.name.StartsWith("FuelTank_", StringComparison.Ordinal) &&
                   !c.name.StartsWith("fuel tank", StringComparison.Ordinal))
                    continue;
                var mesh = source.sharedMesh;
                var part = view.Part("fuel_" + c.name, "Hull", Vector3.zero, mesh, mesh, false);
                fuel.Add(part.transform, source.transform);
                if (c.name == "FuelTank_003")
                    AnchorWetRack(source);
            }
            AlignFuel();
            if (fuelCount == 0)
                throw new InvalidDataException("No T-80B fuel geometry");
        }
    }
}
