using System.Collections.Generic;
using System;
using System.Reflection;
using GHPC;
using GHPC.Player;
using GHPC.Utility;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Kare.BV
{
    // Like B3A's display-only gate, bind to the game's own inspection state.
    // Ownership is established by the actual unit hierarchy, never distance.
    internal static class NativeInspection
    {
        static bool pluginPatched;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (pluginPatched)
                return;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(assembly.GetName().Name, "XrayInterior", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    var method = AccessTools.Method(assembly.GetType("XrayInterior.XrayInteriorMod"), "ShowXray", Type.EmptyTypes);
                    if (method == null || !method.IsStatic || method.ReturnType != typeof(bool))
                        throw new MissingMethodException("XrayInterior.ShowXray");
                    harmony.Patch(method, postfix: new HarmonyMethod(typeof(NativeInspection), nameof(FilterPlugin)));
                    pluginPatched = true;
                    MelonLogger.Msg("[T80BV] XrayInterior filter ready (own selected unit only)");
                }
                catch (Exception ex) { MelonLogger.Warning("[T80BV] XrayInterior filter unavailable: " + ex.Message); }
                return;
            }
        }
        internal static bool SuppressPluginFor(Unit unit) =>
            unit is Vehicle && VehicleVariant.Find(unit.UniqueName) != null && unit.GetComponent<VisualBinding>() != null;
        static void FilterPlugin(ref bool __result)
        {
            if (!__result)
                return;
            var player = PlayerInput.Instance;
            if (player && SuppressPluginFor(player.CurrentPlayerUnit))
                __result = false;
        }
        static readonly System.Reflection.FieldInfo AarRenderers =
            AccessTools.Field(typeof(AarVisual), "_renderers");
        static readonly System.Reflection.FieldInfo ModelRenderers =
            AccessTools.Field(typeof(AarModel), "_renderers");

        internal static HashSet<Renderer> Collect(Vehicle owner, Transform replacement)
        {
            var result = new HashSet<Renderer>();
            if (!owner || !replacement)
                return result;
            bool Owned(Transform t) => t && !t.IsChildOf(replacement) &&
                (t.GetComponentInParent<Vehicle>(true) == owner || CodeUtils.GetParentUnitFollowAware(t) == owner);
            void Add(IEnumerable<Renderer> candidates)
            {
                if (candidates == null)
                    return;
                foreach (var r in candidates)
                {
                    // Explicit inspection renderers may use a special layer or have no MeshFilter.
                    // Particles, exhaust, and trail effects are excluded.
                    if (r && Owned(r.transform) && !(r is ParticleSystemRenderer) &&
                        !(r is TrailRenderer) && !r.GetComponent<ParticleSystem>())
                        result.Add(r);
                }
            }
            void CollectRoot(Transform root)
            {
                foreach (var v in root.GetComponentsInChildren<AarVisual>(true))
                {
                    if (!v || !Owned(v.transform))
                        continue;
                    Add(AarRenderers?.GetValue(v) as IEnumerable<Renderer>);
                    if (v.SpecificRenderers != null && v.SpecificRenderers.Length != 0)
                        Add(v.SpecificRenderers);
                    else
                        Add(v.GetComponentsInChildren<Renderer>(true));
                }
                foreach (var v in root.GetComponentsInChildren<AarModel>(true))
                {
                    if (!v || !Owned(v.transform))
                        continue;
                    Add(ModelRenderers?.GetValue(v) as IEnumerable<Renderer>);
                    Add(v.GetComponentsInChildren<Renderer>(true));
                }
            }
            CollectRoot(owner.transform);
            // Preplaced vehicles may already have detached AAR roots when mounted.
            foreach (var target in owner.GetComponentsInChildren<LateFollowTarget>(true))
            {
                if (!target || !Owned(target.transform))
                    continue;
                foreach (var f in target.LateFollowers)
                    if (f && !f.transform.IsChildOf(owner.transform) && ReferenceEquals(f.ParentUnit, owner))
                        CollectRoot(f.transform);
            }
            return result;
        }

        internal static void Suppress(Renderer renderer)
        {
            if (!renderer)
                return;
            // Native visibility events change enabled, while this flag keeps
            // the renderer suppressed independently of those events.
            if (!renderer.forceRenderingOff)
                renderer.forceRenderingOff = true;
            if (renderer.enabled)
                renderer.enabled = false;
        }

        // Called only for renderers captured while under our vehicle. The game
        // moves native display objects to another hierarchy shortly after spawn.
        // Keep that original identity, but relinquish anything a peer now owns.
        internal static bool KeepDetached(Vehicle owner, Transform replacement, Renderer renderer)
        {
            if (!owner || !replacement || !renderer || !renderer.gameObject.scene.IsValid() ||
                renderer.transform.IsChildOf(replacement) || AmmoInspectionMask.IsAmmoHierarchy(renderer))
                return false;
            return renderer.GetComponentInParent<Vehicle>(true) == null;
        }

        internal static void Step(CompositeView view)
        {
            if (!view)
                return;
            var constants = ConstantsAndInfoManager.Instance;
            bool review = AarController.ShowXray;
            bool live = WorldScript.ShowingAllAarModels;
            // The review camera uses the X-ray-only layer; the live internal
            // view uses the game's ordinary AAR model layer.
            int layer = review ? (constants ? constants.XrayOnlyLayer : 21)
                               : (constants ? constants.AarLayer : 15);
            view.SetNativeInspection(review || live, layer);
        }
    }
}
