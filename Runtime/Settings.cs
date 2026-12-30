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
        static MelonPreferences_Entry<int> chance, thermalHeight, modernChance, remoteChance;
        static MelonPreferences_Entry<bool> upgrade;
        static MelonPreferences_Entry<string> commanderKey, takeoverKey, language, panelLanguage;
        static MelonPreferences_Entry<bool> panelEnabled, dialEnabled;
        internal static bool PanelEnabled => panelEnabled.Value;
        internal static bool DialEnabled => dialEnabled.Value;
        internal static string PanelLanguage => SosnaHud.Language(panelLanguage.Value);
        internal static string CommanderLanguage => string.IsNullOrWhiteSpace(language.Value) ||
            string.Equals(language.Value.Trim(), "FCS", StringComparison.OrdinalIgnoreCase) ? PanelLanguage : SosnaHud.Language(language.Value);
        static MelonPreferences_Entry<string> remoteKey, overrideKey, machineGunKey, rmLanguage, rmCommanderLanguage;
        static MelonPreferences_Entry<bool> enableAI, rmPanel, rmDial;
        internal static bool AllowRemoteAI => enableAI.Value;
        internal static CommanderKeys.Pair RemoteBinding => CommanderKeys.Remote(remoteKey.Value, overrideKey.Value, machineGunKey.Value);
        internal static string RemoteLanguage => SosnaHud.Language(rmLanguage.Value);
        internal static string RemoteWindowLanguage => string.IsNullOrWhiteSpace(rmCommanderLanguage.Value) ||
            string.Equals(rmCommanderLanguage.Value.Trim(), "FCS", StringComparison.OrdinalIgnoreCase) ? RemoteLanguage : SosnaHud.Language(rmCommanderLanguage.Value);
        internal static bool RemotePanel => rmPanel.Value;
        internal static bool RemoteDial => rmDial.Value;
        static MagazinePlan.Profile bvAmmo, bvmAmmo, bvrmAmmo;
        internal static MagazinePlan.Profile Magazine(VehicleVariant model) => model.Remote ? bvrmAmmo : model.Modern ? bvmAmmo : bvAmmo;
        internal static bool Reinforced => upgrade.Value;
        internal static CommanderKeys.Pair CommanderBinding => CommanderKeys.Get(commanderKey.Value, takeoverKey.Value);
        internal static int BvmChance => Math.Max(0, Math.Min(100, modernChance.Value));
        internal static int BvrmChance => Math.Max(0, Math.Min(100, remoteChance.Value));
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
            modernChance = modern.CreateEntry("T80B to T80BVM", 0, description: "以小队为单位替换原版 T-80B，0 至 100。系列合计超过 100 时按比例分配，整队统一。设为 0 仍可单独生成。");
            upgrade = modern.CreateEntry("Upgraded Relikt", false, description: "默认使用化石原件，true 使用升级件，外观、爆反和格栅随新车同步切换。");
            commanderKey = modern.CreateEntry(CommanderKeys.View, CommanderKeys.ViewDefault, description: CommanderKeys.ViewHint);
            takeoverKey = modern.CreateEntry(CommanderKeys.Control, CommanderKeys.ControlDefault, description: CommanderKeys.ControlHint);
            panelLanguage = modern.CreateEntry("FCS Panel Language", "ZH", description: "火控面板语言。ZH 中文，EN English，RU Русский。");
            language = modern.CreateEntry("Commander Sight Language", "FCS", description: "车长观察镜。FCS 跟随火控面板，ZH 中文，EN English，RU Русский。");
            panelEnabled = modern.CreateEntry("FCS Panel Enabled", true, description: "炮手火控面板与车长观察镜状态窗。");
            dialEnabled = modern.CreateEntry("Turret Azimuth Enabled", true, description: "显示炮塔方向指示器。");
            bvmAmmo = new MagazinePlan.Profile(modern, VehicleVariant.BVM);
            const string Remote = "T80BVRM";
            var remote = MelonPreferences.CreateCategory(Remote);
            remoteChance = remote.CreateEntry("T80B to T80BVRM", 0, description: "原版 T-80B 小队替换权重 0 至 100。与 BV 和 BVM 合计超过 100 时按比例抽取，整队统一。设为 0 仍可独立生成。");
            remoteKey = remote.CreateEntry(CommanderKeys.View, CommanderKeys.ViewDefault, description: "逗号进出车长窗，T 切换日光和热像。填写独立的 Unity KeyCode。");
            overrideKey = remote.CreateEntry(CommanderKeys.Control, CommanderKeys.ControlDefault, description: CommanderKeys.ControlHint);
            machineGunKey = remote.CreateEntry("Commander NSVT Key", "Slash", description: "主键盘 / 在车长窗内切换遥控机枪和观察。与主炮接管互斥，填写独立的 Unity KeyCode。");
            enableAI = remote.CreateEntry("Commander NSVT AI", true, description: "允许车长在玩家离开观察窗后使用机枪，限已发现且无遮挡的敌方步兵和轻型车辆。");
            rmLanguage = remote.CreateEntry("FCS Panel Language", "ZH", description: "1G46 仪表语言。ZH 中文，EN English，RU Русский。");
            rmCommanderLanguage = remote.CreateEntry("Commander Sight Language", "FCS", description: "车长窗语言。FCS 跟随炮手，或填 ZH、EN、RU。");
            rmPanel = remote.CreateEntry("FCS Panel Enabled", true, description: "显示炮手与车长的仪表和状态窗。");
            rmDial = remote.CreateEntry("Turret Azimuth Enabled", true, description: "显示炮塔方向指示器。");
            Wardrobe.Register(Name,group);
            Wardrobe.Register(Modern,modern);
            Wardrobe.Register(Remote,remote);
            RemotePreferences.Register(remote);
            bvrmAmmo = new MagazinePlan.Profile(remote, VehicleVariant.BVRM);
            try
            {
                string path = Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");
                var file = File.Exists(path) ? TomlParser.ParseFile(path) : Tomlet.Models.TomlDocument.CreateEmpty();
                if (!file.ContainsKey(Name) || group.Entries.Any(e => !file.GetSubTable(Name).ContainsKey(e.Identifier)))
                    group.SaveToFile(false);
                if (!file.ContainsKey(Modern) || modern.Entries.Any(e => !file.GetSubTable(Modern).ContainsKey(e.Identifier)))
                    modern.SaveToFile(false);
                if (!file.ContainsKey(Remote) || remote.Entries.Any(e => !file.GetSubTable(Remote).ContainsKey(e.Identifier)))
                    remote.SaveToFile(false);
            }
            catch (Exception ex) { MelonLogger.Warning("[T80BV] preferences " + ex.Message); }
        }
    }
}
