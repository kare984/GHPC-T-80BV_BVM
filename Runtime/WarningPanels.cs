using UnityEngine;

namespace Kare.BV
{
    // Cast faceplates have separate side-rack and shallow bench versions.
    internal static partial class SosnaHud
    {
        static bool GuardBank => Width < Height * 1.56f;
        static float GuardScale => GuardBank ? Mathf.Min(Height * .79f / 202, Width / 288f)
            : Mathf.Min(Height / 202f, (Width - Height * .346f) / 288f);

        static Rect AlarmBox(bool commander, bool left)
        {
            if (!commander)
                return Bay(left ? -406 : 250, 156);
            if (GuardBank)
            {
                float width = Mathf.Min(.18f * Height, .158f * Width);
                float height = width * 82 / 156;
                float gap = Height * .008f;
                return new Rect(Width * .5f + (left ? -gap - width : gap), .0525f * Height - height / 2, width, height);
            }

            float margin = (Width - GuardScale * 288) * .5f;
            var r = RackFace(margin, left);
            // Both panels align above the taller, selector-equipped side.
            float h = 1.58f * r.width;
            r.y -= r.width * .40f + .024f * Height + h;
            r.height = h;
            return r;
        }

        internal static void WarningPanels(RemoteArena arena, LaserWarning laser, bool commander)
        {
            if (Preview == null)
                return;
            var old = Ink;
            bool bank = !commander || GuardBank;
            string lang = commander ? Settings.RemoteWindowLanguage : Settings.RemoteLanguage;
            if (arena && RemotePreferences.InstrumentEnabled("Arena Panel Enabled"))
                MagazineFace(AlarmBox(commander, true), bank, arena, RemotePreferences.Language("Arena Panel Language", lang));
            if (laser && RemotePreferences.InstrumentEnabled("Laser Warning Enabled"))
                ReceiverFace(AlarmBox(commander, false), bank, laser, RemotePreferences.Language("Laser Warning Language", lang));
            Ink = old;
        }

        static readonly string[] Wheel = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        static readonly Color Present = new Color(.43f, .82f, .37f, .94f);

        static void MagazineFace(Rect box, bool bank, RemoteArena unit, string lang)
        {
            var f = new Face(box, lang, bank ? "StationSectorBank" : "StationSectorRack", bank ? 156 : 100);
            int mask = unit.MagazineMask(), count = 0;
            bool on = ArenaSettings.Current.enabled;
            bool fault = unit.Fault;
            float cx = bank ? 116 : 50;
            float cy = bank ? 30 : 29;
            float ly = bank ? 52.5f : 138.5f;
            f.Mark(cx, 9.3f, 8.6f, f.T("АРЕНА-М", "ARENA-M", "竞技场 M"));
            int fired = unit.Recent();
            float ox = bank ? 40 : 50;
            float oy = bank ? 41 : 87;
            float scale = bank ? 1.10f : 1.36f;
            for (int sector = 0; sector < unit.Sectors.Length; ++sector)
            {
                var group = unit.Sectors[sector];
                if (group.Count == 0) continue;
                float axis = sector * Mathf.PI * .25f;
                int left = 0;
                bool alert = false;
                for (int j = 0; j < group.Count; j++)
                {
                    int bit = 1 << group[j];
                    bool loaded = (mask & bit) != 0;
                    bool recent = (fired & bit) != 0;
                    if (loaded) left++;
                    alert |= recent;
                    if (!on || fault || !(loaded || recent)) continue;

                    // Two arcs per sector, reading clockwise from the outer arc.
                    float radius = j < 3 ? 25.17f : 19.66f;
                    radius *= scale;
                    float offset = group.Count == 1 ? 0 : j < 3 ? (j - 1) * 13 :
                        (j - (group.Count == 5 ? 3.5f : 4)) * 14;
                    float a = axis + offset * Mathf.Deg2Rad;
                    f.Light(ox + radius * Mathf.Sin(a), oy - radius * Mathf.Cos(a), 1.7f * scale, recent ? Busy : Present);
                }
                count += left;
                if (on && !fault)
                    f.Mark(ox + 13.17f * scale * Mathf.Sin(axis), oy - 13.17f * scale * Mathf.Cos(axis), 7.85f * scale,
                        Wheel[left], alert ? Busy : left == 0 ? Stop : Letter);
            }
            var wheelInk = count == 0 ? new Color(.98f, .48f, .26f) : Letter;
            f.Mark(cx - 8.15f, cy, 18.7f, Wheel[count / 10], wheelInk);
            f.Mark(cx + 8.15f, cy, 18.7f, Wheel[count % 10], wheelInk);
            f.Mark(cx - 22, ly + 11.8f, 8.1f, f.T("ВКЛ", "ON", "工作"));
            f.Mark(cx, ly + 11.8f, 8.1f, f.T("ПУСК", "FIRE", "发射"));
            f.Mark(cx + 22, ly + 11.8f, 8.1f, f.T("ОТК", "ERR", "故障"));
            if (!on) return;
            if (!fault && count > 0) f.Light(cx - 22, ly, 4.2f, Go);
            if (fired != 0) f.Light(cx, ly, 4.2f, Busy);
            if (fault || count == 0) f.Light(cx + 22, ly, 4.2f, Stop);
        }

