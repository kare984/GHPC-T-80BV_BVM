using GHPC;
using GHPC.Weapons;
using UnityEngine;

namespace Kare.BV
{
    internal static partial class SosnaHud
    {
        // All measurements on the castings are in millimetres, from top left.
        static readonly Color Letter = new Color(.89f, .88f, .795f);
        static readonly Color Go = new Color(.20f, 1, .38f);
        static readonly Color Busy = new Color(1, .62f, .075f);
        static readonly Color Stop = new Color(1, .14f, .065f);

        static Texture2D Plate(string name)
        {
            if (textures.TryGetValue(name, out var texture) && texture != null)
                return texture;
            using (var stream = typeof(SosnaHud).Assembly.GetManifestResourceStream(name + ".png"))
            using (var reader = new System.IO.BinaryReader(stream))
            {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                texture.name = name;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Trilinear;
                texture.mipMapBias = -.45f;
                texture.LoadImage(reader.ReadBytes((int)stream.Length), true);
                textures[name] = texture;
                return texture;
            }
        }

        static Texture2D lit;
        static Texture2D Lens()
        {
            if (lit != null)
                return lit;
            const int n = 96;
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float x = (i % n + .5f - n * .5f) / 29, y = (i / n + .5f - n * .5f) / 29;
                float d = Mathf.Sqrt(x * x + y * y);
                float highlight = Mathf.Exp(-((x + .24f) * (x + .24f) + (y - .42f) * (y - .42f)) * 24);
                float c = Mathf.Clamp01(1.16f - .49f * d * d + highlight * .5f);
                float a = Mathf.Clamp01((1.04f - d) * 10) * .82f + Mathf.Clamp01((1.65f - d) / .82f) * .18f;
                px[i] = new Color(c, c, c, a);
            }
            lit = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "StationLamp", wrapMode = TextureWrapMode.Clamp };
            lit.SetPixels32(px);
            lit.Apply(true, true);
            return lit;
        }

        struct Face
        {
            readonly Rect box;
            readonly float k;
            readonly string lang;
            public Face(Rect box, string lang, string texture, float width = 100)
            {
                this.box = box;
                this.lang = lang;
                k = box.width / width;
                Ink = Color.white;
                Draw(box, Plate(texture));
            }
            public string T(string ru, string en, string zh) => lang == "EN" ? en : lang == "ZH" ? zh : ru;
            Rect AtDial(float x, float y, float w, float h)
            {
                return new Rect(box.x + (x - w * .5f) * k, box.y + (y - h * .5f) * k, w * k, h * k);
            }
            public void Mark(float x, float y, float size, string value, Color? ink = null)
            {
                int pt = Mathf.Max(9, Mathf.RoundToInt(k * size));
                Preview.Add(new DrawItem { Rect = AtDial(x, y, 35, 1.6f * size), Station = true,
                    FontSize = pt, Text = value, Color = ink ?? Letter });
            }
            public void Light(float x, float y, float r, Color color)
            {
                Ink = color;
                Draw(AtDial(x, y, 3 * r, 3 * r), Lens());
                Ink = Color.white;
            }
            public void Needle(float angle)
            {
                Rotated(AtDial(50, 60, 100, 100), Plate("StationNeedle"), angle);
            }
        }

        // Keep an air gap between each instrument and the entire outer bezel,
        // including the bolts. On wide monitors keep them close to the glass.
        static Rect RackFace(float margin, bool left)
        {
            float gap = Mathf.Max(5, Height * .012f);
            float w = Mathf.Floor(Mathf.Min(Height * .223f, margin - 2 * gap));
            float x = Mathf.Floor(margin - w - Mathf.Min((margin - w) * .5f, .035f * Height));
            return new Rect(left ? x : Width - x - w, Mathf.Round(Height * .895f - w * 1.68f), w, w * 1.68f);
        }

        static void Selector(Rect rack, string lang, int state)
        {
            if (rack.width <= 0)
                return;
            float height = rack.width * .4f;
            var f = new Face(new Rect(rack.x, rack.y - height - .012f * Height, rack.width, height), lang, "StationSelector");
            f.Mark(26, 29, 9f, f.T("ОБЗОР", "OBS", "观察"));
            f.Mark(74, 29, 9f, state == 3 ? f.T("НСВТ", "NSVT", "机枪") : state == 2 ? f.T("БЛОК", "HOLD", "闭锁") : f.T("ДУБЛ", "CTRL", "接管"));
            if (state != 1 && state != 3) f.Light(26, 13, 5.2f, Busy);
            if (state != 0) f.Light(74, 13, 5.2f, state == 1 || state == 3 ? Go : Stop);
        }

        enum Chamber { Ready, Loading, Empty, Hold, Fault, Unknown }
        static Chamber ReadChamber(WeaponSystem weapon, out string round)
        {
            round = "—";
            if (!weapon || !weapon.Feed)
                return Chamber.Unknown;
            var feed = weapon.Feed;
            var current = feed.AmmoTypeInBreech;
            if (current != null)
            {
                string id = current.Name;
                if (current.Caliber < 20)
                    round = current.Caliber < 10 ? "7.62" : "12.7";
                else if (!string.IsNullOrEmpty(id))
                    round = Designation(id);
            }
            if (feed.Damaged)
                return Chamber.Fault;
            if (feed.Reloading || feed.Cycling)
                return Chamber.Loading;
            if (current == null)
                return Chamber.Empty;
            return weapon.FCS && weapon.AbleToFire ? Chamber.Ready : Chamber.Hold;
        }

        static string lastId, shortId;
        static string Designation(string id)
        {
            if (lastId != id)
            {
                int n = id.IndexOf(' ');
                shortId = n > 0 ? id.Substring(0, n) : id;
                if (shortId.Length > 10)
                    shortId = shortId.Substring(0, 10);
                lastId = id;
            }
            return shortId;
        }

        static string Selection(Face f, WeaponSystem weapon)
        {
            var ammo = weapon?.Feed?.AmmoTypeInBreech ?? weapon?.CurrentAmmoType;
            if (ammo == null)
                return "—";
            if (ammo.Caliber < 20)
                return f.T("ПУЛ", "MG", "机 枪");
            switch (AmmoIndex(ammo))
            {
                case 0: return f.T("БПС", "AP", "穿 甲");
                case 1: return f.T("КС", "HEAT", "破 甲");
                case 2: return f.T("ОФС", "HE", "榴 弹");
                case 3: return f.T("УР", "ATGM", "导 弹");
                default: return "—";
            }
        }

        static string StateText(Face f, Chamber s, string round)
        {
            switch (s)
            {
                case Chamber.Loading: return f.T("ЗАРЯД", "LOAD", "装填中");
                case Chamber.Hold: return f.T("БЛОК", "HOLD", "闭锁");
                case Chamber.Fault: return f.T("ОТКАЗ", "FAULT", "故障");
                case Chamber.Empty: return f.T("ПУСТО", "EMPTY", "空膛");
                default: return round;
            }
        }

        static void LoadAndBearing(Rect r, string lang, bool panel, bool dial, string dialLang,
            Transform hull, Transform turret, WeaponSystem weapon)
        {
            if (r.width <= 0)
                return;
            if (dial && hull && turret)
            {
                var a = new Face(new Rect(r.x, r.y, r.width, r.width * 1.08f), dialLang, "StationAz");
                a.Mark(50, 9.2f, 8.7f, a.T("БАШНЯ", "TURRET", "炮 塔 方 位"));
                a.Needle(Azimuth(hull, turret.forward));
            }
            if (!panel)
                return;
            var b = new Face(new Rect(r.x, r.y + r.width * 1.08f, r.width, .6f * r.width), lang, "StationLoad");
            var s = ReadChamber(weapon, out var round);
            string id = StateText(b, s, round);
            b.Mark(50, 15, id.Length > 8 ? 9 : 10.8f, id, new Color(.96f, .825f, .54f));
            b.Mark(20, 47, 8.35f, b.T("ГОТ", "RDY", "就绪"));
            b.Mark(50, 47, 8.35f, b.T("ЗАР", "LOAD", "装填"));
            b.Mark(80, 47, 8.35f, b.T("СТОП", "STOP", "禁射"));
            if (s == Chamber.Ready) b.Light(20, 34, 4.29f, Go);
            else if (s == Chamber.Loading) b.Light(50, 34, 4.29f, Busy);
            else if (s != Chamber.Unknown) b.Light(80, 34, 4.29f, Stop);
        }
        static Texture2D shade;
        static Texture2D EdgeShade()
        {
            if (shade != null)
                return shade;
            var row = new Color32[128];
            for (int i = 0; i < row.Length; i++)
            {
                float x = Mathf.Clamp01((Mathf.Abs(i - 63.5f) - 36) / 26);
                row[i] = new Color32(0, 0, 0, (byte)(255 * x * x * (3 - 2*x)));
            }
            shade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { name = "Scale reveal", wrapMode = TextureWrapMode.Clamp };
            shade.SetPixels32(row);
            shade.Apply(false, true);
            return shade;
        }

        static float PocketScale()
        {
            float h = Height;
            // Narrow monitors use a single bank under the casting. The glass
            // stays centred, including when the azimuth dial is disabled.
            if (Width - (288f / 202f) * h < .329f * h)
                h *= .906f;
            return Mathf.Min(Width / 288f, h / 202f);
        }

        static void ServicePanel(string lang, float margin, bool night, bool rangeValid, bool stabs, float speed,
            Transform hull, Transform turret, WeaponSystem weapon, int selector, bool remote)
        {
            bool panel = remote ? Settings.RemotePanel : Settings.PanelEnabled;
            bool dial = remote ? Settings.RemoteDial : Settings.DialEnabled;
            if (remote ? GuardBank : Width - (288f / 202f) * Height < .329f * Height)
            {
                float unit = Mathf.Min(.94f * Height / 460f, Width * .95f / 564f);
                float w = 460 * unit;
                float left = (Width - 564 * unit) * .5f;
                float y = .9765f * Height - 10 * unit;
                var sw = new Face(new Rect(panel || dial ? left + 464 * unit : (Width - 100 * unit) * .5f,
                    y, 100 * unit, 20 * unit), lang, "StationDispatch");
                var color = selector == 1 || selector == 3 ? Go : selector == 2 ? Stop : Busy;
                sw.Light(15, 10, 4.2f, color);
                sw.Mark(55, 10, 9.25f, selector == 3 ? sw.T("НСВТ", "NSVT", "机 枪") : selector == 1 ? sw.T("ДУБЛ", "CTRL", "接 管") :
                    selector == 2 ? sw.T("БЛОК", "HOLD", "闭 锁") : sw.T("ОБЗОР", "OBS", "观 察"),
                    new Color(.96f, .825f, .54f));
                if (!panel && !dial)
                    return;
                var c = new Face(new Rect(left, y, w, 20 * unit), lang, "StationStrip", 460);
                if (panel)
                {
                    var state = ReadChamber(weapon, out var id);
                    c.Mark(53, 10, 9.15f, state == Chamber.Ready ? Selection(c, weapon) : StateText(c, state, id),
                        new Color(1f, .782f, .395f));
                    c.Mark(148, 10, 9.3f, c.T("ГОТОВ", "READY", "就 绪"));
                    c.Mark(232, 10, 9.3f, c.T("ЗАРЯД", "LOAD", "装 填"));
                    if (state == Chamber.Ready) c.Light(109, 10, 4.1f, Go);
                    else if (state == Chamber.Loading) c.Light(194, 10, 4.1f, Busy);
                    else if (state != Chamber.Unknown) c.Light(109, 10, 4.1f, Stop);
                    if (stabs) c.Light(282, 10, 4.1f, Go);
                    c.Mark(324, 10, 9.3f, c.T("ССУ", "STAB", "稳 定 器"));
                }
                if (dial && hull && turret)
                {
                    var drum = Plate("StationDrum");
                    if (drum.wrapModeU != TextureWrapMode.Repeat)
                        drum.wrapModeU = TextureWrapMode.Repeat;
                    float bearing = Mathf.Repeat(Azimuth(hull, turret.forward), 360f) / 360f;
                    float k = w / 460f;
                    Ink = Color.white;
                    var track = new Rect(left + 373 * k, .9765f * Height - 6*k, 72*k, 12*k);
                    DrawUv(track, drum,
                        new Rect(bearing + (3f - 36f) / 432f, 0, 72f / 432f, 1f));
                    Draw(track, EdgeShade());
                }
                return;
            }
            Selector(RackFace(margin, true), lang, selector);
            LoadAndBearing(RackFace(margin, true), lang, panel, dial, lang, hull, turret, weapon);
            if (!panel)
                return;
            var r = RackFace(margin, false);
            var a = new Face(new Rect(r.x, r.y, r.width, r.width * 1.08f), lang, "StationSpeed");
            a.Mark(50, 9.2f, 8.7f, a.T("СКОРОСТЬ", "SPEED", "车 速"));
            a.Needle(-134f + 268f * Mathf.Clamp01(Mathf.Abs(speed) / 80f));
            var b = new Face(new Rect(r.x, r.y + r.width * 1.08f, r.width, .6f * r.width), lang, "StationSignals");
            b.Mark(50, 11, 8.7f, b.T("КОНТРОЛЬ", "SYSTEMS", "系 统 状 态"));
            b.Mark(20, 47, 8.35f, b.T("ССУ", "STAB", "稳定"));
            b.Mark(50, 47, 8.35f, b.T("ДАЛ", "LRF", "测距"));
            b.Mark(80, 47, 8.35f, remote ? b.T("ТПВ", "IR", "热像") : b.T("НОЧ", "NV", "夜视"));
            if (stabs) b.Light(20, 30, 5.9f, Go);
            if (rangeValid) b.Light(50, 30, 5.9f, Go);
            if (night) b.Light(80, 30, 5.9f, Busy);
        }
    }
}
