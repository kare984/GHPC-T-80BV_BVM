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
        internal ThermalSurface(Vehicle owner, CompositeView view)
        {
            source = owner.GetComponent<HeatSource>();
            if (!source)
                return;
            foreach (var pair in view.Exterior)
                for (int i = 0; i < pair.Value.Length; i++)
                    Track(pair.Key, pair.Value[i], i);
        }
        internal void Track(Renderer renderer, Material paint, int index = 0)
        {
            if (source && paint && paint.HasProperty(Emission))
                surfaces.Add(new RendererMaterial { Renderer = renderer, MaterialIndex = index });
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
