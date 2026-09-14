using System.Collections.Generic;
using EFT.Quests;

namespace ObjectsPreview.Models
{
    internal enum ObjectivePreviewKind
    {
        Info,
        Item,
        Map,
        Action,
        Kill,
        Shot,
        WeaponAssembly,
        Progress,
        Quest,
        Arena,
        Special,
        Sell,
        Status
    }

    internal enum ObjectiveActionKind
    {
        None,
        LeaveItemAtLocation,
        PlaceBeacon,
        LaunchFlare,
        Extraction
    }

    internal sealed class ActionObjectivePreview
    {
        internal ObjectiveActionKind Kind;
        internal float DurationSeconds;
        internal string ExitName;
        internal readonly List<string> ExitStatuses = new List<string>();
        internal readonly List<string> ZoneIds = new List<string>();
    }

    internal sealed class CombatObjectivePreview
    {
        internal string Target;
        internal int Distance;
        internal string DistanceCompareMethod;
        internal int DaytimeFrom;
        internal int DaytimeTo;
        internal bool ResetOnSessionEnd;
        internal int InclusiveWeaponModGroups;
        internal int ExclusiveWeaponModGroups;
        internal int InclusiveEnemyEquipmentGroups;
        internal int ExclusiveEnemyEquipmentGroups;
        internal int EnemyHealthEffectCount;
        internal readonly List<string> SavageRoles = new List<string>();
        internal readonly List<string> BodyParts = new List<string>();
        internal readonly List<string> WeaponTemplateIds = new List<string>();
        internal readonly List<string> WeaponCategoryIds = new List<string>();
        internal readonly List<string> WeaponCalibers = new List<string>();
        internal readonly List<List<string>> WeaponModsInclusive = new List<List<string>>();
        internal readonly List<List<string>> WeaponModsExclusive = new List<List<string>>();
        internal readonly List<string> ZoneIds = new List<string>();
        internal readonly List<ConditionEquipment> PlayerEquipmentConditions =
            new List<ConditionEquipment>();
    }

    internal enum ProgressObjectiveKind
    {
        Skill,
        TraderLoyalty,
        TraderStanding,
        HideoutArea,
        Level,
        PrestigeLevel
    }

    internal sealed class ProgressObjectivePreview
    {
        internal ProgressObjectiveKind Kind;
        internal string TargetId;
        internal string CompareMethod;
        internal double RequiredValue;
        internal int HideoutAreaType;
    }

    internal sealed class SellObjectivePreview
    {
        internal string TraderId;
        internal int AcceptedTemplateCount;
        internal readonly List<string> AcceptedTemplateIds = new List<string>();
    }

    internal sealed class QuestObjectivePreview
    {
        internal string TargetQuestId;
        internal int AvailableAfterSeconds;
        internal readonly List<string> RequiredStatuses = new List<string>();
    }

    internal enum QuestFailureRuleKind
    {
        UseItem,
        Kill,
        ExitStatus
    }

    internal sealed class QuestFailureRulePreview
    {
        internal QuestFailureRuleKind Kind;
        internal int RequiredCount;
        internal string Target;
        internal readonly List<string> TargetIds = new List<string>();
        internal readonly List<string> SavageRoles = new List<string>();
        internal readonly List<string> MapInternalNames = new List<string>();
        internal readonly List<string> ExitStatuses = new List<string>();
    }

    internal sealed class QuestFailurePreview
    {
        internal readonly List<QuestFailureRulePreview> Rules =
            new List<QuestFailureRulePreview>();
    }

    internal sealed class ArenaPlacementRequirement
    {
        internal bool IsTeamPlacement;
        internal string CompareMethod;
        internal double RequiredPlace;
    }

    internal sealed class ArenaObjectivePreview
    {
        internal readonly List<string> GameModes = new List<string>();
        internal readonly List<ArenaPlacementRequirement> Placements =
            new List<ArenaPlacementRequirement>();
    }

    internal enum SpecialObjectiveKind
    {
        UnderArtilleryFire,
        GlobalVariableValue
    }

    internal sealed class SpecialObjectivePreview
    {
        internal SpecialObjectiveKind Kind;
        internal string TargetId;
        internal string CompareMethod;
        internal double RequiredValue;
    }

    internal sealed class StatusEffectRequirement
    {
        internal string TimeCompareMethod;
        internal int TimeSeconds;
        internal string HydrationCompareMethod;
        internal int HydrationValue;
        internal string EnergyCompareMethod;
        internal int EnergyValue;
        internal readonly List<string> BodyParts = new List<string>();
        internal readonly List<string> Effects = new List<string>();
    }

    internal sealed class StatusTimeRequirement
    {
        internal string CompareMethod;
        internal double Seconds;
    }

    internal sealed class StatusObjectivePreview
    {
        internal readonly List<StatusEffectRequirement> Effects =
            new List<StatusEffectRequirement>();
        internal readonly List<string> BuffIds = new List<string>();
        internal readonly List<StatusTimeRequirement> Times =
            new List<StatusTimeRequirement>();
        internal readonly List<string> BodyParts = new List<string>();
    }

    internal sealed class ObjectivePreviewModel
    {
        internal bool LocationMapInferred;
        internal ObjectivePreviewKind Kind;
        internal string QuestId;
        internal string ConditionId;
        internal string Description;
        internal int RequiredCount;
        internal bool FoundInRaid;
        internal bool HiddenByVisibilityCondition;
        internal CombatObjectivePreview Combat;
        internal ActionObjectivePreview Action;
        internal ProgressObjectivePreview Progress;
        internal QuestObjectivePreview Quest;
        internal ArenaObjectivePreview Arena;
        internal SpecialObjectivePreview Special;
        internal SellObjectivePreview Sell;
        internal StatusObjectivePreview Status;
        internal QuestFailurePreview Failure;
        internal ObjectiveConditionComposition Composition;
        internal bool DescriptionMentionsUnstructuredArea;
        internal WeaponBuildRecommendation WeaponBuild;
        internal readonly List<string> ItemTemplateIds = new List<string>();
        internal readonly List<string> MapInternalNames = new List<string>();
    }

    internal sealed class WeaponBuildRecommendation
    {
        internal string QuestId;
        internal string ConditionId;
        internal string Name;
        internal string WeaponTemplateId;
        internal readonly List<string> RequiredParts = new List<string>();
    }
}
