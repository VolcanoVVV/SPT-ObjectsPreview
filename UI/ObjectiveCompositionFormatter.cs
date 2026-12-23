using System;
using System.Collections.Generic;
using ObjectsPreview.Models;

namespace ObjectsPreview.UI
{
    /// <summary>
    /// Renders the condition tree as a compact, renderer-independent summary.
    /// Specialist tooltips still own their rich details; this layer guarantees
    /// that combinations, dependencies and future unknown condition types stay
    /// visible instead of being silently discarded by the primary classifier.
    /// </summary>
    internal static class ObjectiveCompositionFormatter
    {
        internal static string BuildPriorityBlock(ObjectivePreviewModel model)
        {
            if (model == null || model.Composition == null)
            {
                return string.Empty;
            }

            var lines = new List<string>();
            if (Settings.TooltipCombinationVisible)
                AddCombinationSummary(model.Composition, lines);
            AddUnhandledFailureSummary(model.Composition, lines);

            if (model.Kind == ObjectivePreviewKind.Info &&
                model.Composition.Root != null &&
                model.Composition.Root.IsKnown &&
                !model.Composition.Root.IsStructural)
            {
                lines.Add(
                    "<color=#9F9278>判定类型：</color>" +
                    model.Composition.Root.DisplayName);
            }

            if (Settings.TooltipDependenciesVisible && model.Composition.HasVisibilityDependencies)
            {
                int dependencies = CountMeaningful(model.Composition.VisibilityNodes);
                lines.Add(string.Format(
                    "<color=#D6B15A>解锁条件：</color>需先满足 {0} 项前置目标",
                    Math.Max(1, dependencies)));
            }

            if (model.Composition.Root != null &&
                model.Composition.Root.Condition != null &&
                RuntimeApi.Resets(model.Composition.Root.Condition))
            {
                lines.Add("<color=#E7A34A>单局限制：</color>本目标必须在同一局内完成");
            }
            else if (model.Composition.CompletionNodes.Exists(node =>
                node != null && node.Condition != null && RuntimeApi.Resets(node.Condition)))
            {
                lines.Add("<color=#E7A34A>单局限制：</color>部分子目标进度会在战局结束时重置");
            }

            if (model.Composition.HasUnknownConditions)
            {
                lines.Add(
                    "<color=#E7A34A>扩展条件：</color>" +
                    string.Join("、", model.Composition.UnknownConditionTypes.ToArray()) +
                    "（保留任务原文，请核对具体要求）");
            }

            return string.Join("\n", lines.ToArray());
        }

        private static void AddCombinationSummary(
            ObjectiveConditionComposition composition,
            List<string> lines)
        {
            if (composition.Root == null || !composition.Root.IsStructural)
            {
                return;
            }

            var components = new List<ObjectiveConditionNode>();
            for (int i = 0; i < composition.CompletionNodes.Count; i++)
            {
                ObjectiveConditionNode node = composition.CompletionNodes[i];
                if (node == null || node.IsStructural || node.Role == ObjectiveConditionRole.Unknown)
                {
                    continue;
                }
                if (!components.Exists(existing => string.Equals(
                    existing.DisplayName,
                    node.DisplayName,
                    StringComparison.OrdinalIgnoreCase)))
                {
                    components.Add(node);
                }
            }

            components.Sort((left, right) => left.Priority.CompareTo(right.Priority));
            if (components.Count < 2)
            {
                return;
            }

            const int visibleLimit = 7;
            var names = new List<string>();
            int visible = Math.Min(visibleLimit, components.Count);
            for (int i = 0; i < visible; i++)
            {
                names.Add(components[i].DisplayName);
            }
            string overflow = components.Count > visibleLimit
                ? " + 其他 " + (components.Count - visibleLimit) + " 项"
                : string.Empty;
            lines.Add(
                "<color=#9F9278>条件组合：</color>" +
                string.Join(" + ", names.ToArray()) +
                overflow);
        }

        private static int CountMeaningful(List<ObjectiveConditionNode> nodes)
        {
            int count = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                ObjectiveConditionNode node = nodes[i];
                if (node != null && !node.IsStructural)
                {
                    count++;
                }
            }
            return count;
        }

        private static void AddUnhandledFailureSummary(
            ObjectiveConditionComposition composition,
            List<string> lines)
        {
            bool hasDetailedFailure = composition.FailureNodes.Exists(node =>
                node != null && IsDetailedFailureType(node.TypeName));
            var names = new List<string>();
            for (int i = 0; i < composition.FailureNodes.Count; i++)
            {
                ObjectiveConditionNode node = composition.FailureNodes[i];
                if (node == null || node.IsStructural || IsDetailedFailureType(node.TypeName))
                {
                    continue;
                }
                // Location/equipment/status nodes commonly qualify a Kills or
                // ExitStatus rule already rendered by QuestFailureFormatter.
                if (hasDetailedFailure &&
                    node.Role != ObjectiveConditionRole.Primary &&
                    node.Role != ObjectiveConditionRole.Progress &&
                    node.Role != ObjectiveConditionRole.Target &&
                    node.Role != ObjectiveConditionRole.Unknown)
                {
                    continue;
                }
                if (!names.Contains(node.DisplayName))
                {
                    names.Add(node.DisplayName);
                }
            }
            if (names.Count > 0)
            {
                lines.Add(
                    "<color=#E06A52>其他失败判定：</color>" +
                    string.Join(" + ", names.ToArray()) +
                    "（请核对任务原文）");
            }
        }

        private static bool IsDetailedFailureType(string typeName)
        {
            return string.Equals(typeName, "UseItem", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(typeName, "Kills", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(typeName, "ExitStatus", StringComparison.OrdinalIgnoreCase);
        }
    }
}
