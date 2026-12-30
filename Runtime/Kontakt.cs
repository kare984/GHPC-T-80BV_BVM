using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using HarmonyLib;
using UnityEngine;
namespace Kare.BV
{
    internal sealed partial class GameHitBinding
    {
        static readonly System.Reflection.FieldInfo eraFlag = AccessTools.Field(typeof(UniformArmor), "_isEra");
        static readonly Dictionary<UniformArmor, Block> live = new Dictionary<UniformArmor, Block>();
        readonly List<UniformArmor> blocks = new List<UniformArmor>(120);
        internal readonly List<string> SpentTiles=new List<string>();
        sealed class Block
        {
            internal string key;
            internal GameHitBinding binding;
            internal MeshCollider cover, insert;
            internal GameObject[] parts;
        }
        static void InstallKontakt(HarmonyLib.Harmony harmony)
        {
            if (eraFlag == null)
                throw new MissingFieldException("UniformArmor _isEra");
            harmony.Patch(AccessTools.Method(typeof(UniformArmor), nameof(UniformArmor.Detonate)),
                postfix: new HarmonyMethod(typeof(GameHitBinding), nameof(Retire)));
        }
        static void Retire(UniformArmor __instance)
        {
            if (!__instance || !__instance.IsDetonated || !live.TryGetValue(__instance, out var block))
                return;
            live.Remove(__instance);
            block.binding.SpentTiles.Add(block.key);
            if (block.cover)
                block.cover.enabled = false;
            if (block.insert)
                block.insert.enabled = false;
            // An X-ray toggle can re-enable a renderer. Retire the individual
            // transforms too. Never edit a mesh shared by a neighbouring vehicle.
            foreach (var part in block.parts)
                if (part)
                    part.SetActive(false);
        }
        void BuildKontakt()
        {
            var hull = view.Frame("Hull");
            var turret = view.Frame("Turret");
            foreach (var item in view.InteriorArt)
            {
                var n = item.Key;
                if (!n.StartsWith("K1_", StringComparison.Ordinal))
                    continue;
                var key = n.Substring(0, n.Length - 3);
                var art = view.Rig.Mesh(key);
                var part = item.Value;
                var frame = key[3] == 'H' ? hull : turret;
                var outer = art.GetComponent<MeshFilter>();
                var shape = view.Query[n];
                if (!outer || part.transform.parent != frame || shape.triangles.Length != 72)
                    throw new InvalidDataException(key + " insert count or parent");
                // Resolve through the art transform to retain the bone offset.
                var position = frame.InverseTransformPoint(art.position);
                var rotation = Quaternion.Inverse(frame.rotation) * art.rotation;
                var skin = Plate(key + "_case", frame, position, rotation, outer.sharedMesh, 3f, 3.5f, true);
                // Same game values as the local 1985 Kontakt-1 pack.
                var active = Plate(key, frame, part.transform.localPosition, part.transform.localRotation, shape, 20, 400, false);
                var armor = active.GetComponent<UniformArmor>();
                eraFlag.SetValue(armor, true);
                armor.SetName("T-80BV Kontakt-1 " + key);
                armor.SecondarySabotRha = 0;
                armor.SecondaryHeatRha = 0;
                armor.UndetonatedObjects = new[] { art.gameObject, part.gameObject };
                armor.DetonatedObjects = Array.Empty<GameObject>();
                live.Add(armor, new Block { key=key, binding=this, cover = skin, insert = active, parts = armor.UndetonatedObjects });
                blocks.Add(armor);
            }
            if (blocks.Count != 120)
                throw new InvalidDataException("BV Kontakt-1 block count");
        }
        void ReleaseKontakt()
        {
            foreach (var a in blocks)
                live.Remove(a);
            blocks.Clear();
        }
    }
}
