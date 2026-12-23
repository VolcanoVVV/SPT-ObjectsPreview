using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EFT.Quests;
using ObjectsPreview.Integrations;
using ObjectsPreview.Models;

namespace ObjectsPreview.Conditions
{
    internal static class ObjectiveClassifier
    {
        internal static ObjectivePreviewModel Classify(Quest quest, Condition condition)
        {
            var model = new ObjectivePreviewModel
            {
                Kind = ObjectivePreviewKind.Info,
                QuestId = quest != null ? quest.Id : string.Empty,
                ConditionId = condition != null ? condition.id.ToString() : string.Empty,
                Description = SafeDescription(condition),
                RequiredCount = condition != null ? Math.Max(1, (int)Math.Ceiling(condition.value)) : 1,
                HiddenByVisibilityCondition = condition != null &&
                    condition.VisibilityConditions != null && condition.VisibilityConditions.Length > 0
            };
            model.Composition = ConditionTemplateRegistry.Build(quest, condition);

            if (condition == null)
            {
                return model;
            }

            AddMapInternalName(quest, model.MapInternalNames);
            ServerMetadataProvider.AddQuestMaps(model.QuestId, model.MapInternalNames);
            var conditionMaps = new List<string>();
            AddMapInternalNames(condition, conditionMaps, new HashSet<Condition>());
            if (conditionMaps.Count > 0)
            {
                // A nested Location condition is the exact objective restriction.
                // Quest-level Location is only a fallback and can be broader (or a
                // different Factory time variant), so do not mix both scopes.
                model.MapInternalNames.Clear();
                model.MapInternalNames.AddRange(conditionMaps);
            }
            model.Action = BuildActionPreview(condition);
            model.Status = BuildStatusPreview(condition);
            model.Failure = BuildFailurePreview(quest);
            if (model.Action != null && model.Action.Kind == ObjectiveActionKind.Extraction)
            {
                // Location conditions describe the departure map. The quest location
                // and the destination mentioned in prose must not widen this scope.
                model.MapInternalNames.Clear();
                AddMapInternalNames(condition, model.MapInternalNames, new HashSet<Condition>());
                if (model.MapInternalNames.Count == 0)
                {
                    if (TryGetTransitRouteMaps(model.Description, out List<string> source, out _))
                    {
                        model.MapInternalNames.AddRange(source);
                    }
                    else
                    {
                        AddMapInternalName(quest, model.MapInternalNames);
                    }
                }
            }
            else if (model.Action != null)
            {
                AddMapInternalNamesFromDescription(model.Description, model.MapInternalNames);
            }

            ConditionHit hitCondition = FindHitCondition(condition, new HashSet<Condition>());
            if (hitCondition != null)
            {
                // Some live quest templates carry only one structured location even
                // though the localized objective explicitly allows several maps.
                // Merge recognizable map names instead of maintaining quest-specific fixes.
                AddMapInternalNamesFromDescription(model.Description, model.MapInternalNames);
                model.Kind = hitCondition is ConditionShots
                    ? ObjectivePreviewKind.Shot
                    : ObjectivePreviewKind.Kill;
                model.Combat = BuildCombatPreview(hitCondition, condition);
                model.DescriptionMentionsUnstructuredArea =
                    model.Combat.ZoneIds.Count == 0 &&
                    DescriptionMentionsSpecificArea(model.Description);
                return model;
            }

            model.Arena = BuildArenaPreview(condition);
            if (model.Arena != null)
            {
                model.Kind = ObjectivePreviewKind.Arena;
                return model;
            }

            if (ContainsCondition<ConditionUnderArtilleryFire>(
                condition,
                new HashSet<Condition>()))
            {
                model.Kind = ObjectivePreviewKind.Special;
                model.Special = new SpecialObjectivePreview
                {
                    Kind = SpecialObjectiveKind.UnderArtilleryFire
                };
                return model;
            }

            ConditionGlobalVariableValue globalVariable =
                condition as ConditionGlobalVariableValue;
            if (globalVariable != null)
            {
                model.Kind = ObjectivePreviewKind.Special;
                model.Special = new SpecialObjectivePreview
                {
                    Kind = SpecialObjectiveKind.GlobalVariableValue,
                    TargetId = globalVariable.target ?? string.Empty,
                    CompareMethod = globalVariable.compareMethod.ToString(),
                    RequiredValue = globalVariable.value
                };
                return model;
            }

            ConditionWeaponAssembly weaponAssembly = condition as ConditionWeaponAssembly;
            if (weaponAssembly != null)
            {
                AddTargets(condition, model.ItemTemplateIds);
                model.Kind = ObjectivePreviewKind.WeaponAssembly;
                WeaponBuildRecommendationProvider.TryGet(
                    model.QuestId,
                    model.ConditionId,
                    model.ItemTemplateIds,
                    weaponAssembly.containsItems,
                    out model.WeaponBuild);
                return model;
            }

            ConditionSellItemToTrader sell = condition as ConditionSellItemToTrader;
            if (sell != null)
            {
                model.Kind = ObjectivePreviewKind.Sell;
                model.Sell = new SellObjectivePreview
                {
                    TraderId = sell.trader ?? string.Empty,
                    AcceptedTemplateCount = sell.target != null ? sell.target.Length : 0
                };
                AddStrings(sell.target, model.Sell.AcceptedTemplateIds);
                return model;
            }

            ConditionQuest questCondition = condition as ConditionQuest;
            if (questCondition != null)
            {
                model.Kind = ObjectivePreviewKind.Quest;
                model.Quest = new QuestObjectivePreview
                {
                    TargetQuestId = questCondition.target ?? string.Empty,
                    AvailableAfterSeconds = Math.Max(0, questCondition.availableAfter)
                };
                if (questCondition.statuses != null)
                {
                    for (int i = 0; i < questCondition.statuses.Length; i++)
                    {
                        AddUnique(
                            questCondition.statuses[i].ToString(),
                            model.Quest.RequiredStatuses);
                    }
                }
                return model;
            }

            if (TryBuildProgressPreview(condition, out ProgressObjectivePreview progress))
            {
                model.Kind = ObjectivePreviewKind.Progress;
                model.Progress = progress;
                return model;
            }

            if (IsItemCondition(condition))
            {
                AddTargets(condition, model.ItemTemplateIds);
                if (model.ItemTemplateIds.Count > 0)
                {
                    model.Kind = ObjectivePreviewKind.Item;
                    var itemCondition = condition as ConditionItem;
                    model.FoundInRaid = itemCondition != null && itemCondition.onlyFoundInRaid;
                    return model;
                }
            }

            if (ContainsMapCondition(condition, new HashSet<Condition>()))
            {
                model.Kind = ObjectivePreviewKind.Map;
                List<string> zones = SpatialObjectiveResolver.GetZoneIds(condition);
                if (zones.Count > 0)
                {
                    AreaGeometryProvider.RegisterZones(zones);
                    var resolvedMaps = new List<string>();
                    if (StaticObjectiveLocationProvider.TryGetLocations(condition, out List<StaticObjectiveLocation> locations))
                        foreach (StaticObjectiveLocation location in locations) AddUnique(location.MapInternalName, resolvedMaps);
                    AreaGeometryProvider.AddKnownMaps(zones, resolvedMaps);
                    model.LocationMapInferred = SpatialObjectiveResolver.ResolveMaps(
                        model.Description, conditionMaps, resolvedMaps, model.MapInternalNames);
                }
                return model;
            }

            if (model.Action != null)
            {
                model.Kind = ObjectivePreviewKind.Action;
                return model;
            }

            if (model.Status != null)
            {
                model.Kind = ObjectivePreviewKind.Status;
            }

            return model;
        }

