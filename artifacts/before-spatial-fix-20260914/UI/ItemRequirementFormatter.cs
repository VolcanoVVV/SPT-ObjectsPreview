using System.Collections.Generic;
using EFT.Quests;

namespace ObjectsPreview.UI
{
    internal static class ItemRequirementFormatter
    {
        // These are descriptions only. Inventory eligibility still comes from
        // the game's GetItemsForCondition, including its armor/resource handling.
        internal static string Build(ConditionItem condition, bool hasRecodableItem)
        {
            if (condition == null) return string.Empty;
            var lines = new List<string>();
            if ((condition.minDurability > 0 || condition.maxDurability > 0) &&
                (condition.minDurability != 0 || condition.maxDurability != 100))
            {
                lines.Add(string.Format("耐久 / 剩余资源：{0}%–{1}%（含边界，按原版物品判定）",
                    condition.minDurability, condition.maxDurability));
            }
            if (condition.dogtagLevel > 0)
                lines.Add("狗牌等级：≥ " + condition.dogtagLevel);
            if (hasRecodableItem || condition.isEncoded)
                lines.Add("可编码物品：须" + (condition.isEncoded ? "已编码" : "未编码"));
            return lines.Count == 0 ? string.Empty : "\n" + string.Join("\n", lines.ToArray());
        }
    }
}
