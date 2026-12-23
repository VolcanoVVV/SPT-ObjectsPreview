using System;
using System.Collections.Generic;
using EFT.Quests;
using ObjectsPreview.Models;

namespace ObjectsPreview.Conditions
{
    internal sealed class ConditionTemplateDescriptor
    {
        internal readonly string TypeName;
        internal readonly string DisplayName;
        internal readonly ObjectiveConditionRole Role;
        internal readonly int Priority;
        internal readonly bool IsStructural;

        internal ConditionTemplateDescriptor(
            string typeName,
            string displayName,
            ObjectiveConditionRole role,
            int priority,
            bool isStructural = false)
        {
            TypeName = typeName;
            DisplayName = displayName;
            Role = role;
            Priority = priority;
            IsStructural = isStructural;
        }
    }

    /// <summary>
    /// Registry for every quest condition shape known to the current SPT data.
    /// A descriptor represents a reusable condition-level template rather than
    /// a whole tooltip prefab, allowing arbitrary CounterCreator combinations
    /// to share the same renderer components.
    /// </summary>
    internal static class ConditionTemplateRegistry
    {
        private static readonly Dictionary<string, ConditionTemplateDescriptor> Templates =
            new Dictionary<string, ConditionTemplateDescriptor>(StringComparer.OrdinalIgnoreCase);

        static ConditionTemplateRegistry()
        {
            Register("CounterCreator", "复合目标", ObjectiveConditionRole.Structural, 100, true);
            Register("CompleteCondition", "前置目标", ObjectiveConditionRole.Dependency, 15, true);

            Register("Kills", "击杀", ObjectiveConditionRole.Primary, 30);
            Register("Shots", "命中部位", ObjectiveConditionRole.Primary, 30);
            Register("CompletableItem", "完成物品目标", ObjectiveConditionRole.Primary, 30);
            Register("HasItem", "持有物品", ObjectiveConditionRole.Primary, 30);
            Register("LocationTrigger", "地点触发器", ObjectiveConditionRole.Location, 51);
            Register("SearchAndDestroy", "搜索并摧毁", ObjectiveConditionRole.Primary, 30);
            Register("FindItem", "寻找物品", ObjectiveConditionRole.Primary, 30);
            Register("HandoverItem", "上交物品", ObjectiveConditionRole.Primary, 30);
            Register("WeaponAssembly", "武器组装", ObjectiveConditionRole.Primary, 30);
            Register("SellItemToTrader", "向商人出售", ObjectiveConditionRole.Primary, 30);
            Register("VisitPlace", "到达地点", ObjectiveConditionRole.Primary, 30);
            Register("LeaveItemAtLocation", "放置物品", ObjectiveConditionRole.Primary, 30);
            Register("PlaceBeacon", "安装标记器", ObjectiveConditionRole.Primary, 30);
            Register("LaunchFlare", "发射信号弹", ObjectiveConditionRole.Primary, 30);
            Register("ExitName", "指定撤离点", ObjectiveConditionRole.Primary, 32);
            Register("ExitStatus", "撤离结果", ObjectiveConditionRole.Primary, 32);
            Register("Quest", "关联任务", ObjectiveConditionRole.Progress, 35);
            Register("Skill", "技能等级", ObjectiveConditionRole.Progress, 35);
            Register("Level", "角色等级", ObjectiveConditionRole.Progress, 35);
            Register("PrestigeLevel", "转生等级", ObjectiveConditionRole.Progress, 35);
            Register("TraderLoyalty", "商人忠诚等级", ObjectiveConditionRole.Progress, 35);
            Register("TraderStanding", "商人信誉", ObjectiveConditionRole.Progress, 35);
            Register("HideoutArea", "藏身处设施", ObjectiveConditionRole.Progress, 35);
            Register("GlobalVariableValue", "系统进度", ObjectiveConditionRole.Progress, 35);
            Register("ArenaGameMode", "竞技场模式", ObjectiveConditionRole.Primary, 35);
            Register("ArenaMatchPlace", "竞技场名次", ObjectiveConditionRole.Progress, 36);
            Register("ArenaPlayerInTeamPlace", "竞技场队内名次", ObjectiveConditionRole.Progress, 36);
            Register("UnderArtilleryFire", "炮击环境", ObjectiveConditionRole.Status, 38);

            Register("Location", "地图", ObjectiveConditionRole.Location, 50);
            Register("InZone", "限定区域", ObjectiveConditionRole.Location, 51);
            Register("Equipment", "装备限制", ObjectiveConditionRole.Equipment, 60);
            Register("HealthEffect", "身体状态", ObjectiveConditionRole.Status, 65);
            Register("HealthBuff", "增益状态", ObjectiveConditionRole.Status, 65);
            Register("Time", "持续时间", ObjectiveConditionRole.Time, 66);
            Register("UseItem", "使用物品", ObjectiveConditionRole.Target, 55);
        }