        private static StatusObjectivePreview BuildStatusPreview(Condition condition)
        {
            var status = new StatusObjectivePreview();
            CollectStatusPreview(condition, status, new HashSet<Condition>());
            return status.Effects.Count > 0 || status.BuffIds.Count > 0 || status.Times.Count > 0
                ? status
                : null;
        }

        private static QuestFailurePreview BuildFailurePreview(Quest quest)
        {
            if (quest == null || quest.Template == null || quest.Template.Conditions == null ||
                !quest.Template.Conditions.TryGetValue(
                    EQuestStatus.Fail,
                    out ConditionCollection failConditions) ||
                failConditions == null)
            {
                return null;
            }

            var preview = new QuestFailurePreview();
            foreach (Condition root in failConditions)
            {
                if (root == null)
                {
                    continue;
                }

                ConditionUseItem useItem = FindCondition<ConditionUseItem>(
                    root,
                    new HashSet<Condition>());
                if (useItem != null)
                {
                    var rule = CreateFailureRule(
                        QuestFailureRuleKind.UseItem,
                        root);
                    AddStrings(useItem.target, rule.TargetIds);
                    preview.Rules.Add(rule);
                    continue;
                }

                ConditionKills kills = FindCondition<ConditionKills>(
                    root,
                    new HashSet<Condition>());
                if (kills != null)
                {
                    var rule = CreateFailureRule(
                        QuestFailureRuleKind.Kill,
                        root);
                    rule.Target = kills.target ?? string.Empty;
                    AddStrings(kills.savageRole, rule.SavageRoles);
                    preview.Rules.Add(rule);
                    continue;
                }

                ConditionExitStatus exitStatus = FindCondition<ConditionExitStatus>(
                    root,
                    new HashSet<Condition>());
                if (exitStatus != null)
                {
                    var rule = CreateFailureRule(
                        QuestFailureRuleKind.ExitStatus,
                        root);
                    if (exitStatus.status != null)
                    {
                        for (int i = 0; i < exitStatus.status.Length; i++)
                        {
                            AddUnique(exitStatus.status[i].ToString(), rule.ExitStatuses);
                        }
                    }
                    preview.Rules.Add(rule);
                }
            }

            return preview.Rules.Count > 0 ? preview : null;
        }

