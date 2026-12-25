using System;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class AssetSet
    {
        // The stock FuelTank_003 is already part of the chassis. The imported
        // reserve rack was drawn around a different tank. Align once, before
        // creating the display and query meshes, in the Hull frame (metres).
        static readonly Vector2[] ChargeBores = {
            new Vector2(1.2596f,1.2748f),
            new Vector2(1.1004f,1.1921f),new Vector2(1.1004f,1.3754f),
            new Vector2(.9213f,1.1921f),new Vector2(.9213f,1.3754f),
            new Vector2(.7432f,1.1921f),new Vector2(.7432f,1.3754f)
        };
        static readonly float[] NoseRows = { 1.1637f, 1.2918f, 1.0237f, .8837f, .7437f };

        internal static bool WetPart(string name, out int id, out bool charge)
        {
            id = 0;
            charge = false;
            if (!name.StartsWith("ammo_", StringComparison.Ordinal))
                return false;
            var fields = name.Split('_');
            if (fields.Length != 4 || fields[3] != "xray" || !int.TryParse(fields[2], out id))
                return false;
            charge = fields[1] == "body";
            // Turret 32 belongs to the aft reserve, between the rear cells.
            return charge ? id >= 31 && id <= 37 : fields[1] == "turret" && id >= 30 && id != 32 && id <= 37;
        }

        static void FitWetRack(Part part, Vector3[] vertices, Vector3[] normals)
        {
            if (part.group != "Hull" || !WetPart(part.name, out int id, out bool charge))
                return;
            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var v in vertices)
                bounds.Encapsulate(v);
            Vector3 center = bounds.center;
            if (charge || id <= 31)
            {
                // Two upright projectiles are beside the inboard wall.
                Vector2 yz = charge ? ChargeBores[id - 31] : new Vector2(.9571f, id == 30 ? 1.339f : 1.502f);
                var pivot = new Vector3(charge ? .754f : .463f, yz.x, yz.y) - center;
                part.pivot = new[] { pivot.x, pivot.y, pivot.z };
                return;
            }

            // Align the five angled rounds with the tapered passages. The
            // authored pivots differ, so use the tip and axis of each mesh.
            Vector3 axis = new Vector3(.7615f, 0, -.64813f).normalized;
            var tip = vertices[0];
            foreach (var v in vertices)
                if (Vector3.Dot(v - tip, axis) > 0)
                    tip = v;
            var dir = new Vector3(.4104f, 0, -.1914f).normalized;
            var rot = Quaternion.FromToRotation(axis, dir);
            float x = id == 37 ? .932f : .954f; // lower corner has a bevel
            float z = (id == 34 ? 1.0978f : 1.0376f) + (x - .54875f) * dir.z / dir.x;
            var nose = new Vector3(x, NoseRows[id - 33], z);
            var mid = nose - dir * .32025f;
            part.pivot = new[] { mid.x, mid.y, mid.z };
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 dv = vertices[i] - tip;
                float back = -Vector3.Dot(dv, axis);
                Vector3 radial = dv + axis * back;
                // Retain the full base outside the cell. Constrain successive
                // rings within the narrowest flat of the decagonal bore.
                float radius = Mathf.Max(.002f, .0248f + .067f * back);
                vertices[i] = nose - mid - dir * back + rot * Vector3.ClampMagnitude(radial, radius);
                normals[i] = rot * normals[i];
            }
        }
    }
}
