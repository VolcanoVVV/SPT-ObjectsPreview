using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    internal static class QuestFailureFormatter
    {
        internal static string Build(
            QuestFailurePreview failure,
            IList<string> objectiveMaps)
        {
            if (failure == null || failure.Rules.Count == 0)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            for (int i = 0; i < failure.Rules.Count; i++)
            {
                QuestFailureRulePreview rule = failure.Rules[i];
                if (rule == null || !AppliesToObjective(rule, objectiveMaps))
                {
                    continue;
                }

                string line = FormatRule(rule);
                if (!string.IsNullOrEmpty(line) && !lines.Contains(line))
                {
                    lines.Add(line);
                }
            }

            return lines.Count == 0
                ? string.Empty
                : "<color=#E06A52>任务失败条件：</color>\n" +
                    string.Join("\n", lines.ToArray());
        }

        private static string FormatRule(QuestFailureRulePreview rule)
        {
            switch (rule.Kind)
            {
                case QuestFailureRuleKind.UseItem:
                    return FormatUseItemRule(rule);
                case QuestFailureRuleKind.Kill:
                    return FormatKillRule(rule);
                case QuestFailureRuleKind.ExitStatus:
                    return FormatExitStatusRule(rule);
                default:
                    return string.Empty;
            }
        }

        private static string FormatUseItemRule(QuestFailureRulePreview rule)
        {
            string target = AllTargetsAreMedical(rule.TargetIds)
                ? "使用任一医疗/恢复类物品"
                : "使用任一禁用物品";
            string count = rule.TargetIds.Count > 0
                ? "（" + rule.TargetIds.Count + " 种）"
                : string.Empty;
            return "• " + target + count +
                (rule.RequiredCount > 1 ? "，累计 " + rule.RequiredCount + " 次即失败" : "即失败");
        }

        private static string FormatKillRule(QuestFailureRulePreview rule)
        {
            var names = new List<string>();
            for (int i = 0; i < rule.SavageRoles.Count; i++)
            {
                AddUnique(names, CombatPortraitProvider.GetDisplayName(rule.SavageRoles[i]));
            }
            if (names.Count == 0 && !string.IsNullOrEmpty(rule.Target))
            {
                AddUnique(names, CombatPortraitProvider.GetDisplayName(rule.Target));
            }
            string target = names.Count > 0
                ? string.Join(" / ", names.ToArray())
                : "指定目标";
            return string.Format(
                "• 击杀 {0} × {1} 即失败",
                target,
                Math.Max(1, rule.RequiredCount));
        }

        private static string FormatExitStatusRule(QuestFailureRulePreview rule)
        {
            var statuses = new List<string>();
            for (int i = 0; i < rule.ExitStatuses.Count; i++)
            {
                AddUnique(statuses, LocalizeExitStatus(rule.ExitStatuses[i]));
            }
            return statuses.Count > 0
                ? "• 以 " + string.Join(" / ", statuses.ToArray()) + " 结束战局即失败"
                : string.Empty;
        }

        private static bool AppliesToObjective(
            QuestFailureRulePreview rule,
            IList<string> objectiveMaps)
        {
            if (rule.MapInternalNames.Count == 0 || objectiveMaps == null ||
                objectiveMaps.Count == 0)
            {
                return true;
            }

            for (int ruleIndex = 0; ruleIndex < rule.MapInternalNames.Count; ruleIndex++)
            {
                for (int mapIndex = 0; mapIndex < objectiveMaps.Count; mapIndex++)
                {
                    if (string.Equals(
                        rule.MapInternalNames[ruleIndex],
                        objectiveMaps[mapIndex],
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool AllTargetsAreMedical(IList<string> targetIds)
        {
            if (targetIds == null || targetIds.Count == 0)
            {
                return false;
            }

            try
            {
                ItemFactory factory = Singleton<ItemFactory>.Instance;
                if (factory == null || factory.ItemTemplates == null)
                {
                    return false;
                }
                for (int i = 0; i < targetIds.Count; i++)
                {
                    if (!factory.ItemTemplates.TryGetValue(targetIds[i], out ItemTemplate template) ||
                        !(template is MedsTemplate))
                    {
                        return false;
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string LocalizeExitStatus(string status)
        {
            switch (status)
            {
                case "Survived": return "幸存";
                case "Runner": return "匆忙撤离";
                case "Killed": return "阵亡";
                case "Left": return "中途离开";
                case "MissingInAction": return "行动中失踪";
                case "Transit": return "转移";
                default: return status;
            }
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (!string.IsNullOrEmpty(value) && !values.Contains(value))
            {
                values.Add(value);
            }
        }
    }
}