        private static QuestFailureRulePreview CreateFailureRule(
            QuestFailureRuleKind kind,
            Condition root)
        {
            var rule = new QuestFailureRulePreview
            {
                Kind = kind,
                RequiredCount = Math.Max(1, (int)Math.Ceiling(root.value))
            };
            AddMapInternalNames(
                root,
                rule.MapInternalNames,
                new HashSet<Condition>());
            return rule;
        }

        private static T FindCondition<T>(
            Condition condition,
            HashSet<Condition> visited)
            where T : Condition
        {
            if (condition == null || !visited.Add(condition))
            {
                return null;
            }
            T direct = condition as T;
            if (direct != null)
            {
                return direct;
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    T nested = FindCondition<T>(child, visited);
                    if (nested != null)
                    {
                        return nested;
                    }
                }
            }
            return null;
        }

        internal static bool DescriptionMentionsSpecificArea(string description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                return false;
            }

            return Regex.IsMatch(
                description,
                @"\b(around|near|nearby|within|inside)\b|附近|周围|周邊|区域内|區域內|в районе|рядом с|autour de|près de|주변",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static ArenaObjectivePreview BuildArenaPreview(Condition condition)
        {
            var arena = new ArenaObjectivePreview();
            CollectArenaPreview(condition, arena, new HashSet<Condition>());
            return arena.GameModes.Count > 0 || arena.Placements.Count > 0
                ? arena
                : null;
        }

        private static bool ContainsCondition<T>(
            Condition condition,
            HashSet<Condition> visited)
            where T : Condition
        {
            if (condition == null || !visited.Add(condition))
            {
                return false;
            }
            if (condition is T)
            {
                return true;
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    if (ContainsCondition<T>(child, visited))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void CollectArenaPreview(
            Condition condition,
            ArenaObjectivePreview arena,
            HashSet<Condition> visited)
        {
            if (condition == null || arena == null || !visited.Add(condition))
            {
                return;
            }

            ConditionArenaGameMode gameMode = condition as ConditionArenaGameMode;
            if (gameMode != null)
            {
                AddStrings(gameMode.target, arena.GameModes);
            }

            if (condition is ConditionArenaMatchPlace)
            {
                arena.Placements.Add(new ArenaPlacementRequirement
                {
                    IsTeamPlacement = false,
                    CompareMethod = condition.compareMethod.ToString(),
                    RequiredPlace = condition.value
                });
            }
            else if (condition is ConditionArenaPlayerInTeamPlace)
            {
                arena.Placements.Add(new ArenaPlacementRequirement
                {
                    IsTeamPlacement = true,
                    CompareMethod = condition.compareMethod.ToString(),
                    RequiredPlace = condition.value
                });
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    CollectArenaPreview(child, arena, visited);
                }
            }

        }

        private static void CollectStatusPreview(
            Condition condition,
            StatusObjectivePreview status,
            HashSet<Condition> visited)
        {
            if (condition == null || status == null || !visited.Add(condition))
            {
                return;
            }

            ConditionHealthEffect healthEffect = condition as ConditionHealthEffect;
            if (healthEffect != null && healthEffect.bodyPartsWithEffects != null)
            {
                for (int groupIndex = 0;
                    groupIndex < healthEffect.bodyPartsWithEffects.Length;
                    groupIndex++)
                {
                    var source = healthEffect.bodyPartsWithEffects[groupIndex];
                    if (source == null)
                    {
                        continue;
                    }

                    var requirement = new StatusEffectRequirement
                    {
                        TimeCompareMethod = ComparerMethod(healthEffect.time),
                        TimeSeconds = ComparerValue(healthEffect.time),
                        HydrationCompareMethod = ComparerMethod(healthEffect.hydration),
                        HydrationValue = ComparerValue(healthEffect.hydration),
                        EnergyCompareMethod = ComparerMethod(healthEffect.energy),
                        EnergyValue = ComparerValue(healthEffect.energy)
                    };
                    if (source.bodyParts != null)
                    {
                        for (int i = 0; i < source.bodyParts.Length; i++)
                        {
                            string bodyPart = source.bodyParts[i].ToString();
                            AddUnique(bodyPart, requirement.BodyParts);
                            AddUnique(bodyPart, status.BodyParts);
                        }
                    }
                    AddStrings(source.effects, requirement.Effects);
                    if (requirement.BodyParts.Count > 0 || requirement.Effects.Count > 0)
                    {
                        status.Effects.Add(requirement);
                    }
                }
            }

            ConditionHealthBuff healthBuff = condition as ConditionHealthBuff;
            if (healthBuff != null)
            {
                AddStrings(healthBuff.target, status.BuffIds);
            }

            if (condition is ConditionTime)
            {
                status.Times.Add(new StatusTimeRequirement
                {
                    CompareMethod = condition.compareMethod.ToString(),
                    Seconds = condition.value
                });
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    CollectStatusPreview(child, status, visited);
                }
            }

        }

        private static string ComparerMethod(ConditionComparer comparer)
        {
            return comparer != null ? comparer.compareMethod.ToString() : string.Empty;
        }

        private static int ComparerValue(ConditionComparer comparer)
        {
            return comparer != null ? comparer.value : 0;
        }

        private static ActionObjectivePreview BuildActionPreview(Condition condition)
        {
            var action = new ActionObjectivePreview();
            CollectActionPreview(condition, action, new HashSet<Condition>());
            return action.Kind != ObjectiveActionKind.None ? action : null;
        }

        private static void CollectActionPreview(
            Condition condition,
            ActionObjectivePreview action,
            HashSet<Condition> visited)
        {
            if (condition == null || action == null || !visited.Add(condition))
            {
                return;
            }

            var leaveItem = condition as ConditionLeaveItemAtLocation;
            if (leaveItem != null)
            {
                SetPrimaryAction(action, ObjectiveActionKind.LeaveItemAtLocation);
                action.DurationSeconds = Math.Max(action.DurationSeconds, leaveItem.plantTime);
#if IL2CPP
                if (leaveItem.zoneIds != null)
                    foreach (string zone in leaveItem.zoneIds) AddUnique((zone ?? string.Empty).Trim(), action.ZoneIds);
#else
                AddUnique((leaveItem.zoneId ?? string.Empty).Trim(), action.ZoneIds);
#endif
            }

            var placeBeacon = condition as ConditionPlaceBeacon;
            if (placeBeacon != null)
            {
                SetPrimaryAction(action, ObjectiveActionKind.PlaceBeacon);
                action.DurationSeconds = Math.Max(action.DurationSeconds, placeBeacon.plantTime);
#if IL2CPP
                if (placeBeacon.zoneIds != null)
                    foreach (string zone in placeBeacon.zoneIds) AddUnique((zone ?? string.Empty).Trim(), action.ZoneIds);
#else
                AddUnique((placeBeacon.zoneId ?? string.Empty).Trim(), action.ZoneIds);
#endif
            }

            var launchFlare = condition as ConditionLaunchFlare;
            if (launchFlare != null)
            {
                SetPrimaryAction(action, ObjectiveActionKind.LaunchFlare);
                AddUnique((launchFlare.zoneID ?? string.Empty).Trim(), action.ZoneIds);
            }

            var exitName = condition as ConditionExitName;
            if (exitName != null)
            {
                SetPrimaryAction(action, ObjectiveActionKind.Extraction);
                action.ExitName = exitName.exitName ?? string.Empty;
            }

            var exitStatus = condition as ConditionExitStatus;
            if (exitStatus != null)
            {
                SetPrimaryAction(action, ObjectiveActionKind.Extraction);
                if (exitStatus.status != null)
                {
                    for (int i = 0; i < exitStatus.status.Length; i++)
                    {
                        AddUnique(exitStatus.status[i].ToString(), action.ExitStatuses);
                    }
                }
            }

            var inZone = condition as ConditionInZone;
            if (inZone != null && inZone.zoneIds != null)
            {
                for (int i = 0; i < inZone.zoneIds.Length; i++)
                {
                    AddUnique(inZone.zoneIds[i], action.ZoneIds);
                }
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null)
            {
                CollectActionPreview(creator.Conditions, action, visited);
            }

        }

        private static void CollectActionPreview(
            IEnumerable conditions,
            ActionObjectivePreview action,
            HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return;
            }

            foreach (object value in conditions)
            {
                CollectActionPreview(value as Condition, action, visited);
            }
        }

