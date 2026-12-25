using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;

namespace Kare.BV
{
    // A plan exists only to seed a new vehicle. The game owns all later inventory.
    internal sealed class MagazinePlan
    {
        internal const int Capacity = 38, ReadyCapacity = 28;
        internal static readonly string[][] Families ={
            new[]{"3BM42","3BM32","3BM26","3BM22"},
            new[]{"3BK18M","3BK21B","3BK25","3BK29"},
            new[]{"3OF26"},
            new[]{"9M112M","9M112"}
        };
        internal static readonly string[] Names = { "APFSDS", "HEAT", "HE", "ATGM" };
        internal static readonly int[] DefaultCounts = { 18, 8, 8, 4 };
        internal static readonly string[] All = Families.SelectMany(f => f).ToArray();
        internal static readonly int[] Sizes = { 28, 10 };
        internal static readonly string[] Racks = { "Carousel_Assembly(Rotates)", "WET RACK" };
        internal readonly string[] Types;
        internal readonly int[] Counts;
        internal readonly int[][] Layout;
        internal readonly bool Fallback;
        internal int Total => Counts.Sum();

        internal sealed class Settings
        {
            internal string Mode = "preset";
            internal string[] Selected = Families.Select(a => a[0]).ToArray();
            internal int[] Custom = All.Select(id => { int i = Array.FindIndex(Families, f => f[0] == id); return i < 0 ? 0 : DefaultCounts[i]; }).ToArray();
        }
        static MelonPreferences_Entry<string> mode;
        static readonly MelonPreferences_Entry<string>[] selections = new MelonPreferences_Entry<string>[Names.Length];
        static readonly MelonPreferences_Entry<int>[] counts = new MelonPreferences_Entry<int>[All.Length];
        internal static void Register(MelonPreferences_Category category)
        {
            var defaults = new Settings();
            mode = category.CreateEntry("Ammo Mode", defaults.Mode, description: "T-80BV 配弹。preset 使用预设，custom 自由配弹。最多 38 发，含膛内 1 发。新生成载具生效。");
            var label = new[] { "穿甲弹", "破甲弹", "高爆弹", "炮射导弹" };
            for (int i = 0; i < Names.Length; i++)
                selections[i] = category.CreateEntry("Preset " + Names[i], defaults.Selected[i],
                description: "预设" + label[i] + " " + DefaultCounts[i] + " 发。可选 " + string.Join("、", Families[i]) + "。");
            for (int i = 0; i < All.Length; i++)
                counts[i] = category.CreateEntry("Custom " + All[i], defaults.Custom[i], description: "custom 模式下的 " + All[i] + " 发数。填非负整数，全部弹种合计 1 到 38 发。");
        }
        internal static Settings Read() => new Settings { Mode = mode.Value, Selected = selections.Select(x => x.Value).ToArray(), Custom = counts.Select(x => x.Value).ToArray() };
        internal static string Normalize(string text) => (text ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
        internal MagazinePlan(Settings cfg)
        {
            var preset = new string[Names.Length];
            for (int i = 0; i < preset.Length; i++)
            {
                var id = Normalize(cfg.Selected[i]);
                preset[i] = Families[i].Contains(id) ? id : Families[i][0];
                if (id != preset[i])
                    Fallback = true;
            }
            var custom = Normalize(cfg.Mode) == "CUSTOM";
            if (custom && (cfg.Custom.All(n => n == 0) || cfg.Custom.Any(n => n < 0) || cfg.Custom.Sum(n => (long)n) > Capacity))
            {
                Fallback = true;
                custom = false;
            }
            if (!custom && Normalize(cfg.Mode) != "PRESET")
                Fallback = true;
            if (custom)
            {
                // Keep a representative of each selected family on the first hotkeys.
                var chosen = All.Where((id, i) => cfg.Custom[i] > 0).ToList();
                var quick = Families.Select(f => f.FirstOrDefault(chosen.Contains)).Where(x => x != null);
                Types = quick.Concat(chosen).Distinct().DefaultIfEmpty(preset[0]).ToArray();
                Counts = Types.Select(id => cfg.Custom[Array.IndexOf(All, id)]).ToArray();
            }
            else
            {
                Types = preset;
                Counts = (int[])DefaultCounts.Clone();
            }
            int cap = Math.Min(ReadyCapacity, Total);
            var ready = Counts.Select(n => n > 0 ? 1 : 0).ToArray();
            while (ready.Sum() < cap)
            {
                int pick = Enumerable.Range(0, Types.Length).Where(i => ready[i] < Counts[i])
                    .OrderByDescending(i => Counts[i] * cap - ready[i] * Total).First();
                ready[pick]++;
            }
            var reserve = Counts.Select((n, i) => n - ready[i]).ToArray();
            Layout = new int[Sizes.Length][];
            Layout[0] = Weave(ready).ToArray();
            var remaining = new Queue<int>(Weave(reserve));
            for (int r = 1; r < Sizes.Length; r++)
                Layout[r] = Enumerable.Range(0, Math.Min(Sizes[r], remaining.Count)).Select(i => remaining.Dequeue()).ToArray();
            if (remaining.Count != 0)
                throw new InvalidOperationException("BV reserve overflow");
        }
        static IEnumerable<int> Weave(int[] counts)
        {
            while (counts.Any(n => n > 0))
                for (int i = 0; i < counts.Length; i++)
                    if (counts[i] > 0)
                    {
                        counts[i]--;
                        yield return i;
                    }
        }
    }
}
