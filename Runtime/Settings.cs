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
        static MelonPreferences_Entry<int> chance, thermalHeight, modernChance;
        static MelonPreferences_Entry<bool> upgrade;
        static MelonPreferences_Entry<string> commanderKey, takeoverKey, language, panelLanguage;
        static MelonPreferences_Entry<bool> panelEnabled, dialEnabled;
        internal static bool PanelEnabled => panelEnabled.Value;
        internal static bool DialEnabled => dialEnabled.Value;
        internal static string PanelLanguage => SosnaHud.Language(panelLanguage.Value);
        internal static string CommanderLanguage => string.IsNullOrWhiteSpace(language.Value) ||
            string.Equals(language.Value.Trim(), "FCS", StringComparison.OrdinalIgnoreCase) ? PanelLanguage : SosnaHud.Language(language.Value);
        static MagazinePlan.Profile bvAmmo, bvmAmmo;
        internal static MagazinePlan.Profile Magazine(VehicleVariant model) => model.Modern ? bvmAmmo : bvAmmo;
        internal static bool Reinforced => upgrade.Value;
        internal static CommanderKeys.Pair CommanderBinding => CommanderKeys.Get(commanderKey.Value, takeoverKey.Value);
        internal static int BvmChance => Math.Max(0, Math.Min(100, modernChance.Value));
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
            bvAmmo = new MagazinePlan.Profile(group, VehicleVariant.BV);
            const string Modern = "T80BVM";
            var modern = MelonPreferences.CreateCategory(Modern);
            modernChance = modern.CreateEntry("T80B to T80BVM", 0, description: "以小队为单位替换原版 T-80B，0 至 100。两车合计超过 100 时按比例分配，均为 100 时整队等概率选其一。设为 0 仍可单独生成。");
            upgrade = modern.CreateEntry("Upgraded Relikt", false, description: "默认使用化石原件，true 使用升级件，外观、爆反和格栅随新车同步切换。");
            commanderKey = modern.CreateEntry(CommanderKeys.View, CommanderKeys.ViewDefault, description: CommanderKeys.ViewHint);
            takeoverKey = modern.CreateEntry(CommanderKeys.Control, CommanderKeys.ControlDefault, description: CommanderKeys.ControlHint);
            panelLanguage = modern.CreateEntry("FCS Panel Language", "ZH", description: "火控面板语言。ZH 中文，EN English，RU Русский。");
            language = modern.CreateEntry("Commander Sight Language", "FCS", description: "车长观察镜。FCS 跟随火控面板，ZH 中文，EN English，RU Русский。");
            panelEnabled = modern.CreateEntry("FCS Panel Enabled", true, description: "炮手火控面板与车长观察镜状态窗。");
            dialEnabled = modern.CreateEntry("Turret Azimuth Enabled", true, description: "显示炮塔方向指示器。");
            bvmAmmo = new MagazinePlan.Profile(modern, VehicleVariant.BVM);
            try
            {
                string path = Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");
                var file = File.Exists(path) ? TomlParser.ParseFile(path) : Tomlet.Models.TomlDocument.CreateEmpty();
                if (!file.ContainsKey(Name) || group.Entries.Any(e => !file.GetSubTable(Name).ContainsKey(e.Identifier)))
                    group.SaveToFile(false);
                if (!file.ContainsKey(Modern) || modern.Entries.Any(e => !file.GetSubTable(Modern).ContainsKey(e.Identifier)))
                    modern.SaveToFile(false);
            }
            catch (Exception ex) { MelonLogger.Warning("[T80BV] preferences " + ex.Message); }
        }
    }
}
