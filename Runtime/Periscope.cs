using UnityEngine;
using GHPC.Weapons;

namespace Kare.BV
{
    internal static partial class SosnaHud
    {
        static Texture2D surround;
        static Texture2D PeriscopeFrame()
        {
            if (surround != null)
                return surround;
            using (var stream = typeof(SosnaHud).Assembly.GetManifestResourceStream("Periscope.png"))
            using (var reader = new System.IO.BinaryReader(stream))
            {
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                image.name = "T-80BVM | cupola glass";
                image.wrapMode = TextureWrapMode.Clamp;
                image.filterMode = FilterMode.Trilinear;
                ImageConversion.LoadImage(image, reader.ReadBytes((int)stream.Length), true);
                return surround = image;
            }
        }

        internal static void Periscope(string lang, bool night, float range, bool valid, bool stabs, float speed,
            Transform hull, Transform turret, WeaponSystem weapon, int selector)
        {
            float k = PocketScale();
            float w = 254 * k, h = 168 * k;
            var v = new Rect((Width - w) * .5f, (Height - h) * .5f, w, h);
            var old = Ink;
            Ink = Color.black;
            Draw(new Rect(0, 0, v.x - 1, Height), Texture2D.whiteTexture);
            Draw(new Rect(v.xMax + 1, 0, Width - v.xMax - 1, Height), Texture2D.whiteTexture);
            Draw(new Rect(v.x - 1, 0, w + 2, v.y - 1), Texture2D.whiteTexture);
            Draw(new Rect(v.x - 1, v.yMax + 1, w + 2, Height - v.yMax - 1), Texture2D.whiteTexture);
            Ink = Color.white;
            Draw(new Rect(v.x - 17*k, v.y - 17*k, 288*k, 202*k), PeriscopeFrame());
            if (Settings.PanelEnabled)
            {
                string word = lang == "ZH" ? (night ? "车长  夜视" : "车长  日光") :
                    lang == "EN" ? (night ? "CDR  NV" : "CDR  DAY") : (night ? "КОМ  НОЧЬ" : "КОМ  ДЕНЬ");
                var plate = At(v, .059f, .899f, .188f, .059f);
                var readout = At(v, .793f, .899f, .148f, .059f);
                Ink = new Color(.022f, .025f, .021f, .88f);
                Draw(plate, Texture2D.whiteTexture);
                Draw(readout, Texture2D.whiteTexture);
                Color text = night ? new Color(.79f, .90f, .69f) : new Color(.92f, .91f, .82f);
                int size = Mathf.RoundToInt(plate.height * .55f);
                Preview.Add(new DrawItem { Text = word, Rect = plate, Color = text, FontSize = size, Station = true });
                string meters = (valid ? Mathf.RoundToInt(range).ToString("0000") : "----") +
                    (lang == "ZH" ? " 米" : lang == "EN" ? " m" : " м");
                Preview.Add(new DrawItem { Text = meters, Rect = readout, Color = text, FontSize = size, Station = true });
            }
            ServicePanel(lang, v.x - 17*k, night, valid && range > 0, stabs, speed, hull, turret, weapon, selector);
            Ink = old;
        }
    }
}
