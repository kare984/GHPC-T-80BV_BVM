using System;
using System.IO;
using GHPC;
using MelonLoader;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        // The BVRM front curtains are separate turret meshes. The top strips
        // follow the mounting edges of cases 15..23, not the decor numbering.
        static readonly string[] BvrmCurtains =
        {
            "ex_decor_08", "ex_decor_09", "ex_decor_14", "ex_decor_13",
            "ex_decor_10", "ex_decor_11", "ex_decor_12", "ex_decor_07", "ex_decor_06"
        };

        static GameObject Curtain(ExteriorRig rig, string id)
        {
            const string prefix = "ex_era_turret_";
            if (!rig.Variant.Remote || !id.StartsWith(prefix, StringComparison.Ordinal) ||
                !int.TryParse(id.Substring(prefix.Length), out int number) ||
                (uint)(number - 15) >= BvrmCurtains.Length)
                return null;
            var mesh = rig.Mesh(BvrmCurtains[number - 15]);
            if (!mesh || !mesh.IsChildOf(rig["bone_turret"].joint) || !mesh.GetComponent<Renderer>())
                throw new InvalidDataException("BVRM curtain mount " + id);
            return mesh.gameObject;
        }

        void BuildRelikt()
        {
            var rig = view.Rig;
            int grids = 0, curtains = 0;
            foreach (var item in view.InteriorArt)
            {
                string name = item.Key;
                bool screen = name.StartsWith("SL_", StringComparison.Ordinal);
                if (!screen && !name.StartsWith("RL_", StringComparison.Ordinal))
                    continue;
                string id = name.Substring(3, name.Length - 6);
                var art = rig.Mesh(id);
                var inner = item.Value.transform;
                var frame = inner.parent;
                var shape = view.Query[name];
                if (!art || !shape || !art.IsChildOf(frame == view.Frame("Turret") ? rig["bone_turret"].joint : rig["骨骼"].joint))
                    throw new InvalidDataException("Relikt mount " + id);
                if (screen)
                {
                    // Keep the actual bar openings. A slat is passive, without an explosive charge.
                    Plate("Slat " + id, frame, inner.localPosition, inner.localRotation, shape, 5, 5, true);
                    ++grids;
                    continue;
                }
                bool bag = id.StartsWith("ex_era_hull_", StringComparison.Ordinal) && int.Parse(id.Substring(12)) >= 25;
                bool skirt = id.StartsWith("ex_armor_body_", StringComparison.Ordinal);
                float thickness = bag ? .5f : skirt ? 3f : 18f;
                var skin = Plate(id + "_case", frame, frame.InverseTransformPoint(art.position),
                    Quaternion.Inverse(frame.rotation) * art.rotation, rig.Query(id), thickness, thickness, true);
                var insert = Plate(id, frame, inner.localPosition, inner.localRotation, shape, bag ? 100 : 200, bag ? 450 : 650, false);
                var armor = insert.GetComponent<UniformArmor>();
                eraFlag.SetValue(armor, true);
                armor.SetName(rig.Variant.Display + " Relikt " + id);
                armor.SecondarySabotRha = armor.SecondaryHeatRha = 0;
                var curtain = Curtain(rig, id);
                if (curtain) ++curtains;
                armor.UndetonatedObjects = skirt ? new[] { inner.gameObject }
                    : curtain ? new[] { art.gameObject, inner.gameObject, curtain }
                    : new[] { art.gameObject, inner.gameObject };
                armor.DetonatedObjects = Array.Empty<GameObject>();
                live.Add(armor, new Block
                {
                    key=id, binding=this, cover = skirt ? null : skin, insert = insert, parts = armor.UndetonatedObjects
                });
                blocks.Add(armor);
            }
            if (blocks.Count != (rig.Variant.Remote ? 34 : rig.Kit == 2 ? 83 : 41) ||
                grids != (rig.Kit == 2 ? 13 : 0) || curtains != (rig.Variant.Remote ? BvrmCurtains.Length : 0))
                throw new InvalidDataException("Relikt assembly count");
            MelonLogger.Msg("[" + rig.Variant.Key + "] Relikt kit=" + rig.Kit + " modules=" + blocks.Count + " slats=" + grids + " curtains=" + curtains);
        }
    }
}
