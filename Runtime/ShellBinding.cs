using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Utility;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        // All vertices are in the variant's rest pose. Frame supplies the same
        // inverse bind offset as the corresponding exterior model joint.
        internal void AttachBelts(RunningGear left, RunningGear right)
        {
            left.AttachBelt(shells["Left track"]);
            right.AttachBelt(shells["Right track"]);
        }

        void BuildShells()
        {
            var rig = view.Rig;
            var key = rig.Variant.Key + ".fit.bytes";
            using (var input = typeof(GameHitBinding).Assembly.GetManifestResourceStream(key))
            using (var r = new BinaryReader(input ?? throw new InvalidDataException(key)))
            {
                if (r.ReadUInt32() != 0x32544946)
                    throw new InvalidDataException(key);
                int count = r.ReadInt32();
                if (count < 1 || count > 256)
                    throw new InvalidDataException(key);
                for (int i = 0; i < count; ++i)
                {
                    string id = r.ReadString(), frame = r.ReadString(), role = r.ReadString();
                    float ke = r.ReadSingle(), ce = r.ReadSingle();
                    bool angle = r.ReadBoolean();
                    int n = r.ReadInt32(), length = r.ReadInt32();
                    if (n < 3 || n > 65535 || length < 3 || length > 400000 || length % 3 != 0)
                        throw new InvalidDataException(id);
                    var v = new Vector3[n];
                    var f = new int[length];
                    for (int j = 0; j < n; j++)
                        v[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int j = 0; j < length; j++)
                        f[j] = r.ReadInt32();
                    if (role == "Kit1" || role == "Kit2")
                    {
                        if (!rig.Includes(role[3] - '0'))
                            continue;
                        role = "";
                    }
                    var mesh = Section(id, v, f);
                    // The lamp mesh uses the moving housing's pivot. Keep its reflector
                    // and back faces out of the penetration path.
                    if (role == "Lamp")
                    {
                        shells.Add(id, Plate(id, rig.Mesh(frame), Vector3.zero, Quaternion.identity, mesh, ke, ce, angle));
                        continue;
                    }
                    if (role == "Track") role = "";
                    if (role == "Variable")
                    {
                        variablePanels.Add(id, mesh);
                        continue;
                    }
                    if (role != "")
                        throw new InvalidDataException(role);
                    var c = Plate(id, view.Frame(frame), Vector3.zero, Quaternion.identity, mesh, ke, ce, angle);
                    shells.Add(id, c);

                }
                if (input.Position != input.Length)
                    throw new InvalidDataException(key);
            }

            MeshCollider Art(string id, string name, float rating)
            {
                var c = Plate(id, rig.Mesh(name), Vector3.zero, Quaternion.identity, rig.Query(name), rating, rating, false);
                shells.Add(id, c);
                return c;
            }
            for (int side = 0; side < 2; ++side)
            {
                string suffix = side == 0 ? "l" : "r", label = side == 0 ? "Left" : "Right";
                for (int j = 1; j <= 6; j++)
                {
                    string name = "wheel_" + suffix + "_" + j.ToString("00");
                    Art(name, name, 50);
                }
                Art(label + " idler", "wheel_" + suffix + "_front", 50);
                Art(label + " sprocket", "wheel_" + suffix + "_drive", 50);

            }
        }

        readonly Dictionary<string, Mesh> variablePanels = new Dictionary<string, Mesh>();
        static readonly FieldInfo[] materialFields = typeof(VariableArmor)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => f.IsDefined(typeof(SerializeField), false)).ToArray();

        // Resolve the instance's actual plate types once its raycast groups
        // have settled. Only retire originals after all four panels are live.
        void BindVariableSkin(Collider[] cells, NativeHitMask mask)
        {
            if (variablePanels.Count != 4)
                throw new InvalidDataException("Hull surfaces");
            var frame = GetHolder(view.Frame("Hull")).root.transform;
            foreach (var panel in variablePanels)
            {
                var name = panel.Key;
                var plate = cells.FirstOrDefault(c => c && c.name == name && c.GetComponent<VariableArmor>());
                if (!plate)
                    throw new InvalidDataException("Missing hull surface " + name);
                var source = plate.GetComponent<VariableArmor>();
                var go = new GameObject(view.Rig.Variant.Key + "_" + name)
                    { layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY, tag = "Penetrable" };
                go.SetActive(false);
                go.transform.SetParent(frame, false);
                var mesh = panel.Value;
                mesh.RecalculateNormals();
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var c = go.AddComponent<MeshCollider>();
                c.sharedMesh = mesh;
                var armor = go.AddComponent<VariableArmor>();
                foreach (var field in materialFields)
                    field.SetValue(armor, field.GetValue(source));
                armor.MaxAnglePenaltyRatio = source.MaxAnglePenaltyRatio;
                armor.MaxPenaltyCalcAngle = source.MaxPenaltyCalcAngle;
                armor.IdealIncomingThreatAngleZ = source.IdealIncomingThreatAngleZ;
                go.SetActive(true);
                armor.Unit = owner;
                // GHPC creates transient meshes for inverse-face queries at Awake.
                foreach (var copy in go.GetComponentsInChildren<MeshFilter>(true))
                    if (copy.sharedMesh && !generated.Contains(copy.sharedMesh))
                        generated.Add(copy.sharedMesh);
                if (!armor.isActiveAndEnabled || armor.ArmorType != source.ArmorType)
                    throw new InvalidDataException("Hull material " + name);
                shells.Add(name, c);
                custom.Add(c);
            }
            mask.UseFittedHull();
        }

        void ReleaseVariableSkin()
        {
            foreach (var id in variablePanels.Keys)
                if (shells.TryGetValue(id, out var c))
                    custom.Remove(c);
            variablePanels.Clear();
        }
    }
}
