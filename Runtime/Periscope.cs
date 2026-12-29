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

        internal static void RemoteCross(bool thermal, bool bright, bool gun)
        {
            var old = Ink;
            float k = Mathf.Max(1f, Height / 900f);
            float x = Width * .5f, y = Height * .5f;
            Ink = bright ? new Color(1f, .39f, .18f) : thermal ? Color.white : new Color(.03f, .03f, .03f);
            float r = gun ? 17 : 11;
            for (int side = -1; side <= 1; side += 2)
            {
                Draw(new Rect(x + (side < 0 ? -r-4 : 4)*k, y-.75f*k, r*k, 1.5f*k), Texture2D.whiteTexture);
                for (int i = 1; i <= (gun ? 3 : 1); i++)
                    Draw(new Rect(x + (side*27*i-.75f)*k, y - (i == 1 ? 5 : 3)*k, 1.5f*k,
                        (i == 1 ? 10 : 6)*k), Texture2D.whiteTexture);
            }
            Draw(new Rect(x-.75f*k, y+4*k, 1.5f*k, r*k), Texture2D.whiteTexture);
            if (gun)
                Draw(new Rect(x-.75f*k, y-20*k, 1.5f*k, 16*k), Texture2D.whiteTexture);
            Ink = old;
        }

        internal static void Periscope(string lang, bool night, float range, bool valid, bool stabs, float speed,
            Transform hull, Transform turret, WeaponSystem weapon, int selector, bool remote = false)
        {
            float k = remote ? GuardScale : PocketScale();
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
            if (remote ? Settings.RemotePanel : Settings.PanelEnabled)
            {
                string word = lang == "ZH" ? (night ? "车长  夜视" : "车长  日光") :
                    lang == "EN" ? (night ? "CDR  NV" : "CDR  DAY") : (night ? "КОМ  НОЧЬ" : "КОМ  ДЕНЬ");
                if (remote && night)
                    word = lang == "ZH" ? "车长  热像" : lang == "EN" ? "CDR  IR" : "КОМ  ТПВ";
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
                if (remote && selector == 3 && weapon && weapon.Feed)
                {
                    var rounds = At(v, .589f, .899f, .187f, .059f);
                    Ink = new Color(.022f, .025f, .021f, .88f);
                    Draw(rounds, Texture2D.whiteTexture);
                    Ink = Color.white;
                    Preview.Add(new DrawItem { Text = "12.7   " + weapon.Feed.CurrentClipRemainingCount.ToString("00"),
                        Rect = rounds, Color = text, FontSize = size, Station = true });
                }
                Preview.Add(new DrawItem { Text = meters, Rect = readout, Color = text, FontSize = size, Station = true });
            }
            ServicePanel(lang, v.x - 17*k, night, valid && range > 0, stabs, speed, hull, turret, weapon, selector, remote);
            Ink = old;
        }
    }
}
