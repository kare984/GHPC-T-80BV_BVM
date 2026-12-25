using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        // Retain the donor's floor, side and rear armor, engine deck,
        // hatches, drive train, fuel cells and compartment boundaries.
        // The seven glacis and ten cheek surfaces already include their
        // facings. Close the casting only outside those protected areas.
        void BuildShells()
        {
            var rig = view.Rig;
            var turret = view.Frame("Turret");
            var gun = view.Frame("Gun");
            var tube = view.Frame("Breech");
            MeshCollider Panel(string id, Transform parent, float ke, float ce, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                var f = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0 ?
                    new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
                var shape = Section(id, new[] { a, b, c, d }, f);
                return shells[id] = Plate(id, parent, Vector3.zero, Quaternion.identity, shape, ke, ce, false);
            }
            void Art(string id, string name, float ke, float ce)
            {
                var mesh = rig.Mesh(name);
                shells[id] = Plate(id, mesh, Vector3.zero, Quaternion.identity, rig.Query(name), ke, ce, false);
            }
            Art("Left track", "track_l", 25, 25);
            Art("Right track", "track_r", 25, 25);
            Art("Searchlight", "ex_lantern_05", 1, 1);
            Panel("Window", turret, 1, 1, P(-.55f, 1.989f, .767f), P(-.392f, 1.989f, .767f), P(-.392f, 2.122f, .767f), P(-.55f, 2.122f, .767f), Vector3.forward);
            // The driver visor interrupts the stack. Close only the visible
            // return above H04. Use the template deck value here.
            Panel("Driver visor lip", view.Frame("Hull"), 45, 45,
                P(-.296f, 1.3285f, 1.958f), P(.277f, 1.3285f, 1.958f),
                P(.322f, 1.395f, 1.795f), P(-.328f, 1.395f, 1.795f), Vector3.forward);
            // A rotating cylindrical mask stays seated in the vertical slot,
            // even when the 2A46 reaches its upper stop.
            var lip = new List<Vector3>();
            var arcs = new List<int>();
            var pivot = rig["bone_gun"].pivot;
            for (int j = 0; j <= 28; j++)
            {
                float a = (-105 + j * 7.5f) * Mathf.Deg2Rad;
                var centre = pivot + P(0, .258f * Mathf.Sin(a), .258f * Mathf.Cos(a));
                lip.Add(centre - Vector3.right * .1615f);
                lip.Add(centre + Vector3.right * .1615f);
                int k = 2 * j;
                if (j > 0)
                    arcs.AddRange(new[] { k - 2, k - 1, k, k, k - 1, k + 1 });
            }
            shells["Mantlet"] = Plate("Mantlet", gun, Vector3.zero, Quaternion.identity,
                Section("Mantlet", lip.ToArray(), arcs), 250, 300, false);

            var capFaces = new List<int>();
            var sides = new List<int>();
            var band = new List<int>();
            var rear = new List<int>();
            // Rest-pose stations are fitted to the actual edges of TL/TR.
            // A constant-height ellipse left gaps above the lower cheek.
            int sectors;
            Vector3[] cap;
            byte[] returns;
            using (var r = new BinaryReader(typeof(GameHitBinding).Assembly.GetManifestResourceStream("BVCast.bytes")))
            {
                if (r.ReadUInt32() != 0x31534143)
                    throw new InvalidDataException("BVCast");
                sectors = r.ReadInt32();
                if (sectors < 32 || sectors > 1024)
                    throw new InvalidDataException("BVCast sections");
                cap = new Vector3[sectors * 4 + 1];
                for (int i = 0; i < sectors * 4; i++)
                    cap[i] = P(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                cap[sectors * 4] = P(0, cap[3].y, 0);
                returns = r.ReadBytes(sectors);
            }
            for (int i = 0; i < sectors; i++)
            {
                int a = i * 4, b = ((i + 1) % sectors) * 4;
                capFaces.AddRange(new[] { sectors * 4, a + 3, b + 3 });
                for (int j = 0; j < 3; j++)
                {
                    if (j < 2 && returns[i] == 0)
                        continue;
                    var n = (cap[a + j] + cap[b + j]) * .5f;
                    var faces = j == 2 ? band : n.z < -.85f ? rear : sides;
                    faces.AddRange(new[] { a + j, b + j, b + j + 1, a + j, b + j + 1, a + j + 1 });
                }
            }
            void Casting(string key, List<int> faces, float ke, float ce)
            {
                var m = Section(key, cap, faces);
                shells[key] = Plate(key, turret, Vector3.zero, Quaternion.identity, m, ke, ce, true);
            }
            Casting("Roof", capFaces, 30, 40);
            Casting("Casting shoulder", band, 55, 65);
            Casting("Casting rear", rear, 80, 100);
            Casting("Casting side", sides, 55, 65);
            var pts = new List<Vector3>();
            var indices = new List<int>();
            var end = rig["emtr_gun_flame"].pivot;
            var start = end - rig["emtr_gun_flame"].axis * (end.z - 1.295f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f;
                var q = Quaternion.Euler(1.5f, 0, 0) * P(Mathf.Sin(a), Mathf.Cos(a), 0);
                pts.Add(start + q * .106f);
                pts.Add(end + q * .079f);
                int a0 = i * 2, a1 = (i + 1) % 24 * 2;
                indices.AddRange(new[] { a0, a0 + 1, a1 + 1, a0, a1 + 1, a1 });
            }
            shells["Barrel"] = Plate("Barrel", tube, Vector3.zero, Quaternion.identity, Section("Tube", pts.ToArray(), indices), 22.5f, 22.5f, false);
        }
    }
}
