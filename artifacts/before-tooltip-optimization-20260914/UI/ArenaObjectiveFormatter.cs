using System;
using System.Collections.Generic;
using System.Linq;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    internal static class ArenaObjectiveFormatter
    {
        internal static string BuildModes(ArenaObjectivePreview preview)
        {
            if (preview == null || preview.GameModes.Count == 0)
            {
                return "任意模式";
            }

            return string.Join(
                " / ",
                preview.GameModes
                    .Select(LocalizeMode)
                    .Distinct()
                    .ToArray());
        }

        internal static IEnumerable<string> BuildPlacementLines(
            ArenaObjectivePreview preview)
        {
            if (preview == null)
            {
                yield break;
            }

            for (int i = 0; i < preview.Placements.Count; i++)
            {
                ArenaPlacementRequirement placement = preview.Placements[i];
                if (placement == null)
                {
                    continue;
                }
                string scope = placement.IsTeamPlacement ? "队内名次" : "对局名次";
                yield return scope + "：" + DescribePlacement(placement);
            }
        }

        private static string DescribePlacement(ArenaPlacementRequirement placement)
        {
            int value = Math.Max(1, (int)Math.Round(placement.RequiredPlace));
            switch (placement.CompareMethod)
            {
                case "Less":
                    return "高于第 " + value + " 名";
                case "LessOrEqual":
                    return "第 " + value + " 名或更高";
                case "More":
                    return "低于第 " + value + " 名";
                case "MoreOrEqual":
                    return "第 " + value + " 名或更低";
                case "NotEqual":
                    return "不是第 " + value + " 名";
                default:
                    return value == 1 ? "第 1 名（胜利）" : "第 " + value + " 名";
            }
        }

        private static string LocalizeMode(string mode)
        {
            switch (mode)
            {
                case "TeamFight": return "团队战";
                case "BlastGang": return "爆破模式";
                case "CheckPoint": return "据点争夺";
                case "LastHero": return "孤胆英雄";
                default: return string.IsNullOrEmpty(mode) ? "未知模式" : mode;
            }
        }
    }
}
