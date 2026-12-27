using System;
using System.IO;
using System.Collections.Generic;
using GHPC;
using GHPC.Weapons;
using MelonLoader.Utils;
using UnityEngine;

namespace Kare.BV
{
    internal static partial class SosnaHud
    {
        internal struct DrawItem
        {
            internal Rect Rect, UV;
            internal Texture Texture;
            internal Color Color;
            internal string Text;
            internal bool Station;
            internal int FontSize;
            internal float Angle;
        }

        // The preview captures these same drawing operations into a camera canvas.
        internal static List<DrawItem> Preview;
        internal static int PreviewWidth = 1920, PreviewHeight = 1080;
        static Color previewInk = Color.white;
        static int Width => Preview == null ? Screen.width : PreviewWidth;
        static int Height => Preview == null ? Screen.height : PreviewHeight;

        static Color Ink
        {
            get => Preview == null ? GUI.color : previewInk;
            set
            {
                if (Preview == null)
                    GUI.color = value;
                else
                    previewInk = value;
            }
        }

        static void Draw(Rect r, Texture t)
        {
            DrawUv(r, t, new Rect(0, 0, 1, 1));
        }

        static void DrawUv(Rect r, Texture t, Rect uv)
        {
            if (t == null || r.width <= 0 || r.height <= 0)
                return;
            if (Preview == null)
                GUI.DrawTextureWithTexCoords(r, t, uv);
            else
                Preview.Add(new DrawItem { Rect = r, UV = uv, Texture = t, Color = Ink });
        }

        static void Rotated(Rect r, Texture t, float angle)
        {
            if (Preview == null)
            {
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(angle, r.center);
                Draw(r, t);
                GUI.matrix = m;
            }
            else
                Preview.Add(new DrawItem { Rect = r, UV = new Rect(0, 0, 1, 1), Texture = t, Color = Ink, Angle = angle });
        }

        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> missing = new HashSet<string>();
        internal static string AssetDirectory;
        internal static string DirectoryPath => AssetDirectory ?? Path.Combine(MelonEnvironment.GameRootDirectory, "Mods", "T80BVM", "Instruments");

        internal static string Language(string value)
        {
            value = (value ?? "").Trim().ToUpperInvariant();
            return value == "RU" || value == "RUSSIAN" || value == "РУССКИЙ" ? "RU" : value == "EN" || value == "ENGLISH" ? "EN" : "ZH";
        }

        internal static string Tint(bool thermal)
        {
            return thermal ? (Shader.GetGlobalInt("_FLIR_Polarity") == 0 ? "Black" : "White") : "Amber";
        }

        internal static Texture2D Texture(string name)
        {
            if (textures.TryGetValue(name, out var texture))
                return texture;
            if (missing.Contains(name))
                return null;
            var path = Path.Combine(DirectoryPath, name + ".png");
            if (!File.Exists(path))
            {
                missing.Add(name);
                MelonLoader.MelonLogger.Msg("[BVM_INSTRUMENTS] missing asset " + name);
                return null;
            }

            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!texture.LoadImage(File.ReadAllBytes(path), true))
            {
                UnityEngine.Object.Destroy(texture);
                missing.Add(name);
                return null;
            }

            textures.Add(name, texture);
            return texture;
        }

        static Rect At(Rect c, float x, float y, float w, float h)
        {
            return new Rect(c.x + x * c.width, c.y + y * c.height, w * c.width, h * c.height);
        }

        internal static float Azimuth(Transform hull, Vector3 gunDirection)
        {
            return Vector3.SignedAngle(Vector3.ProjectOnPlane(hull.forward, hull.up), Vector3.ProjectOnPlane(gunDirection, hull.up), hull.up);
        }

        internal static int AmmoIndex(AmmoType ammo)
        {
            if (ammo == null)
                return -1;
            return ammo.ShortName == AmmoType.AmmoShortName.Sabot ? 0 : ammo.ShortName == AmmoType.AmmoShortName.Heat ? 1 : ammo.ShortName == AmmoType.AmmoShortName.He ? 2 : ammo.ShortName == AmmoType.AmmoShortName.Missile ? 3 : -1;
        }

        internal static void DrawOriginalReticle(Texture texture, Color? tint = null)
        {
            var old = Ink;
            Ink = tint ?? Color.white;
            Draw(new Rect(0, 0, Width, Height), texture);
            Ink = old;
        }

        internal static void DrawCandidate(Rect r, string tint)
        {
            var corner = Texture("SosnaU_BoxCorner_" + tint + "_96x96");
            if (corner == null)
                return;
            float size = Mathf.Min(Mathf.Min(r.width, r.height) * .4f, Mathf.Clamp(Mathf.Min(r.width, r.height) * .24f, 8, 32 * Height / 1080f));
            var old = Ink;
            Ink = Color.white;
            for (int i = 0; i < 4; i++)
            {
                bool right = (i & 1) != 0, bottom = (i & 2) != 0;
                DrawUv(new Rect(right ? r.xMax - size : r.x, bottom ? r.yMax - size : r.y, size, size), corner, new Rect(right ? 1 : 0, bottom ? 1 : 0, right ? -1 : 1, bottom ? -1 : 1));
            }

            Ink = old;
        }
    }
}
