using System;
using System.Collections.Generic;
using MelonLoader;

namespace Kare.BV
{
    internal static class RemotePreferences
    {
        static MelonPreferences_Category category;
        static readonly Dictionary<string, MelonPreferences_Entry> entries = new Dictionary<string, MelonPreferences_Entry>();
        static void Add<T>(string key, T value, string comment)
        {
            var e = category.CreateEntry(key, value, description: comment);
            entries.Add(key, e);
        }

        static T Get<T>(string key) => ((MelonPreferences_Entry<T>)entries[key]).Value;

        internal static void Register(MelonPreferences_Category remote)
        {
            category = remote;
            var p = new ArenaMSettings();
            Add("Arena Panel Enabled", true, "显示竞技场 M 的分区指示器和余弹计数。");
            Add("Arena Panel Language", "FCS", "FCS 跟随仪表语言，也可填 ZH、EN、RU。");
            Add("Arena Enabled", p.enabled, "竞技场启用。有效修改保存后约2秒生效。非法参数保留上次有效值。");
            Add("Arena Effects", p.effects, "竞技场拦截特效。");
            Add("Arena Speed Mode", p.mode, "Range 或 Bands，互斥。仅选中的速度方案生效。");
            Add("Arena Minimum Speed (m/s)", p.minimumSpeed, "Range模式最小拦截速度，m/s。");
            Add("Arena Maximum Speed (m/s)", p.maximumSpeed, "Range模式最大拦截速度，m/s。");
            Add("Arena Horizontal Half Angle (deg)", p.horizontalHalfAngle, "每发拦截弹固定方位左右半角，度。");
            Add("Arena Vertical Half Angle (deg)", p.verticalHalfAngle, "垂直防护半角，度。");
            Add("Arena Vertical Center Elevation (deg)", p.verticalCenterElevation, "垂直防护中心仰角，度。上下边界必须位于-90至90度。");
            Add("Arena Detection Radius (m)", p.detectionRadius, "探测半径，米。不得小于拦截半径。");
            Add("Arena Intercept Radius (m)", p.interceptRadius, "拦截半径，米，范围3–100。");
            Add("Arena Maximum Miss Distance (m)", p.maximumMissDistance, "威胁弹道与载具的最大脱靶距离，米。");
            Add("Arena Minimum Caliber (mm)", p.minimumCaliberMm, "威胁筛选的最小等效口径，毫米。");
            for (int i = 0; i < 3; i++)
            {
                var b = p.bands != null && p.bands.Length == 3 ? p.bands[i] : new ArenaMSettings().bands[i];
                string key = "Arena Band " + (i + 1);
                Add(key + " Minimum (m/s)", b.minimum, "Bands模式，本档速度下限（包含）。");
                Add(key + " Maximum (m/s)", b.maximum, "本档速度上限。仅最后一档包含上限。三档不能重叠。");
                Add(key + " Chance (%)", b.chancePercent, "本档拦截概率，0–100。");
            }
            Add("Laser Warning Enabled", true, "启用激光照射告警。游戏扩展，360度来向、照射保持与多源告警。不自动发射烟幕。");
            Add("Laser Warning Sound", true, "玩家当前载具的激光告警提示音。");

            Add("Laser Warning Language", "FCS", "FCS 跟随仪表语言，也可填 ZH、EN、RU。");
        }

        internal static bool InstrumentEnabled(string key) => Get<bool>(key);
        internal static string Language(string key, string fallback)
        {
            string code = Get<string>(key);
            return string.IsNullOrWhiteSpace(code) || code.Trim().Equals("FCS", StringComparison.OrdinalIgnoreCase)
                ? fallback : SosnaHud.Language(code);
        }

        internal static ArenaMSettings Arena()
        {
            var p = new ArenaMSettings
            {
                enabled = Get<bool>("Arena Enabled"),
                effects = Get<bool>("Arena Effects"),
                mode = Get<string>("Arena Speed Mode"),
                minimumSpeed = Get<float>("Arena Minimum Speed (m/s)"),
                maximumSpeed = Get<float>("Arena Maximum Speed (m/s)"),
                horizontalHalfAngle = Get<float>("Arena Horizontal Half Angle (deg)"),
                verticalHalfAngle = Get<float>("Arena Vertical Half Angle (deg)"),
                verticalCenterElevation = Get<float>("Arena Vertical Center Elevation (deg)"),
                detectionRadius = Get<float>("Arena Detection Radius (m)"),
                interceptRadius = Get<float>("Arena Intercept Radius (m)"),
                maximumMissDistance = Get<float>("Arena Maximum Miss Distance (m)"),
                minimumCaliberMm = Get<float>("Arena Minimum Caliber (mm)")
            };
            for (int i = 0; i < 3; i++)
            {
                string k = "Arena Band " + (i + 1);
                p.bands[i] = new ArenaSpeedBand(Get<float>(k + " Minimum (m/s)"), Get<float>(k + " Maximum (m/s)"), Get<float>(k + " Chance (%)"));
            }

            p.Validate();
            return p;
        }

    }
}