        static void ReceiverFace(Rect box, bool bank, LaserWarning receiver, string lang)
        {
            var f = new Face(box, lang, bank ? "StationPrismBank" : "StationPrismRack", bank ? 156 : 100);
            float x = bank ? 39 : 50;
            float y = bank ? 41 : 61;
            float scale = bank ? 1.08f : 1.34f;
            float cx = bank ? 112 : 50;
            float ly = bank ? 51 : 137.5f;
            f.Mark(cx, bank ? 13.5f : 9.45f, 9.3f, f.T("ЛАЗЕР", "LASER", "激光告警"));
            bool failed = !receiver.Owner || receiver.Owner.Neutralized;
            int mask = failed ? 0 : receiver.ActiveMask(Time.time);
            for (int i = 0; i < 8; ++i)
            {
                if ((mask & (1 << i)) == 0) continue;
                float a = i * Mathf.PI * .25f;
                f.Light(x + Mathf.Sin(a) * 19.5f * scale, y - Mathf.Cos(a) * 19.5f * scale, 4.38f * scale, Stop);
            }
            if (mask != 0)
            {
                float k = box.width / (bank ? 156 : 100);
                float cy = bank ? 31 : 117;
                Ink = new Color(1, .125f, .03f, .67f);
                Draw(new Rect(box.x + (cx - 24) * k, box.y + (cy - 4.46f) * k, 48 * k, 8.92f * k), Texture2D.whiteTexture);
                Ink = Color.white;
                f.Mark(cx, cy, 7.9f, f.T("СИГНАЛ", "ALERT", "照 射"));
            }
            f.Mark(cx - 24, ly + 11.5f, 8.2f, f.T("ВКЛ", "PWR", "电源"));
            f.Mark(cx, ly + 11.5f, 8.2f, f.T("МН", "2+", "多源"));
            f.Mark(cx + 24, ly + 11.5f, 8.2f, f.T("ОТК", "ERR", "故障"));
            f.Light(failed ? cx + 24 : cx - 24, ly, 4.38f, failed ? Stop : Go);
            if (!failed && mask != 0 && receiver.SourceCount(Time.time) > 1)
                f.Light(cx, ly, 4.38f, Busy);
        }

        internal static void ExternalWarning(LaserWarning receiver)
        {
            float w = .266f * Height;
            var r = new Rect(Width - w - .017f * Height, .738f * Height, w, 82 * w / 156);
            ReceiverFace(r, true, receiver, RemotePreferences.Language("Laser Warning Language", Settings.RemoteLanguage));
        }
    }
}
