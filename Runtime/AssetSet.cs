using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kare.BV
{
    internal sealed partial class AssetSet
    {
        [Serializable]
        public class Mat
        {
            public string name, albedo, normal, metallic, camo; public float[] color;
        }
        [Serializable]
        public class Part
        {
            public string name, file, group, bone; public int vertexCount, triangleCount, kit; public int[] frontCounts; public float[] pivot; public float[][] bounds; public Mat[] materials;
        }
        [Serializable]
        public class Model
        {
            public string role; public Part[] parts;
        }
        [Serializable]
        public class Manifest
        {
            public int formatVersion; public string key; public Dictionary<string, ExteriorRig.Entry> bones; public Model[] models;
        }
        readonly string directory; readonly Manifest manifest;
        readonly VehicleVariant variant;
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Mesh> collisionMeshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static Vector3 V(float[] p) => new Vector3(p[0], p[1], p[2]);
        internal AssetSet(string path, VehicleVariant type)
        {
            directory = path;
            variant = type;
            manifest = Newtonsoft.Json.JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(Path.Combine(path, "mesh_manifest.json")));
            if (manifest == null || manifest.key != type.Key || manifest.formatVersion != 1 || manifest.bones?.Count != type.JointCount ||
               manifest.models?.Length != 4 || manifest.models.Single(x => x.role == type.Reactive).parts?.Length != type.InsertCount || manifest.models.Single(x => x.role == "exterior").parts?.Length != type.MeshCount ||
               manifest.models.Single(x => x.role == "interior").parts?.Length != type.InteriorCount ||
               manifest.models.Single(x => x.role == "composite").parts?.Length != type.CompositeCount)
                throw new InvalidDataException("Incorrect data for " + type.Display);
            Require("Textures", "paint_detail.png");
            Require("Textures", "paint_grain.png");
            foreach (var model in manifest.models)
                foreach (var p in model.parts)
                {
                    Require("Meshes", p.file);
                    foreach (var mat in p.materials)
                        foreach (var tex in new[] { mat.albedo, mat.normal, mat.metallic })
                            if (!string.IsNullOrEmpty(tex))
                                Require("Textures", tex);
                }
        }
        public void Release()
        {
            foreach (var mat in materials.Values)
                if (mat != null)
                    UnityEngine.Object.Destroy(mat);
            foreach (var mesh in meshes.Values)
                if (mesh != null)
                    UnityEngine.Object.Destroy(mesh);
            foreach (var mesh in collisionMeshes.Values)
                if (mesh != null)
                    UnityEngine.Object.Destroy(mesh);
            collisionMeshes.Clear();

            foreach (var tex in textures.Values)
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            FreeCoat();
            paints.Clear();
            materials.Clear();
            meshes.Clear();
            textures.Clear();
        }
        void Require(string folder, string file)
        {
            if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file || !File.Exists(Path.Combine(directory, folder, file)))
                throw new FileNotFoundException("Missing asset " + file);
        }
        Texture2D LoadTexture(string name, bool linear)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            if (textures.TryGetValue(name, out var old))
                return old;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = variant.Key + "_" + name };
            try
            {
                if (!ImageConversion.LoadImage(t, File.ReadAllBytes(Path.Combine(directory, "Textures", name)), false))
                    throw new InvalidDataException(name);
                // Set the mip limit after LoadImage reallocates texture storage.
                if (!t.ignoreMipmapLimit)
                    t.ignoreMipmapLimit = true;
                t.Apply(false, true);
            }
            catch
            {
                UnityEngine.Object.Destroy(t);
                throw;
            }
            // Per-texture sampling. Do not change global GHPC quality settings.
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 16;
            t.filterMode = FilterMode.Trilinear;
            t.mipMapBias = name.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase) ? -.12f :
                name.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase) || name == "paint_grain.png" ? .10f : 0f;
            if (t.activeMipmapLimit != 0)
                MelonLogger.Warning("[T80BV] texture limit " + name + "=" + t.activeMipmapLimit);
            textures.Add(name, t);
            return t;
        }
        Material LoadMaterial(Mat m, Material native)
        {
            if (materials.TryGetValue(m.name, out var old))
                return old;
            bool paint = !string.IsNullOrEmpty(m.camo);
            bool glass = m.name.Contains("glass");
            bool filter = m.name == "luna_filter_glass" || m.name == "BV_1G42_glass" || m.name == "BVM_Sosna_glass";
            bool track = m.name.Contains("track");
            bool screen = m.name == "net_f" || m.name == "net_b";
            var albedo = BodyColor(m);
            var normal = LoadTexture(m.normal, true);
            var metallic = LoadTexture(m.metallic, true);
            string name = variant.Key + "_" + m.name;
            // RunningGear uses the Standard _MainTex_ST for belt movement.
            // Keep both cutouts and the smooth lens coating on separate shaders.
            if (!track && !screen && !glass)
            {
                var vehicle = VehicleFinish.TryCreate(native, name, albedo, normal, metallic);
                if (vehicle)
                {
                    TrackCoat(m,vehicle);
                    materials.Add(m.name, vehicle);
                    return vehicle;
                }
            }
            var shader = Shader.Find("Standard");
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Standard shader unavailable for " + name);
            var mat = new Material(shader) { name = name };
            mat.SetColor("_Color", albedo ? Color.white : glass && !filter ? new Color(.092f, .127f, .155f, 1) : new Color(m.color[0], m.color[1], m.color[2], 1f));
            if (mat.HasProperty("_Cull"))
                mat.SetInt("_Cull", (int)CullMode.Back);
            if (albedo)
                mat.SetTexture("_MainTex", albedo);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICGLOSSMAP");
            }
            mat.SetFloat("_BumpScale", 1f);
            if (m.name == "luna_filter_glass")
            {
                // The lens stays dark unless its own IR circuit is visible in NODs.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (m.name == "BV_1G42_glass")
                mat.SetFloat("_Metallic", .34f);
            mat.SetFloat("_Glossiness", m.name == "BV_1G42_glass" ? .86f : filter ? .48f : glass ? .71f : .2f);
            mat.SetFloat("_GlossMapScale", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            if (paint && albedo != null && mat.HasProperty("_DetailAlbedoMap") && mat.HasProperty("_DetailNormalMap"))
            {
                var detail = LoadTexture("paint_detail.png", false);
                var grain = LoadTexture("paint_grain.png", true);
                var tile = new Vector2(albedo.width / 304f, albedo.height / 304f);
                mat.SetTexture("_DetailAlbedoMap", detail);
                mat.SetTextureScale("_DetailAlbedoMap", tile);
                mat.SetTexture("_DetailNormalMap", grain);
                if (mat.HasProperty("_DetailNormalMapScale"))
                    mat.SetFloat("_DetailNormalMapScale", .13f);
                if (mat.HasProperty("_UVSec"))
                    mat.SetFloat("_UVSec", 0f);
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            if ((track || screen) && mat.HasProperty("_Cutoff"))
            {
                // Track UVs overlap intentionally. All three maps use _MainTex_ST
                // so the authored spaces between links follow the animated belt.
                if (mat.HasProperty("_Mode"))
                    mat.SetFloat("_Mode", 1f);
                mat.SetFloat("_Cutoff", track ? .36f : .30f);
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            TrackCoat(m,mat);
            materials.Add(m.name, mat);
            return mat;
        }
        Mesh LoadMesh(Part p, bool section = false, ExteriorRig rig = null)
        {
            if (meshes.TryGetValue(p.file, out var old))
                return old;
            using (var f = new BinaryReader(File.OpenRead(Path.Combine(directory, "Meshes", p.file))))
            {
                if (new string(f.ReadChars(4)) != "TR10")
                    throw new InvalidDataException(p.file);
                int n = f.ReadInt32(), slots = f.ReadInt32();
                if (n != p.vertexCount || n <= 0 || slots != p.materials.Length)
                    throw new InvalidDataException(p.file);
                var vertices = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    vertices[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    normals[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    uv[i] = new Vector2(f.ReadSingle(), f.ReadSingle());
                }
                var submeshes = new int[slots][];
                int total = 0;
                for (int s = 0; s < slots; s++)
                {
                    int len = f.ReadInt32();
                    if (len < 0 || len % 3 != 0)
                        throw new InvalidDataException(p.file);
                    var ix = submeshes[s] = new int[len];
                    for (int i = 0; i < len; i++)
                    {
                        ix[i] = f.ReadInt32();
                        if (ix[i] < 0 || ix[i] >= n)
                            throw new InvalidDataException(p.file);
                    }
                    total += len / 3;
                }
                if (total != p.triangleCount || f.BaseStream.Position != f.BaseStream.Length)
                    throw new InvalidDataException(p.file);

                if (section)
                    FitWetRack(p, vertices, normals);
                n = vertices.Length;
                var mesh = new Mesh { name = variant.Key + "_" + p.name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uv;
                mesh.subMeshCount = slots;
                for (int s = 0; s < slots; s++)
                    mesh.SetTriangles(submeshes[s], s, false);
                if (section)
                {
                    // The interior has no UVs and includes open surfaces. Draw both
                    // sides with the correct normals without editing the source files.
                    if (slots != 1)
                        throw new InvalidDataException(p.file);
                    var ix = mesh.triangles;
                    // Keep the authored winding for GHPC. The reversed faces below
                    // are only for the transparent inspection overlay.
                    var query = new Mesh { name = p.file + " query", indexFormat = mesh.indexFormat };
                    query.vertices = vertices;
                    query.triangles = ix;
                    query.RecalculateBounds();
                    collisionMeshes.Add(p.file, query);
                    int l = ix.Length;
                    Array.Resize(ref ix, l * 2);
                    var v2 = new Vector3[2 * n];
                    var n2 = new Vector3[2 * n];
                    for (int i = 0; i < n; i++)
                    {
                        v2[i] = v2[i + n] = vertices[i];
                        n2[i] = normals[i];
                        n2[i + n] = -normals[i];
                    }
                    for (int i = 0; i < l; i += 3)
                    {
                        int a = ix[i], b = ix[i + 1], c = ix[i + 2];
                        if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), normals[a] + normals[b] + normals[c]) < 0)
                        {
                            ix[i + 1] = c;
                            ix[i + 2] = b;
                        }
                        ix[l + i] = n + ix[i];
                        ix[l + i + 1] = n + ix[i + 2];
                        ix[l + i + 2] = n + ix[i + 1];
                    }
                    mesh.Clear(false);
                    mesh.vertices = v2;
                    mesh.normals = n2;
                    mesh.triangles = ix;
                }
                else
                {
                    // Only the display mesh has reverse faces for open sheets.
                    // Keep each authored triangle once in the physics mesh.
                    if (p.frontCounts != null && (p.name.StartsWith("wheel_") || p.name.StartsWith("track_") ||
                        p.name.StartsWith("ex_armor_") || p.name.StartsWith("ex_era_")))
                    {
                        if (p.frontCounts.Length != slots)
                            throw new InvalidDataException("Invalid front-face table");
                        for (int k = 0; k < slots; k++)
                            if (p.frontCounts[k] < 0 || p.frontCounts[k] % 3 != 0 || p.frontCounts[k] > submeshes[k].Length)
                                throw new InvalidDataException("Invalid front-face count for " + p.name);
                        if (submeshes.Where((ix, k) => ix.Length != p.frontCounts[k]).Any())
                        {
                            int last = submeshes.SelectMany((ix, k) => ix.Take(p.frontCounts[k])).Max();
                            var query = new Mesh { name = p.file + " surface", indexFormat = mesh.indexFormat };
                            query.vertices = vertices.Take(last + 1).ToArray();
                            query.triangles = submeshes.SelectMany((ix, k) => ix.Take(p.frontCounts[k])).ToArray();
                            query.RecalculateBounds();
                            collisionMeshes.Add(p.file, query);
                        }
                    }
                    mesh.RecalculateTangents();

                }
                mesh.RecalculateBounds();
                meshes.Add(p.file, mesh);
                return mesh;
            }
        }
        public GameObject CreateExterior(Material native, int layer, out ExteriorRig rig)
        {
            var model = manifest.models.Single(m => m.role == "exterior");
            var root = new GameObject(variant.Key + "_Exterior") { layer = layer };
            root.SetActive(false);
            try
            {
                rig = new ExteriorRig(root.transform, variant, manifest.bones);
                foreach (var part in model.parts)
                {
                    if (!rig.Includes(part.kit))
                        continue;
                    var go = new GameObject(part.name) { layer = layer };
                    rig.Attach(go.transform, part.bone, V(part.pivot));
                    var mesh = LoadMesh(part, false, rig);
                    if (collisionMeshes.TryGetValue(part.file, out var query))
                        rig.surface[part.name] = query;
                    Renderer renderer;
                    if (MantletCanvas.IsCover(variant, part.name))
                        renderer = MantletCanvas.Attach(go, mesh, rig, V(part.pivot));
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        renderer = go.AddComponent<MeshRenderer>();
                    }
                    renderer.sharedMaterials = part.materials.Select(m => LoadMaterial(m, native)).ToArray();
                }
                var view = root.AddComponent<CompositeView>();
                try
                {
                    view.Initialize(manifest.models.Single(m => m.role == "composite"),
                    manifest.models.Single(m => m.role == "interior"), manifest.models.Single(m => m.role == variant.Reactive), rig, p => LoadMesh(p, true), collisionMeshes);
                }
                catch { UnityEngine.Object.Destroy(view); throw; }
                root.SetActive(true);
                return root;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
        }
    }
}
