using BepInEx.Configuration;
using UnityEngine;

namespace ObjectsPreview
{
    internal static class Settings
    {
        internal static ConfigEntry<bool> ModEnabled;
        internal static ConfigEntry<bool> ShowHiddenObjectives;
        internal static ConfigEntry<bool> EnableDynamicMaps;
        internal static ConfigEntry<float> ItemCellSize;
        internal static ConfigEntry<float> ItemImageScale;
        internal static ConfigEntry<float> ProgressPreviewSize;
        internal static ConfigEntry<float> ItemRotationSeconds;
        internal static ConfigEntry<float> DoubleClickSeconds;
        internal static ConfigEntry<bool> DebugLogging;
        internal static ConfigEntry<bool> ShowTooltipCombination;
        internal static ConfigEntry<bool> ShowTooltipDependencies;

        internal static bool Enabled => ModEnabled == null || ModEnabled.Value;
        internal static bool RevealHiddenObjectives => Enabled && ShowHiddenObjectives != null && ShowHiddenObjectives.Value;
        internal static bool MapsEnabled => Enabled && (EnableDynamicMaps == null || EnableDynamicMaps.Value);
        internal static float CellSize => Mathf.Clamp(ItemCellSize != null ? ItemCellSize.Value : 46f, 32f, 72f);
        internal static float ImageScale => Mathf.Clamp(ItemImageScale != null ? ItemImageScale.Value : 0.86f, 0.4f, 1.25f);
        internal static float ProgressCellSize => Mathf.Clamp(
            ProgressPreviewSize != null ? ProgressPreviewSize.Value : 46f,
            30f,
            72f);
        internal static float ItemRotationInterval => Mathf.Clamp(ItemRotationSeconds != null ? ItemRotationSeconds.Value : 1.5f, 0.75f, 10f);
        internal static float DoubleClickWindow => Mathf.Clamp(DoubleClickSeconds != null ? DoubleClickSeconds.Value : 0.35f, 0.15f, 0.75f);
        internal static bool IsDebugLoggingEnabled => DebugLogging != null && DebugLogging.Value;
        internal static bool TooltipCombinationVisible => ShowTooltipCombination != null && ShowTooltipCombination.Value;
        internal static bool TooltipDependenciesVisible => ShowTooltipDependencies != null && ShowTooltipDependencies.Value;

        internal static void Bind(ConfigFile config)
        {
            ModEnabled = config.Bind("1. 通用", "启用模组", true, "启用任务目标的物品、地点与战斗条件预览。");
            ShowHiddenObjectives = config.Bind(
                "1. 通用",
                "显示隐藏目标详情",
                false,
                "显示受 visibilityConditions 控制的后续目标详情。默认关闭以避免任务剧透。");
            EnableDynamicMaps = config.Bind(
                "2. 地图联动",
                "启用动态地图联动",
                true,
                "安装 Dynamic Maps 后允许地点目标自动选择楼层并居中到精确位置。");
            ItemCellSize = config.Bind(
                "3. 界面",
                "物品格大小",
                46f,
                new ConfigDescription("任务目标左侧物品格大小。", new AcceptableValueRange<float>(32f, 72f)));
            ItemImageScale = config.Bind(
                "3. 界面",
                "格内物品缩放",
                0.86f,
                new ConfigDescription("物品图标相对于物品格的缩放比例。1 为填满物品格，允许略微超出边框。", new AcceptableValueRange<float>(0.4f, 1.25f)));
            ProgressPreviewSize = config.Bind(
                "3. 界面",
                "进度头像与图标大小",
                46f,
                new ConfigDescription("商人头像、技能图标和藏身处设施图标的方框大小。", new AcceptableValueRange<float>(30f, 72f)));
            ItemRotationSeconds = config.Bind(
                "3. 界面",
                "缩略图轮换间隔",
                1.5f,
                new ConfigDescription("多物品、任意角色和任务武器缩略图的轮换秒数；物品格在鼠标悬停时会暂停。", new AcceptableValueRange<float>(0.75f, 10f)));
            DoubleClickSeconds = config.Bind(
                "3. 界面",
                "双击间隔",
                0.35f,
                new ConfigDescription("两次左键点击被视为双击的最大间隔。", new AcceptableValueRange<float>(0.15f, 0.75f)));
            ShowTooltipCombination = config.Bind(
                "3. 界面",
                "提示框 显示组合方式",
                false,
                "显示击杀、地图、装备等条件的组合摘要。关闭后仍显示具体任务要求及装备组合规则。");
            ShowTooltipDependencies = config.Bind(
                "3. 界面",
                "提示框 显示解锁条件",
                false,
                "显示目标的前置解锁条件摘要。仅控制提示文字，不改变目标可见性或任务解锁判定。");
            DebugLogging = config.Bind("4. 调试", "详细日志", false, "记录条件分类、UI 挂载和地图定位信息。");
        }
    }
}
