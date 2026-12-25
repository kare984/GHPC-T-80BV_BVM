using System;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace Kare.BV
{
    // Own cloned materials only. Texture names, UVs and masks are local to the vehicle.
    internal static class VehicleFinish
    {
        internal static bool IsVehiclePaint(Material source)
        {
            return source && source.shader && source.shader.name == "GHPC/VehicleShader" &&
                source.shader.isSupported && source.renderQueue < 2500 &&
                source.HasProperty("_Albedo") && source.GetTexture("_Albedo") &&
                source.HasProperty("_Normal") && source.HasProperty("_Smoothness");
        }

        internal static Material Find(IEnumerable<Renderer> renderers)
        {
            foreach (var renderer in renderers)
                if (renderer)
                    foreach (var m in renderer.sharedMaterials)
                        if (IsVehiclePaint(m))
                            return m;
            return null;
        }

        static void Bind(Material m, string slot, Texture map)
        {
            if (!m.HasProperty(slot))
                return;
            m.SetTexture(slot, map);
            m.SetTextureScale(slot, Vector2.one);
            m.SetTextureOffset(slot, Vector2.zero);
        }

        internal static Material TryCreate(Material template, string name, Texture2D color, Texture2D normal, Texture2D packed)
        {
            if (!IsVehiclePaint(template) || !color || !normal || !packed)
                return null;
            Material result = null;
            try
            {
                result = new Material(template) { name = name, enableInstancing = true };
                Bind(result, "_Albedo", color);
                Bind(result, "_Normal", normal);
                Bind(result, "_Smoothness", packed);
                Bind(result, "_CamoLayer", color);
                Bind(result, "_PaintMask", Texture2D.blackTexture);
                Bind(result, "_Occlusion", Texture2D.whiteTexture);
                foreach (var slot in new[]{"_Cutoff","_CamoAmount","_hackcamoUVs","_ScorchAmount",
                    "_ScorchSmoothnessInfluence","_snow","_dirt","_FLIR_Emission"})
                    if (result.HasProperty(slot))
                        result.SetFloat(slot, 0f);
                result.EnableKeyword("_NORMALMAP");
                result.EnableKeyword("_METALLICGLOSSMAP");
                result.SetFloat("_Global_SnowLevel", 0f);
                if (result.HasProperty("_forcenosnow"))
                {
                    result.SetFloat("_forcenosnow", 1);
                    result.EnableKeyword("_FORCENOSNOW_ON");
                }
                return result;
            }
            catch (Exception ex)
            {
                if (result)
                    UnityEngine.Object.Destroy(result);
                MelonLogger.Warning("[T80BV] Using Standard on " + name + " (" + ex.Message + ")");
                return null;
            }
        }

    }
}
