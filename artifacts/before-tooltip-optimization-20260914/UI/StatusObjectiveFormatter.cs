using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    internal static class StatusObjectiveFormatter
    {
        private static readonly Dictionary<string, string> StimulatorBuffNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        internal static string Build(StatusObjectivePreview status)
        {
            return Build(status, false);
        }

        internal static string Build(
            StatusObjectivePreview status,
            bool useStructuredEffectRows)
        {
            if (status == null)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            for (int i = 0; i < status.Effects.Count; i++)
            {
                StatusEffectRequirement requirement = status.Effects[i];
                if (requirement == null)
                {
                    continue;
                }

                if (requirement.Effects.Count > 0)
                {
                    if (useStructuredEffectRows)
                    {
                        for (int effectIndex = 0;
                            effectIndex < requirement.Effects.Count;
                            effectIndex++)
                        {
                            string effect = requirement.Effects[effectIndex];
                            if (!string.IsNullOrEmpty(effect))
                            {
                                lines.Add(UnifiedObjectiveTooltip.BuildStatusEffectToken(effect));
                            }
                        }
                    }
                    else
                    {
                        lines.Add("自身状态：" + JoinLocalized(requirement.Effects, LocalizeEffect));
                    }
                }
                if (requirement.BodyParts.Count > 0)
                {
                    lines.Add("作用部位：" + JoinLocalized(requirement.BodyParts, LocalizeBodyPart));
                }
                if (IsMeaningful(requirement.TimeCompareMethod, requirement.TimeSeconds))
                {
                    lines.Add(
                        "状态持续：" +
                        CompareSymbol(requirement.TimeCompareMethod) +
                        FormatSeconds(requirement.TimeSeconds));
                }
                if (IsMeaningful(requirement.HydrationCompareMethod, requirement.HydrationValue))
                {
                    lines.Add(
                        "水分要求：" +
                        CompareSymbol(requirement.HydrationCompareMethod) +
                        requirement.HydrationValue);
                }
                if (IsMeaningful(requirement.EnergyCompareMethod, requirement.EnergyValue))
                {
                    lines.Add(
                        "能量要求：" +
                        CompareSymbol(requirement.EnergyCompareMethod) +
                        requirement.EnergyValue);
                }
            }

            if (status.BuffIds.Count > 0)
            {
                if (useStructuredEffectRows)
                {
                    for (int buffIndex = 0; buffIndex < status.BuffIds.Count; buffIndex++)
                    {
                        string buff = status.BuffIds[buffIndex];
                        if (!string.IsNullOrEmpty(buff))
                        {
                            lines.Add(UnifiedObjectiveTooltip.BuildStatusBuffToken(buff));
                        }
                    }
                }
                else
                {
                    var renderedBuffs = new HashSet<string>(StringComparer.Ordinal);
                    for (int buffIndex = 0; buffIndex < status.BuffIds.Count; buffIndex++)
                    {
                        string displayName = LocalizeBuff(status.BuffIds[buffIndex]);
                        if (!string.IsNullOrEmpty(displayName) && renderedBuffs.Add(displayName))
                        {
                            // Leave a little layout room for the native inline icon.
                            lines.Add("所需增益：" + displayName + "  ");
                        }
                    }
                }
            }

            for (int i = 0; i < status.Times.Count; i++)
            {
                StatusTimeRequirement time = status.Times[i];
                if (time == null)
                {
                    continue;
                }
                string timeText = FormatTimeRequirement(time.CompareMethod, time.Seconds);
                lines.Add(useStructuredEffectRows
                    ? UnifiedObjectiveTooltip.BuildStatusTimeToken(timeText)
                    : timeText);
            }

            return string.Join("\n", lines.ToArray());
        }

        internal static string CompareSymbol(string method)
        {
            switch (method)
            {
                case "Less":
                case "<":
                    return "< ";
                case "LessOrEqual":
                case "<=":
                    return "≤ ";
                case "More":
                case ">":
                    return "> ";
                case "MoreOrEqual":
                case ">=":
                    return "≥ ";
                case "Equal":
                case "=":
                case "==":
                    return "= ";
                case "NotEqual":
                case "!=":
                    return "≠ ";
                default:
                    return "≥ ";
            }
        }

        private static bool IsMeaningful(string method, int value)
        {
            if (value != 0)
            {
                return true;
            }

            return method == "Less" ||
                method == "LessOrEqual" ||
                method == "<" ||
                method == "<=" ||
                method == "Equal" ||
                method == "=" ||
                method == "==";
        }

        internal static string FormatTimeRequirement(string method, double seconds)
        {
            return "目标持续：" + CompareSymbol(method) + FormatSeconds(seconds);
        }

        private static string FormatSeconds(double seconds)
        {
            if (seconds >= 60d && Math.Abs(seconds % 60d) < 0.001d)
            {
                return (seconds / 60d).ToString("0.#") + " 分钟";
            }
            return seconds.ToString("0.#") + " 秒";
        }

        private static string JoinLocalized(
            IList<string> values,
            Func<string, string> localize)
        {
            var names = new List<string>();
            for (int i = 0; i < values.Count; i++)
            {
                string name = localize(values[i]);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name))
                {
                    names.Add(name);
                }
            }
            return string.Join(" / ", names.ToArray());
        }

        internal static string LocalizeEffect(string effect)
        {
            switch (effect)
            {
                case "Dehydration":
                    return "脱水";
                case "Intoxication":
                    return "中毒";
                case "Pain":
                    return "疼痛";
                case "Stimulator":
                    return "兴奋剂效果";
                case "Tremor":
                    return "震颤";
                default:
                    return effect;
            }
        }

        internal static string LocalizeBuff(string buff)
        {
            if (TryResolveStimulatorBuffName(buff, out string localizedName))
            {
                return localizedName + "效果";
            }

            switch (buff)
            {
                case "Buffs_Frostbite":
                    return "冻伤";
                case "Buffs_Obdolbos":
                    return "奥博多博斯兴奋剂增益";
                case "Buffs_Obdolbos2":
                    return "Obdolbos 2 鸡尾酒兴奋剂效果";
                default:
                    return buff;
            }
        }

        private static bool TryResolveStimulatorBuffName(
            string buff,
            out string localizedName)
        {
            localizedName = string.Empty;
            if (string.IsNullOrEmpty(buff))
            {
                return false;
            }
            if (StimulatorBuffNames.TryGetValue(buff, out localizedName))
            {
                return !string.IsNullOrEmpty(localizedName);
            }

            try
            {
                ItemFactory factory = Singleton<ItemFactory>.Instance;
                if (factory == null || factory.ItemTemplates == null)
                {
                    return false;
                }

                foreach (KeyValuePair<MongoID, ItemTemplate> entry in factory.ItemTemplates)
                {
                    MedsTemplate meds = entry.Value as MedsTemplate;
                    if (meds == null || string.IsNullOrEmpty(meds.StimulatorBuffs) ||
                        StimulatorBuffNames.ContainsKey(meds.StimulatorBuffs))
                    {
                        continue;
                    }

                    string name = meds.Name;
                    try
                    {
                        name = meds.Name.Localized(null);
                    }
                    catch
                    {
                    }
                    if (!string.IsNullOrEmpty(name))
                    {
                        StimulatorBuffNames[meds.StimulatorBuffs] = name;
                    }
                }
            }
            catch
            {
                return false;
            }

            return StimulatorBuffNames.TryGetValue(buff, out localizedName) &&
                !string.IsNullOrEmpty(localizedName);
        }

        private static string LocalizeBodyPart(string bodyPart)
        {
            switch (bodyPart)
            {
                case "Head":
                    return "头部";
                case "Chest":
                    return "胸部";
                case "Stomach":
                    return "腹部";
                case "LeftArm":
                    return "左臂";
                case "RightArm":
                    return "右臂";
                case "LeftLeg":
                    return "左腿";
                case "RightLeg":
                    return "右腿";
                case "Common":
                    return "任意部位";
                default:
                    return bodyPart;
            }
        }
    }
}
