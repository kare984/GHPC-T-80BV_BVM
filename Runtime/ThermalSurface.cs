using System.Collections.Generic;
using GHPC.Thermals;
using GHPC.Utility;
using GHPC.Vehicle;
using UnityEngine;

namespace Kare.BV
{
    // The native heat source caches a renderer list before the replacement
    // mesh exists. Carry its value across on the instance, never the material.
    internal sealed class ThermalSurface
    {
        static readonly int Emission = Shader.PropertyToID("_FLIR_Emission");
        readonly HeatSource source;
        readonly List<RendererMaterial> surfaces = new List<RendererMaterial>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        float last = float.NaN;
        internal ThermalSurface(Vehicle owner, Transform root)
        {
            source = owner.GetComponent<HeatSource>();
            if (!source)
                return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].HasProperty(Emission) && (mats[i].name.StartsWith("T80BV_") || mats[i].name.StartsWith("T80BVM_")))
                        surfaces.Add(new RendererMaterial { Renderer = r, MaterialIndex = i });
            }
            Step(false);
        }
        internal void Step(bool inspecting)
        {
            if (!source)
                return;
            if (inspecting)
            {
                last = float.NaN;
                return;
            }
            var heat = source.Heat;
            if (float.IsNaN(heat) || last == heat)
                return;
            last = heat;
            foreach (var part in surfaces)
            {
                if (!part.Renderer)
                    continue;
                part.Get(block);
                block.SetFloat(Emission, heat);
                part.Set(block);
            }
        }
    }
}
