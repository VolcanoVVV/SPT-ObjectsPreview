using System;
using System.Collections.Generic;
using EFT.Quests;

namespace ObjectsPreview.Conditions
{
    // Spatial targets are zone identifiers, never item templates or visibility dependencies.
    internal static class SpatialObjectiveResolver
    {
        internal static List<string> GetZoneIds(Condition root)
        {
            var zones = new List<string>();
            Collect(root, zones, new HashSet<Condition>());
            return zones;
        }

        private static void Collect(Condition condition, List<string> zones, HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition)) return;
            if (condition is ConditionVisitPlace visit) Add(visit.target, zones);
#if IL2CPP
            if (condition is ConditionLocationTrigger trigger) Add(trigger.target, zones);
            if (condition is ConditionSearchAndDestroy destroy && destroy.target != null)
                foreach (string id in destroy.target) Add(id, zones);
            if (condition is ConditionZone zone && zone.zoneIds != null)
                foreach (string id in zone.zoneIds) Add(id, zones);
#endif
            if (condition is ConditionInZone area && area.zoneIds != null)
                foreach (string id in area.zoneIds) Add(id, zones);
            foreach (Condition child in ConditionTemplateRegistry.DirectChildren(condition))
                Collect(child, zones, visited);
        }

        internal static bool IsSpecificMap(string map)
        {
            return !string.IsNullOrWhiteSpace(map) &&
                !string.Equals(map, "any", StringComparison.OrdinalIgnoreCase);
        }

        // Returns true only for the weaker, explicitly labelled description fallback.
        internal static bool ResolveMaps(string description, IList<string> explicitMaps,
            IList<string> resolvedMaps, List<string> output)
        {
            var selected = SpecificMaps(explicitMaps);
            if (selected.Count == 0) selected = SpecificMaps(resolvedMaps);
            bool inferred = false;
            if (selected.Count == 0)
            {
                ObjectiveClassifier.AddMapInternalNamesFromDescription(description, selected);
                inferred = selected.Count > 0;
            }
            if (selected.Count > 0)
            {
                output.Clear();
                output.AddRange(selected);
            }
            // A task-wide "any" is not proof that a particular VisitPlace exists everywhere.
            output.RemoveAll(map => !IsSpecificMap(map));
            return inferred;
        }

        private static List<string> SpecificMaps(IList<string> maps)
        {
            var result = new List<string>();
            if (maps != null)
                foreach (string map in maps)
                    if (IsSpecificMap(map)) Add(map, result);
            return result;
        }

        private static void Add(string value, List<string> output)
        {
            if (!string.IsNullOrWhiteSpace(value) && !output.Exists(existing =>
                string.Equals(existing, value, StringComparison.OrdinalIgnoreCase))) output.Add(value);
        }
    }
}
