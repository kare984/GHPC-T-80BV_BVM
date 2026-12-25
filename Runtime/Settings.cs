using System;
using System.Linq;
using MelonLoader;
using MelonLoader.Utils;
using System.IO;
using Tomlet;
namespace Kare.BV
{
    internal static class Settings
    {
        const string Name = "T80BV";
        static MelonPreferences_Category group;
        static MelonPreferences_Entry<int> chance, thermalHeight;
        internal static int ThermalHeight
        {
            get
            {
                int h = thermalHeight.Value;
                return h == 0 ? 0 : h < 90 || h > 4320 ? 180 : h;
            }
        }
        internal static int Chance => Math.Max(0, Math.Min(100, chance.Value));
        internal static void Register()
        {
            if (group != null)
                return;
            group = MelonPreferences.CreateCategory(Name);
            chance = group.CreateEntry("T80B to T80BV", 100, description: "原版 T-80B 任务替换百分比 0 至 100。设为 0 仍可独立生成，靶场保留原车。");
            thermalHeight = group.CreateEntry("ThermalHeight", 180, description: "炮手热成像垂直分辨率，宽度随屏幕比例调整。180 早期偏糊，360 较清楚，720 高清，0 使用屏幕原分辨率。可填 90 至 4320，超出范围回退 180。仅影响本车热像画面。");
            MagazinePlan.Register(group);
            try
            {
                string path = Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");
                var file = File.Exists(path) ? TomlParser.ParseFile(path) : Tomlet.Models.TomlDocument.CreateEmpty();
                if (!file.ContainsKey(Name) || group.Entries.Any(e => !file.GetSubTable(Name).ContainsKey(e.Identifier)))
                    group.SaveToFile(false);
            }
            catch (Exception ex) { MelonLogger.Warning("[T80BV] preferences " + ex.Message); }
        }
    }
}