        internal static IEnumerable<ConditionTemplateDescriptor> All => Templates.Values;

        internal static bool TryGet(Condition condition, out ConditionTemplateDescriptor descriptor)
        {
            return Templates.TryGetValue(GetConditionTypeName(condition), out descriptor);
        }

        internal static bool IsKnownType(string typeName)
        {
            return !string.IsNullOrEmpty(typeName) && Templates.ContainsKey(Normalize(typeName));
        }

        internal static ObjectiveConditionComposition Build(Quest quest, Condition root)
        {
            var composition = new ObjectiveConditionComposition();
            var visited = new HashSet<Condition>();
            composition.Root = BuildNode(
                root,
                ObjectiveConditionScope.Completion,
                composition,
                visited);

            if (quest != null && quest.Template != null && quest.Template.Conditions != null &&
                quest.Template.Conditions.TryGetValue(
                    EQuestStatus.Fail,
                    out ConditionCollection failConditions) &&
                failConditions != null)
            {
                foreach (Condition condition in failConditions)
                {
                    BuildNode(
                        condition,
                        ObjectiveConditionScope.Failure,
                        composition,
                        visited);
                }
            }
            return composition;
        }

        internal static IEnumerable<Condition> DirectChildren(Condition condition)
        {
            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator == null || creator.Conditions == null)
            {
                yield break;
            }
            foreach (Condition child in creator.Conditions)
            {
                if (child != null)
                {
                    yield return child;
                }
            }
        }

        internal static string GetConditionTypeName(Condition condition)
        {
            return condition == null ? string.Empty : Normalize(condition.GetType().Name);
        }

        private static ObjectiveConditionNode BuildNode(
            Condition condition,
            ObjectiveConditionScope scope,
            ObjectiveConditionComposition composition,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return null;
            }

            string typeName = GetConditionTypeName(condition);
            bool known = Templates.TryGetValue(typeName, out ConditionTemplateDescriptor descriptor);
            var node = new ObjectiveConditionNode
            {
                Condition = condition,
                TypeName = typeName,
                DisplayName = known ? descriptor.DisplayName : typeName,
                Role = known ? descriptor.Role : ObjectiveConditionRole.Unknown,
                Scope = scope,
                Priority = known ? descriptor.Priority : 90,
                IsKnown = known,
                IsStructural = known && descriptor.IsStructural
            };

            AddNode(composition, node);
            if (!known)
            {
                AddUnique(composition.UnknownConditionTypes, typeName);
            }

            foreach (Condition child in DirectChildren(condition))
            {
                ObjectiveConditionNode childNode = BuildNode(child, scope, composition, visited);
                if (childNode != null)
                {
                    node.Children.Add(childNode);
                }
            }

            if (scope == ObjectiveConditionScope.Completion &&
                condition.VisibilityConditions != null)
            {
                for (int i = 0; i < condition.VisibilityConditions.Length; i++)
                {
                    ObjectiveConditionNode dependency = BuildNode(
                        condition.VisibilityConditions[i],
                        ObjectiveConditionScope.Visibility,
                        composition,
                        visited);
                    if (dependency != null)
                    {
                        node.Children.Add(dependency);
                    }
                }
            }
            return node;
        }

        private static void AddNode(
            ObjectiveConditionComposition composition,
            ObjectiveConditionNode node)
        {
            switch (node.Scope)
            {
                case ObjectiveConditionScope.Visibility:
                    composition.VisibilityNodes.Add(node);
                    break;
                case ObjectiveConditionScope.Failure:
                    composition.FailureNodes.Add(node);
                    break;
                default:
                    composition.CompletionNodes.Add(node);
                    break;
            }
        }

        private static void Register(
            string typeName,
            string displayName,
            ObjectiveConditionRole role,
            int priority,
            bool structural = false)
        {
            Templates[typeName] = new ConditionTemplateDescriptor(
                typeName,
                displayName,
                role,
                priority,
                structural);
        }

        private static string Normalize(string typeName)
        {
            const string prefix = "Condition";
            return !string.IsNullOrEmpty(typeName) &&
                typeName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? typeName.Substring(prefix.Length)
                : typeName ?? string.Empty;
        }

        private static void AddUnique(List<string> values, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                value = "未知条件";
            }
            if (!values.Exists(existing => string.Equals(
                existing,
                value,
                StringComparison.OrdinalIgnoreCase)))
            {
                values.Add(value);
            }
        }
    }
}
