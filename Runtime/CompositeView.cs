using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.BV
{
    internal sealed class CompositeView : MonoBehaviour
    {
        internal readonly Dictionary<string, MeshFilter> InteriorArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, MeshFilter> HitArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, Mesh> Query = new Dictionary<string, Mesh>();
        internal ExteriorRig Rig
        {
            get; private set;
        }
        internal bool CompositeBound;
        public bool Inspecting
        {
            get; private set;
        }
        readonly List<Material> palette = new List<Material>();
        readonly Dictionary<Color, Material> finishes = new Dictionary<Color, Material>();
        readonly List<Renderer> sections = new List<Renderer>();
        readonly Dictionary<Renderer, Material[]> exterior = new Dictionary<Renderer, Material[]>();
        // The cached paint remains available when a vehicle is created in X-ray.
        internal IEnumerable<KeyValuePair<Renderer, Material[]>> Exterior => exterior;
        internal Material ExteriorPaint(string key) => exterior[Rig.Mesh(key).GetComponent<Renderer>()][0];
        readonly Dictionary<int, Material[]> veil = new Dictionary<int, Material[]>();
        readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        int showingLayer = -1;
        Shader shader;
        Material Make(Shader shader, string name, Color tint, bool ghost)
        {
            var m = new Material(shader) { name = Rig.Variant.Key + "_" + name };
            palette.Add(m);
            if (!ghost)
                tint = new Color(tint.r * .84f, tint.g * .84f, tint.b * .84f, tint.a);
            m.color = tint;
            m.SetFloat("_Metallic", ghost ? 0f : .16f);
            m.SetFloat("_Glossiness", ghost ? .12f : .32f);
            if (tint.a < .999f)
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)RenderQueue.Transparent + (ghost ? 0 : 5);
            }
            // Preserve the collection colours under the dim lighting in the showcase.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", tint.linear * (ghost ? .09f : .165f));
            return m;
        }

        internal static Color Tint(string name, bool composite)
        {
            if (composite)
            {
                if (name.StartsWith("H03") || name.EndsWith("03"))
                    return new Color(.24f, .43f, .54f);
                if (name.EndsWith("01"))
                    return new Color(.36f, .63f, .70f);
                int index = int.Parse(name.Substring(name.StartsWith("H") ? 1 : 2, 2));
                return index % 2 == 0 ? new Color(.29f, .59f, .67f) : new Color(.77f, .66f, .48f);
            }
            if (name.StartsWith("aps_ammo_"))
                return new Color(.86f, .63f, .31f);
            if (name.StartsWith("ammo_"))
                return new Color(.90f, .51f, .18f);
            if (name.StartsWith("SL_"))
                return new Color(.45f, .50f, .51f);
            if (name.StartsWith("K1_") || name.StartsWith("RL_"))
                return new Color(.79f, .36f, .23f);
            if (name.StartsWith("fuel"))
                return new Color(.83f, .68f, .18f);
            if (name == "commander_xray" || name == "driver_xray" || name == "loader_xray" || name == "gunner_xray")
                return new Color(.52f, .77f, .39f);
            if (name.StartsWith("optic"))
                return new Color(.26f, .71f, .96f);
            return new Color(.62f, .59f, .59f);
        }
        internal Transform Frame(string group)
        {
            if (groups.TryGetValue(group, out var t))
                return t;
            var joint = Rig[group == "Turret" ? "bone_turret" : group == "Gun" ? "bone_gun" : group == "Cupola" ? "bone_mg_aa_h_01" : group == "Roof" ? "bone_mg_aa_v_01" : group == "Breech" ? "bone_gun_barrel" : "骨骼"];
            t = new GameObject("Sections " + group).transform;
            joint.Mount(t, Vector3.zero);
            groups.Add(group, t);
            return t;
        }
        internal MeshFilter Part(string name, string group, Vector3 pivot, Mesh display, Mesh hit, bool composite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Frame(group), false);
            go.transform.localPosition = pivot;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = display;
            var r = go.AddComponent<MeshRenderer>();
            var tint = Tint(name, composite);
            // Per face, so the entire stack still reveals the modules behind it.
            if (composite)
            {
                bool hull = name.StartsWith("H");
                bool casing = name.EndsWith("01") || name.EndsWith("05");
                tint.a = hull ? (casing ? .30f : .18f) : (casing ? .37f : .245f);
                if (Rig.Variant.Modern)
                    tint.a = hull ? (name.StartsWith("H01") ? .26f : .145f) : (casing ? .31f : .19f);
            }
            if (!finishes.TryGetValue(tint, out var mat))
                finishes[tint] = mat = Make(shader, name, tint, false);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = Inspecting;
            go.layer = Inspecting ? showingLayer : gameObject.layer;
            sections.Add(r);
            (composite ? HitArt : InteriorArt).Add(name, mf);
            Query.Add(name, hit);
            return mf;
        }
        public void Initialize(AssetSet.Model armor, AssetSet.Model inside, AssetSet.Model reactive, ExteriorRig rig, Func<AssetSet.Part, Mesh> load, Dictionary<string, Mesh> queries)
        {
            Rig = rig;
            shader = Shader.Find("Standard");
            var glass = Make(shader, "InspectionShell", new Color(.41f, .54f, .63f, .054f), true);
            // At this stage the hierarchy contains only exterior surfaces, including the flexible cover.
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var materials = exterior[r] = r.sharedMaterials;
                if (!veil.ContainsKey(materials.Length))
                {
                    var v = veil[materials.Length] = new Material[materials.Length];
                    for (int i = 0; i < v.Length; i++)
                        v[i] = glass;
                }
            }
            foreach (var block in new[] { inside, armor, reactive })
                foreach (var p in block.parts)
                {
                    if (!rig.Includes(p.kit))
                        continue;
                    var display = load(p);
                    var pivot = new Vector3(p.pivot[0], p.pivot[1], p.pivot[2]);
                    var item = Part(p.name, p.name == "cannon_breech_xray" ? "Breech" : p.group, pivot, display, queries[p.file], block == armor);
                    if (p.name == "gun_barrel_02_xray")
                    {
                        var q = Quaternion.AngleAxis(-1.5f, Vector3.right);
                        var center = rig["bone_mg_aa_v_01"].pivot;
                        item.transform.localPosition = center + q * (pivot - center);
                        item.transform.localRotation = q;
                    }
                }
        }
        public void SetNativeInspection(bool show, int layer)
        {
            if (show && (layer < 0 || layer > 31) || Inspecting == show && (!show || layer == showingLayer))
                return;
            Inspecting = show;
            showingLayer = show ? layer : -1;
            foreach (var r in sections)
                if (r)
                {
                    r.gameObject.layer = show ? layer : gameObject.layer;
                    r.enabled = show;
                }
            foreach (var pair in exterior)
                if (pair.Key)
                {
                    pair.Key.sharedMaterials = show ? veil[pair.Value.Length] : pair.Value;
                    pair.Key.shadowCastingMode = show ? ShadowCastingMode.Off : ShadowCastingMode.On;
                }
        }
        void OnDestroy()
        {
            foreach (var mat in palette)
                if (mat)
                    Destroy(mat);
        }
    }
}