        private static void SetPrimaryAction(ActionObjectivePreview action, ObjectiveActionKind candidate)
        {
            if (action.Kind == ObjectiveActionKind.None ||
                ActionPriority(candidate) > ActionPriority(action.Kind))
            {
                action.Kind = candidate;
            }
        }

        private static int ActionPriority(ObjectiveActionKind kind)
        {
            switch (kind)
            {
                case ObjectiveActionKind.LeaveItemAtLocation:
                case ObjectiveActionKind.PlaceBeacon:
                case ObjectiveActionKind.LaunchFlare:
                    return 2;
                case ObjectiveActionKind.Extraction:
                    return 1;
                default:
                    return 0;
            }
        }

        private static ConditionHit FindHitCondition(Condition condition, HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return null;
            }

            ConditionHit directHit = condition as ConditionHit;
            if (directHit != null)
            {
                return directHit;
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null)
            {
                ConditionHit creatorHit = FindHitCondition(creator.Conditions, visited);
                if (creatorHit != null)
                {
                    return creatorHit;
                }
            }

            return null;
        }

        private static ConditionHit FindHitCondition(IEnumerable conditions, HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return null;
            }

            foreach (object value in conditions)
            {
                ConditionHit hit = FindHitCondition(value as Condition, visited);
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }

        private static CombatObjectivePreview BuildCombatPreview(ConditionHit hit, Condition root)
        {
            var combat = new CombatObjectivePreview
            {
                Target = hit.target ?? string.Empty,
                Distance = hit.distance != null ? hit.distance.value : 0,
                DistanceCompareMethod = hit.distance != null
                    ? hit.distance.compareMethod.ToString()
                    : string.Empty,
                DaytimeFrom = hit.daytime != null ? hit.daytime.from : 0,
                DaytimeTo = hit.daytime != null ? hit.daytime.to : 0,
                // Some quests put oneSessionOnly on the enclosing CounterCreator
                // instead of the nested Kills/Shots condition (for example the
                // three Goons objectives). Preserve either form in the tooltip.
                ResetOnSessionEnd = hit.resetOnSessionEnd ||
                    (root != null && RuntimeApi.Resets(root)),
                InclusiveWeaponModGroups = hit.weaponModsInclusive != null ? hit.weaponModsInclusive.Length : 0,
                ExclusiveWeaponModGroups = hit.weaponModsExclusive != null ? hit.weaponModsExclusive.Length : 0,
                InclusiveEnemyEquipmentGroups = hit.enemyEquipmentInclusive != null ? hit.enemyEquipmentInclusive.Length : 0,
                ExclusiveEnemyEquipmentGroups = hit.enemyEquipmentExclusive != null ? hit.enemyEquipmentExclusive.Length : 0,
                EnemyHealthEffectCount = hit.enemyHealthEffects != null ? hit.enemyHealthEffects.Length : 0
            };

            AddStrings(hit.savageRole, combat.SavageRoles);
            if (hit.bodyPart != null)
            {
                for (int i = 0; i < hit.bodyPart.Length; i++)
                {
                    AddUnique(hit.bodyPart[i].ToString(), combat.BodyParts);
                }
            }
            AddStrings(hit.weapon, combat.WeaponTemplateIds);
            AddStrings(hit.weaponCategories, combat.WeaponCategoryIds);
#if IL2CPP
            AddStrings(hit.weaponCaliber, combat.WeaponCalibers);
#else
            AddReflectedStringArray(hit, "weaponCaliber", combat.WeaponCalibers);
#endif
            AddStringGroups(RuntimeApi.Groups(hit.weaponModsInclusive), combat.WeaponModsInclusive);
            AddStringGroups(RuntimeApi.Groups(hit.weaponModsExclusive), combat.WeaponModsExclusive);
            CollectCombatZoneIds(root, combat.ZoneIds, new HashSet<Condition>());
            CollectEquipmentConditions(
                root,
                combat.PlayerEquipmentConditions,
                new HashSet<Condition>());
            return combat;
        }

        private static bool TryBuildProgressPreview(
            Condition condition,
            out ProgressObjectivePreview preview)
        {
            preview = null;
            ConditionOneTarget oneTarget = condition as ConditionOneTarget;
            if (condition is ConditionSkill)
            {
                preview = CreateProgressPreview(
                    ProgressObjectiveKind.Skill,
                    oneTarget != null ? oneTarget.target : string.Empty,
                    condition);
            }
            else if (condition is ConditionTraderLoyalty)
            {
                preview = CreateProgressPreview(
                    ProgressObjectiveKind.TraderLoyalty,
                    oneTarget != null ? oneTarget.target : string.Empty,
                    condition);
            }
            else if (condition is ConditionTraderStanding)
            {
                preview = CreateProgressPreview(
                    ProgressObjectiveKind.TraderStanding,
                    oneTarget != null ? oneTarget.target : string.Empty,
                    condition);
            }
            else if (string.Equals(
                ConditionTemplateRegistry.GetConditionTypeName(condition),
                "Level",
                StringComparison.OrdinalIgnoreCase))
            {
                preview = CreateProgressPreview(
                    ProgressObjectiveKind.Level,
                    string.Empty,
                    condition);
            }
            else if (string.Equals(
                ConditionTemplateRegistry.GetConditionTypeName(condition),
                "PrestigeLevel",
                StringComparison.OrdinalIgnoreCase))
            {
                // SPT 4.1 exposes PrestigeLevel in quest JSON before every client
                // build necessarily ships a strongly typed Condition subclass.
                preview = CreateProgressPreview(
                    ProgressObjectiveKind.PrestigeLevel,
                    string.Empty,
                    condition);
            }
            else
            {
                ConditionHideoutArea hideout = condition as ConditionHideoutArea;
                if (hideout != null)
                {
                    preview = CreateProgressPreview(
                        ProgressObjectiveKind.HideoutArea,
                        hideout.Area.ToString(),
                        condition);
                    preview.HideoutAreaType = (int)hideout.Area;
                }
            }

            return preview != null;
        }

        private static ProgressObjectivePreview CreateProgressPreview(
            ProgressObjectiveKind kind,
            string targetId,
            Condition condition)
        {
            return new ProgressObjectivePreview
            {
                Kind = kind,
                TargetId = targetId ?? string.Empty,
                CompareMethod = condition.compareMethod.ToString(),
                RequiredValue = condition.value
            };
        }

        private static void CollectEquipmentConditions(
            Condition condition,
            List<ConditionEquipment> destination,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }

            ConditionEquipment equipment = condition as ConditionEquipment;
            if (equipment != null && !destination.Contains(equipment))
            {
                destination.Add(equipment);
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    CollectEquipmentConditions(child, destination, visited);
                }
            }

        }

        private static void CollectCombatZoneIds(
            Condition condition,
            List<string> destination,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }

            var inZone = condition as ConditionInZone;
            if (inZone != null)
            {
                AddStrings(inZone.zoneIds, destination);
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    CollectCombatZoneIds(child, destination, visited);
                }
            }

        }

        private static void AddStrings(string[] source, List<string> destination)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Length; i++)
            {
                AddUnique(source[i], destination);
            }
        }

        private static void AddStringGroups(
            string[][] source,
            List<List<string>> destination)
        {
            if (source == null)
            {
                return;
            }
            for (int groupIndex = 0; groupIndex < source.Length; groupIndex++)
            {
                string[] sourceGroup = source[groupIndex];
                if (sourceGroup == null || sourceGroup.Length == 0)
                {
                    continue;
                }
                var group = new List<string>();
                AddStrings(sourceGroup, group);
                if (group.Count > 0)
                {
                    destination.Add(group);
                }
            }
        }

        private static void AddReflectedStringArray(
            object source,
            string memberName,
            List<string> destination)
        {
            if (source == null)
            {
                return;
            }

            Type type = source.GetType();
            var field = type.GetField(memberName);
            var property = type.GetProperty(memberName);
            var values = field != null
                ? field.GetValue(source) as string[]
                : property != null ? property.GetValue(source, null) as string[] : null;
            AddStrings(values, destination);
        }

        private static bool IsItemCondition(Condition condition)
        {
            string name = condition.GetType().Name;
            return condition is ConditionFindItem ||
                   condition is ConditionHandoverItem ||
                   name == "ConditionCompletableItem" ||
                   name == "ConditionLeaveItemAtLocation" ||
                   name == "ConditionPlaceBeacon" ||
                   name == "ConditionWeaponAssembly";
        }

        private static void AddTargets(Condition condition, List<string> targets)
        {
            if (condition is ConditionOneTarget single)
            {
                AddUnique(single.target, targets);
                return;
            }
            var multiple = condition as ConditionMultipleTargets;
            if (multiple == null || multiple.target == null)
            {
                return;
            }

            for (int i = 0; i < multiple.target.Length; i++)
            {
                string value = multiple.target[i];
                if (!string.IsNullOrEmpty(value) && !targets.Contains(value))
                {
                    targets.Add(value);
                }
            }
        }

        private static bool ContainsMapCondition(Condition condition, HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return false;
            }

            string typeName = condition.GetType().Name;
            if (typeName == "ConditionVisitPlace" ||
                typeName == "ConditionLocationTrigger" ||
                typeName == "ConditionSearchAndDestroy" ||
                typeName == "ConditionLocation" ||
                typeName == "ConditionInZone" ||
                typeName == "ConditionExitName" ||
                typeName == "ConditionLaunchFlare" ||
                condition is ConditionZone)
            {
                return true;
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null && ContainsMapCondition(creator.Conditions, visited))
            {
                return true;
            }

            return false;
        }

        private static bool ContainsMapCondition(IEnumerable values, HashSet<Condition> visited)
        {
            if (values == null)
            {
                return false;
            }

            foreach (object value in values)
            {
                if (ContainsMapCondition(value as Condition, visited))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddMapInternalName(Quest quest, List<string> names)
        {
            string locationId = quest != null && quest.Template != null
                ? quest.Template.LocationId
                : string.Empty;
            AddUnique(locationId, names);
            AddUnique(MapInternalNameFromQuestLocation(locationId), names);
        }

        private static string MapInternalNameFromQuestLocation(string locationId)
        {
            // Quest templates still use legacy location template IDs while Dynamic
            // Maps matches runtime map internal names. Keep both in the candidate list
            // so modded map definitions may match either representation.
            switch (locationId)
            {
                case "55f2d3fd4bdc2d5f408b4567":
                    return "factory4_day";
                case "59fc81d786f774390775787e":
                    return "factory4_night";
                case "56f40101d2720b2a4d8b45d6":
                    return "bigmap";
                case "5704e3c2d2720bac5b8b4567":
                    return "Woods";
                case "5704e4dad2720bb55b8b4567":
                    return "Lighthouse";
                case "5704e554d2720bac5b8b456e":
                    return "Shoreline";
                case "5704e5fad2720bc05b8b4567":
                    return "RezervBase";
                case "5714dbc024597771384a510d":
                    return "Interchange";
                case "5714dc692459777137212e12":
                    return "TarkovStreets";
                case "5b0fc42d86f7744a585f9105":
                    return "laboratory";
                case "653e6760052c01c1c805532f":
                    return "Sandbox";
                case "6733700029c367a3d40b02af":
                    return "Labyrinth";
                default:
                    return string.Empty;
            }
        }

        internal static void AddMapInternalNamesFromDescription(
            string description,
            List<string> names)
        {
            if (string.IsNullOrEmpty(description) || names == null)
            {
                return;
            }

            AddMapNameWhenMentioned(
                description,
                names,
                FactoryMapFromDescription(description),
                "Factory",
                "工厂",
                "工廠",
                "Завод");
            AddMapNameWhenMentioned(description, names, "bigmap", "Customs", "海关", "Таможн");
            AddMapNameWhenMentioned(description, names, "Woods", "Woods", "森林", "Лес");
            AddMapNameWhenMentioned(description, names, "Lighthouse", "Lighthouse", "灯塔", "Маяк");
            AddMapNameWhenMentioned(description, names, "Shoreline", "Shoreline", "海岸线", "Берег");
            AddMapNameWhenMentioned(description, names, "RezervBase", "Reserve", "Rezerv", "储备站", "Резерв");
            AddMapNameWhenMentioned(description, names, "Interchange", "Interchange", "立交桥", "Развязк");
            AddMapNameWhenMentioned(description, names, "TarkovStreets", "Streets of Tarkov", "街区", "Улиц");
            AddMapNameWhenMentioned(description, names, "laboratory", "The Lab", "Laboratory", "实验室", "Лаборатор");
            AddMapNameWhenMentioned(description, names, "Sandbox", "Ground Zero", "中心区", "零号地带", "Эпицентр");
        }

        internal static string FactoryMapFromDescription(string description)
        {
            if (!string.IsNullOrEmpty(description) && Regex.IsMatch(
                description,
                @"(?:\bnight(?:time)?\b|夜(?:晚|间|間|图|圖)?|ноч|nuit|noche|nacht|notte|noite|\bnoc(?:ą|y|i)?\b|gece|야간|밤)",
                RegexOptions.IgnoreCase))
            {
                return "factory4_night";
            }
            return "factory4_day";
        }

        internal static bool TryGetTransitRouteMaps(
            string description,
            out List<string> source,
            out List<string> destination)
        {
            source = new List<string>();
            destination = new List<string>();
            if (string.IsNullOrEmpty(description))
            {
                return false;
            }
            // Require a directional phrase and a single map on each side. Unknown
            // localizations fall back to the map itself, never a guessed reverse exit.
            string[] patterns =
            {
                @"(?:使用|通过|乘坐)(?<source>.+?)(?:的)?(?:转移|中转|过渡)(?:功能|点|区域)?(?:前往|到达?|至)(?<destination>.+)",
                @"从(?<source>.+?)(?:转移到|转移至|前往|到|至)(?<destination>.+)",
                @"\b(?:use|take)\b.*?\b(?:transit|transition)\b.*?\b(?:on|at|from)\s+(?<source>.+?)\s+\bto\s+(?:reach\s+)?(?<destination>.+)",
                @"\bfrom\s+(?<source>.+?)\s+to\s+(?<destination>.+)",
                @"(?:переходом|транзитом)\s+на\s+(?<source>.+?)(?:,\s*)?\s+чтобы\s+(?:попасть|перейти)\s+на\s+(?<destination>.+)",
                @"\b(?:из|с|со)\s+(?<source>.+?)\s+(?:в|на)\s+(?<destination>.+)"
            };
            foreach (string pattern in patterns)
            {
                Match match = Regex.Match(description, pattern, RegexOptions.IgnoreCase);
                if (!match.Success)
                {
                    continue;
                }
                source.Clear();
                destination.Clear();
                AddMapInternalNamesFromDescription(match.Groups["source"].Value, source);
                AddMapInternalNamesFromDescription(match.Groups["destination"].Value, destination);
                if (source.Count == 1 && destination.Count == 1 &&
                    !string.Equals(source[0], destination[0], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            source.Clear();
            destination.Clear();
            return false;
        }

        internal static bool MapDescriptionMatches(string description, IList<string> maps)
        {
            var mentioned = new List<string>();
            AddMapInternalNamesFromDescription(description, mentioned);
            return mentioned.Count == 1 && maps != null && maps.Contains(mentioned[0]);
        }

        private static void AddMapNameWhenMentioned(
            string description,
            List<string> names,
            string internalName,
            params string[] aliases)
        {
            for (int i = 0; i < aliases.Length; i++)
            {
                if (!string.IsNullOrEmpty(aliases[i]) &&
                    ContainsPositiveMapMention(description, aliases[i]))
                {
                    AddUnique(internalName, names);
                    return;
                }
            }
        }

        private static bool ContainsPositiveMapMention(string description, string alias)
        {
            int searchStart = 0;
            while (searchStart < description.Length)
            {
                int index = description.IndexOf(
                    alias,
                    searchStart,
                    StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    return false;
                }

                if (!IsExcludedMapMention(description, index, alias.Length) &&
                    !IsFactoryBuildingPhrase(description, alias, index))
                {
                    return true;
                }
                searchStart = index + alias.Length;
            }
            return false;
        }

        private static bool IsExcludedMapMention(string description, int index, int length)
        {
            int clauseStart = index - 1;
            while (clauseStart >= 0 && "\r\n,，。;；.!！？".IndexOf(description[clauseStart]) < 0)
            {
                clauseStart--;
            }
            string before = description.Substring(clauseStart + 1, index - clauseStart - 1);
            if (Regex.IsMatch(
                before,
                @"(?:\bexcept(?:ing)?|\bexclude(?:d|s|ing)?|\bbut\s+not|\bnot(?:\s+on|\s+in)?|除了?|不包括|排除|避开|非)[^\r\n,，。;；.!！？]*$",
                RegexOptions.IgnoreCase))
            {
                return true;
            }

            int afterStart = index + length;
            int afterLength = Math.Min(16, description.Length - afterStart);
            string after = description.Substring(afterStart, afterLength);
            return Regex.IsMatch(
                after,
                @"^\s*(?:(?:excepted|excluded)\b|除外|以外|之外)",
                RegexOptions.IgnoreCase);
        }

        private static bool IsFactoryBuildingPhrase(string description, string alias, int index)
        {
            if (!string.Equals(alias, "工厂", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(alias, "Factory", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            int afterStart = index + alias.Length;
            int afterLength = Math.Min(16, description.Length - afterStart);
            string after = description.Substring(afterStart, afterLength);
            return Regex.IsMatch(
                after,
                @"^(?:厂房|建筑|仓库|\s+(?:building|warehouse|premises)\b)",
                RegexOptions.IgnoreCase);
        }

        private static void AddMapInternalNames(
            Condition condition,
            List<string> names,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }

            var location = condition as ConditionLocation;
            if (location != null && location.target != null)
            {
                for (int i = 0; i < location.target.Length; i++)
                {
                    AddUnique(location.target[i], names);
                }
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null)
            {
                AddMapInternalNames(creator.Conditions, names, visited);
            }

        }

        private static void AddMapInternalNames(
            IEnumerable conditions,
            List<string> names,
            HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return;
            }

            foreach (object value in conditions)
            {
                AddMapInternalNames(value as Condition, names, visited);
            }
        }

        private static void AddUnique(string value, List<string> values)
        {
            if (string.IsNullOrEmpty(value) ||
                string.Equals(value, "any", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            for (int i = 0; i < values.Count; i++)
            {
                if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            values.Add(value);
        }

        private static string SafeDescription(Condition condition)
        {
            try
            {
                return condition != null ? condition.FormattedDescription ?? string.Empty : string.Empty;
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to format condition description: " + ex.Message);
                return string.Empty;
            }
        }
    }
}
