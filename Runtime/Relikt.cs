using System;
using System.IO;
using GHPC;
using MelonLoader;
using UnityEngine;

namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        void BuildRelikt()
        {
            var rig = view.Rig;
            int grids = 0;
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
                armor.UndetonatedObjects = skirt ? new[] { inner.gameObject } : new[] { art.gameObject, inner.gameObject };
                armor.DetonatedObjects = Array.Empty<GameObject>();
                live.Add(armor, new Block
                {
                    cover = skirt ? null : skin, insert = insert, outer = skirt ? null : art.gameObject, inner = inner.gameObject
                });
                blocks.Add(armor);
            }
            if (blocks.Count != (rig.Variant.Remote ? 34 : rig.Kit == 2 ? 83 : 41) || grids != (rig.Kit == 2 ? 13 : 0))
                throw new InvalidDataException("Relikt assembly count");
            MelonLogger.Msg("[" + rig.Variant.Key + "] Relikt kit=" + rig.Kit + " modules=" + blocks.Count + " slats=" + grids);
        }
    }
}
