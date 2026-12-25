using System.Collections.Generic;
using UnityEngine;

namespace Kare.BV
{
    // Independent convex lens with three shallow concentric flutes. Local +Z points out.
    internal static class ConvoyGlass
    {
        static Mesh glass;
        static readonly Texture2D[] diffusers = new Texture2D[3];
        static readonly Material[] materials = new Material[6];
        static readonly Color[] colors = {
            new Color(.86f,.073f,.021f), new Color(.005f,.62f,.235f),
            new Color(.89f,.52f,.015f)
        };

        // Share one fluted diffuser per colour across all vehicles.
        static Texture2D Diffuser(int tint)
        {
            const int n = 128;
            var core = tint == 1 ? new Color(.055f, .16f, .078f) : new Color(.105f, .225f, .064f);
            var map = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "BV GST diffuser " + tint,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (2 * x + 1f) / n - 1f, v = (2 * y + 1f) / n - 1f;
                    float q = u * u + v * v, r = Mathf.Sqrt(q);
                    float groove = Mathf.SmoothStep(0, 1, (r - .5f) * 10);
                    float rim = 1f - Mathf.SmoothStep(0, 1, (r - .81f) * 5.5f);
                    float glass = (.65f + .29f * Mathf.Exp(-q * 2.8f) + .14f * groove * Mathf.Cos(52 * r)) *
                        (.966f + .034f * Mathf.Cos(86 * u)) * (.22f + .78f * rim);
                    pixels[y * n + x] = colors[tint] * glass + core * Mathf.Exp(-q * 12f);
                }
            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        internal static Material Surface(int tint, bool on)
        {
            int index = 2 * tint + (on ? 1 : 0);
            var mat = materials[index];
            if (mat != null)
                return mat;
            var color = colors[tint];
            mat = new Material(Shader.Find("Standard")) { name = "BV marker " + index };
            mat.color = Color.Lerp(new Color(.022f, .019f, .017f), color, on ? .25f : .22f);
            mat.SetFloat("_Glossiness", on ? .46f : .61f);
            if (on)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", diffusers[tint] = Diffuser(tint));
                mat.SetColor("_EmissionColor", Color.white);
            }
            return materials[index] = mat;
        }

        internal static Mesh Lens()
        {
            if (glass != null)
                return glass;
            const int sides = 24;
            var vertices = new List<Vector3> { new Vector3(0, 0, .271f) };
            var faces = new List<int>();
            // Clear the projecting centre lens (6.8 mm on T-55, 9.3 mm on T-62)
            // and seat the fluted edge against the 37.5 mm lip.
            float[] r = { .102f, .21f, .263f, .311f, .333f, .356f, .375f, .402f, .425f, .45f, .47f, .49f, .5f };
            float[] z = { .253f, .21f, .146f, .085f, .082f, .059f, .076f, .058f, .033f, .046f, .036f, .016f, -.016f };
            for (int ring = 0; ring < r.Length; ring++)
            {
                int start = vertices.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * (2 * Mathf.PI / sides);
                    vertices.Add(new Vector3(r[ring] * Mathf.Cos(a), r[ring] * Mathf.Sin(a), z[ring]));
                    int x = start + j, y = start + (j + 1) % sides;
                    if (ring == 0)
                        faces.AddRange(new[] { 0, x, y });
                    else
                        faces.AddRange(new[] { x - sides, x, y, x - sides, y, y - sides });
                }
            }
            glass = new Mesh { name = "BV fluted glass", vertices = vertices.ToArray(), triangles = faces.ToArray() };
            var uv = new Vector2[vertices.Count];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(vertices[i].x + .5f, vertices[i].y + .5f);
            glass.uv = uv;
            glass.RecalculateNormals();
            return glass;
        }

        internal static void Release()
        {
            if (glass)
                Object.Destroy(glass);
            glass = null;
            for (int i = 0; i < diffusers.Length; i++)
            {
                if (diffusers[i])
                    Object.Destroy(diffusers[i]);
                diffusers[i] = null;
            }
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i])
                    Object.Destroy(materials[i]);
                materials[i] = null;
            }
        }
    }
}
