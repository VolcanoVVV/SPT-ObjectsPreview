using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
#if IL2CPP
using Il2CppSystem.Threading.Tasks;
using QuestListItem = EFT.UI.QuestListItemView;
#else
using System.Threading.Tasks;
#endif
using BepInEx.Bootstrap;
using Comfort.Common;
using EFT;
using EFT.Quests;
using EFT.Trading;
using EFT.UI;
using EFT.UI.Screens;
using ObjectsPreview.Conditions;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal static partial class DynamicMapsBridge
    {
        private static bool TryResolvePositions(
            Quest quest,
            Condition condition,
            IList<string> mapInternalNames,
            out List<ResolvedPosition> positions,
            out string message)
        {
            positions = new List<ResolvedPosition>();
            message = string.Empty;

            Type questUtils = DynamicMapsApi.QuestUtils;
            MethodInfo getPositions = questUtils != null
                ? DynamicMapsApi.Method(questUtils, "GetPositionsForCondition")
                : null;
            if (getPositions != null && IsInRaid)
            {
                try
                {
                    string raidMapName = GetCurrentRaidMapInternalName();
                    string questName = quest != null && quest.Template != null ? quest.Template.Name : string.Empty;
                    string description = condition != null ? condition.FormattedDescription : string.Empty;
                    var values = getPositions.Invoke(null, new object[] { condition, questName, description }) as IEnumerable;
                    if (values != null)
                    {
                        foreach (object value in values)
                        {
                            if (value is Vector3 position && !ContainsPosition(positions, position, null))
                            {
                                positions.Add(new ResolvedPosition(position, raidMapName, false));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Runtime triggers can be unavailable while the raid is initializing.
                    // Continue with the static catalog.
                    ObjectsPreviewPlugin.LogDebug("Runtime quest coordinates unavailable: " + ex.Message);
                }
            }

            if (positions.Count > 0)
            {
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved {0} live position(s) for condition {1} ({2}).",
                    positions.Count,
                    condition != null ? condition.id.ToString() : "null",
                    condition != null ? condition.GetType().Name : "null"));
                return true;
            }

            // ExitName stores the game's internal extraction id. Outside a raid the
            // live resolver has no ExfiltrationController, but Dynamic Maps still has
            // the extraction markers in its map definition. Resolve the corresponding
            // marker so these objectives focus the named exit, not only the map.
            if (TryResolveExtractionMarker(
                condition,
                mapInternalNames,
                out ResolvedPosition extractionPosition))
            {
                positions.Add(extractionPosition);
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved Dynamic Maps extraction marker for condition {0} on {1}.",
                    condition != null ? condition.id.ToString() : "null",
                    extractionPosition.MapInternalName));
                return true;
            }

            // Transit quest conditions usually contain only an ExitStatus=Transit
            // and their source map. The destination is present in the localized
            // objective text, while Dynamic Maps keeps the actual out-of-raid transit
            // positions as static markers. Resolve that marker so a click focuses the
            // route itself instead of merely opening the source map.
            if (TryResolveTransitMarker(
                condition,
                mapInternalNames,
                out ResolvedPosition transitPosition))
            {
                positions.Add(transitPosition);
                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved Dynamic Maps transit marker for condition {0} on {1}.",
                    condition != null ? condition.id.ToString() : "null",
                    transitPosition.MapInternalName));
                return true;
            }

            if (StaticObjectiveLocationProvider.TryGetLocations(
                condition,
                out List<StaticObjectiveLocation> staticLocations))
            {
                for (int i = 0; i < staticLocations.Count; i++)
                {
                    StaticObjectiveLocation location = staticLocations[i];
                    if (!ContainsPosition(positions, location.MapPosition, location.MapInternalName))
                    {
                        positions.Add(new ResolvedPosition(
                            location.MapPosition,
                            location.MapInternalName,
                            true));
                    }
                }

                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Resolved {0} static position(s) for condition {1} ({2}).",
                    positions.Count,
                    condition != null ? condition.id.ToString() : "null",
                    condition != null ? condition.GetType().Name : "null"));
                return positions.Count > 0;
            }

            // Preserve all existing live/static point candidates. Spatial targets
            // without catalog entries can additionally use persisted scene geometry.
            List<string> spatialIds = Conditions.SpatialObjectiveResolver.GetZoneIds(condition);
            if (spatialIds.Count > 0 && AreaGeometryProvider.TryResolveAll(
                spatialIds, mapInternalNames, out List<ObjectiveAreaPreview> learnedAreas))
            {
                foreach (ObjectiveAreaPreview area in learnedAreas)
                    positions.Add(new ResolvedPosition(area.MapCenter, area.MapInternalName, true));
                return positions.Count > 0;
            }

            ObjectsPreviewPlugin.LogDebug(string.Format(
                "No positions resolved for condition {0} ({1}); live resolver {2}, static catalog has no entry.",
                condition != null ? condition.id.ToString() : "null",
                condition != null ? condition.GetType().Name : "null",
                getPositions != null ? "available but returned nothing" : "unavailable"));

            message = "暂无坐标收录，请在战局中查看";
            return false;
        }

        internal static List<ObjectiveMapPreviewPoint> GetObjectivePreviewPoints(
            Quest quest, Condition condition, IList<string> maps)
        {
            var points = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || !TryResolvePositions(quest, condition, maps,
                out List<ResolvedPosition> positions, out _)) return points;
            for (int i = 0; i < positions.Count; i++)
            {
                ResolvedPosition position = positions[i];
                // Never draw a live coordinate on a guessed map from another raid.
                if (string.IsNullOrEmpty(position.MapInternalName)) continue;
                points.Add(new ObjectiveMapPreviewPoint
                {
                    MapInternalName = position.MapInternalName,
                    MapPosition = position.MapPosition,
                    Name = positions.Count > 1 ? "任务位置 " + (i + 1) + "/" + positions.Count : "任务位置"
                });
            }
            return points;
        }

        internal static List<ObjectiveMapPreviewPoint> GetExtractionPreviewPoints(
            Condition condition, IList<string> maps)
        {
            var empty = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || maps == null || maps.Count == 0) return empty;
            try
            {
                var exits = new List<string>();
                CollectExitNames(condition, exits, new HashSet<Condition>());
                IEnumerable definitions = DynamicMapsApi.Definitions(GetMapScreen(), Time.frameCount);
                return ExtractionPreviewProvider.CollectWithDescription(
                    definitions,
                    maps,
                    exits,
                    condition.FormattedDescription);
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug("Unable to prepare extraction previews: " + ex.Message);
                return empty;
            }
        }

        internal static List<ObjectiveMapPreviewPoint> GetTravelPreviewPoints(
            Condition condition, IList<string> maps)
        {
            var points = new List<ObjectiveMapPreviewPoint>();
            if (!IsAvailable || condition == null || maps == null || maps.Count == 0)
            {
                return points;
            }

            var exitStatuses = new List<string>();
            CollectExitStatuses(condition, exitStatuses, new HashSet<Condition>());
            bool allowsTransit = exitStatuses.Exists(status => string.Equals(
                status,
                "Transit",
                StringComparison.OrdinalIgnoreCase));

            // A mixed Survived + Transit condition accepts an ordinary extraction
            // as well as a map transfer.  Previously the presence of Transit alone
            // selected the transit-only branch and discarded every Extract marker.
            if (ShouldIncludeOrdinaryExtractionMarkers(exitStatuses))
            {
                points.AddRange(GetExtractionPreviewPoints(condition, maps));
            }

            // Transit markers require a directed route in the localized objective.
            // For a mixed generic objective the ordinary extracts above remain useful
            // even when no destination is named; for Transit-only objectives we still
            // avoid pretending that every ordinary extract satisfies the condition.
            if (allowsTransit &&
                TryResolveTransitMarker(condition, maps, out ResolvedPosition transit))
            {
                bool duplicate = points.Exists(point =>
                    string.Equals(
                        point.MapInternalName,
                        transit.MapInternalName,
                        StringComparison.OrdinalIgnoreCase) &&
                    (point.MapPosition - transit.MapPosition).sqrMagnitude < 0.01f);
                if (!duplicate)
                {
                    points.Add(new ObjectiveMapPreviewPoint
                    {
                        MapInternalName = transit.MapInternalName,
                        Name = "任务转移点",
                        MapPosition = transit.MapPosition
                    });
                }
            }
            return points;
        }

        internal static bool ShouldIncludeOrdinaryExtractionMarkers(
            IList<string> exitStatuses)
        {
            if (exitStatuses == null || exitStatuses.Count == 0)
            {
                return true;
            }
            for (int i = 0; i < exitStatuses.Count; i++)
            {
                if (!string.Equals(
                    exitStatuses[i],
                    "Transit",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TryResolveExtractionMarker(
            Condition condition,
            IList<string> mapInternalNames,
            out ResolvedPosition position)
        {
            position = null;
            var exitNames = new List<string>();
            CollectExitNames(condition, exitNames, new HashSet<Condition>());
            if (exitNames.Count == 0 || mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            try
            {
                IEnumerable mapDefs = DynamicMapsApi.Definitions(GetMapScreen(), Time.frameCount);
                if (mapDefs == null)
                {
                    return false;
                }

                foreach (object mapDef in mapDefs)
                {
                    if (!MapMatches(mapDef, mapInternalNames))
                    {
                        continue;
                    }
                    string mapName = ReadFirstMapInternalName(mapDef);
                    IEnumerable markers = DynamicMapsApi.Property(mapDef.GetType(), "StaticMarkers")
                        ?.GetValue(mapDef, null) as IEnumerable;
                    if (markers == null)
                    {
                        continue;
                    }
                    foreach (object marker in markers)
                    {
                        if (marker == null || !string.Equals(
                            DynamicMapsApi.Property(marker.GetType(), "Category")
                                ?.GetValue(marker, null) as string,
                            "Extract",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        string markerText = DynamicMapsApi.Property(marker.GetType(), "Text")
                            ?.GetValue(marker, null) as string ?? string.Empty;
                        if (!AnyExitMatchesMarkerWithDescription(
                            exitNames,
                            markerText,
                            condition != null ? condition.FormattedDescription : null))
                        {
                            continue;
                        }
                        PropertyInfo positionProperty = DynamicMapsApi.Property(marker.GetType(), "Position");
                        if (positionProperty != null &&
                            positionProperty.GetValue(marker, null) is Vector3 markerPosition)
                        {
                            position = new ResolvedPosition(markerPosition, mapName, true);
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve a Dynamic Maps extraction marker: " + ex.Message);
            }
            return false;
        }

        private static void CollectExitNames(
            Condition condition,
            List<string> names,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }
            ConditionExitName exitName = condition as ConditionExitName;
            if (exitName != null && !string.IsNullOrEmpty(exitName.exitName) &&
                !names.Contains(exitName.exitName))
            {
                names.Add(exitName.exitName);
            }
            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null)
            {
                CollectExitNames(creator.Conditions, names, visited);
            }
        }

        private static void CollectExitNames(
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
                CollectExitNames(value as Condition, names, visited);
            }
        }

        internal static bool AnyExitMatchesMarker(IList<string> exitNames, string markerText)
        {
            return AnyExitMatchesMarkerWithDescription(exitNames, markerText, null);
        }

        internal static bool AnyExitMatchesMarkerWithDescription(
            IList<string> exitNames,
            string markerText,
            string description)
        {
            string normalizedMarker = NormalizeMarkerText(markerText);
            for (int i = 0; i < exitNames.Count; i++)
            {
                string[] aliases = ExtractionMarkerAliases(exitNames[i]);
                for (int aliasIndex = 0; aliasIndex < aliases.Length; aliasIndex++)
                {
                    string alias = aliases[aliasIndex];
                    if (MarkerTextEquals(normalizedMarker, alias) ||
                        MarkerTextEquals(normalizedMarker, SafeLocalizeMarkerName(alias)))
                    {
                        return true;
                    }
                }
            }

            // Unknown/modded exit IDs can still be matched without an adapter when
            // both the objective and Dynamic Maps expose the same localized label.
            // Compare the full marker and its qualifier-free stem against prose.
            string normalizedDescription = NormalizeMarkerText(description);
            string normalizedStem = NormalizeMarkerText(MarkerTextStem(markerText));
            if (!string.IsNullOrEmpty(normalizedDescription) &&
                ((!string.IsNullOrEmpty(normalizedMarker) && normalizedDescription.Contains(normalizedMarker)) ||
                 (!string.IsNullOrEmpty(normalizedStem) && normalizedDescription.Contains(normalizedStem))))
            {
                return true;
            }
            return false;
        }

        private static string MarkerTextStem(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }
            int cut = value.IndexOfAny(new[] { '(', '（', '[', '【' });
            return cut > 0 ? value.Substring(0, cut).Trim() : value;
        }

        private static bool MarkerTextEquals(string normalizedMarker, string candidate)
        {
            return !string.IsNullOrEmpty(normalizedMarker) &&
                string.Equals(
                    normalizedMarker,
                    NormalizeMarkerText(candidate),
                    StringComparison.OrdinalIgnoreCase);
        }

        private static string SafeLocalizeMarkerName(string value)
        {
            try
            {
                string localized = value.Localized(null);
                return string.IsNullOrEmpty(localized) ? value : localized;
            }
            catch
            {
                return value;
            }
        }

        private static string NormalizeMarkerText(string value)
        {
            return (value ?? string.Empty)
                .Replace(" ", string.Empty)
                .Replace("-", string.Empty)
                .Replace("_", string.Empty)
                .Replace("(", string.Empty)
                .Replace(")", string.Empty)
                .Trim()
                .ToLowerInvariant();
        }

        private static string[] ExtractionMarkerAliases(string exitName)
        {
            switch ((exitName ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "e9_sniper": return new[] { "Klimov Street (Flare)" };
                case "south v-ex": return new[] { "Bridge V-Ex" };
                case "dorms v-ex": return new[] { "Dorms V-Ex" };
                case "pp exfil": return new[] { "Power Station V-Ex" };
                case "e7_car": return new[] { "Primorsky Ave Taxi V-Ex" };
                case "sandbox_vexit": return new[] { "Police Cordon V-Ex" };
                case "alpinist": return new[] { "Cliff Descent" };
                case "gate_o": return new[] { "Courtyard Gate" };
                case "customs_sniper_exit": return new[]
                {
                    "Railroad Passage (Flare)",
                    "铁路通道（信号棒）",
                    "铁路通道（信号弹）"
                };
                default: return new[] { exitName };
            }
        }

        private static bool TryResolveTransitMarker(
            Condition condition,
            IList<string> mapInternalNames,
            out ResolvedPosition position)
        {
            position = null;
            if (!ContainsTransitStatus(condition, new HashSet<Condition>()) ||
                mapInternalNames == null || mapInternalNames.Count == 0)
            {
                return false;
            }

            try
            {
                IEnumerable mapDefs = DynamicMapsApi.Definitions(GetMapScreen(), Time.frameCount);
                if (mapDefs == null)
                {
                    return false;
                }

                string description = condition != null
                    ? condition.FormattedDescription ?? string.Empty
                    : string.Empty;
                if (!ObjectiveClassifier.TryGetTransitRouteMaps(
                    description, out _, out _))
                {
                    return false;
                }
                foreach (object mapDef in mapDefs)
                {
                    if (!MapMatches(mapDef, mapInternalNames))
                    {
                        continue;
                    }

                    string sourceMapName = ReadFirstMapInternalName(mapDef);
                    IEnumerable markers = DynamicMapsApi.Property(mapDef.GetType(), "StaticMarkers")
                        ?.GetValue(mapDef, null) as IEnumerable;
                    if (markers == null)
                    {
                        continue;
                    }

                    foreach (object marker in markers)
                    {
                        if (marker == null || !string.Equals(
                            DynamicMapsApi.Property(marker.GetType(), "Category")
                                ?.GetValue(marker, null) as string,
                            "Transit",
                            StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        PropertyInfo positionProperty = DynamicMapsApi.Property(
                            marker.GetType(),
                            "Position");
                        if (positionProperty == null ||
                            !(positionProperty.GetValue(marker, null) is Vector3 markerPosition))
                        {
                            continue;
                        }

                        string markerText = DynamicMapsApi.Property(marker.GetType(), "Text")
                            ?.GetValue(marker, null) as string ?? string.Empty;
                        var candidate = new ResolvedPosition(
                            markerPosition,
                            sourceMapName,
                            true);
                        if (TransitMarkerMatchesDescription(markerText, description))
                        {
                            position = candidate;
                            return true;
                        }
                    }
                }

            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogDebug(
                    "Unable to resolve a Dynamic Maps transit marker: " + ex.Message);
            }
            return false;
        }

        private static bool ContainsTransitStatus(
            Condition condition,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return false;
            }

            ConditionExitStatus exitStatus = condition as ConditionExitStatus;
            if (exitStatus != null && exitStatus.status != null)
            {
                for (int i = 0; i < exitStatus.status.Length; i++)
                {
                    if (string.Equals(
                        exitStatus.status[i].ToString(),
                        "Transit",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator != null && ContainsTransitStatus(creator.Conditions, visited))
            {
                return true;
            }
            return false;
        }

        private static void CollectExitStatuses(
            Condition condition,
            List<string> statuses,
            HashSet<Condition> visited)
        {
            if (condition == null || statuses == null || !visited.Add(condition))
            {
                return;
            }

            ConditionExitStatus exitStatus = condition as ConditionExitStatus;
            if (exitStatus != null && exitStatus.status != null)
            {
                for (int i = 0; i < exitStatus.status.Length; i++)
                {
                    string value = exitStatus.status[i].ToString();
                    if (!statuses.Exists(existing => string.Equals(
                        existing,
                        value,
                        StringComparison.OrdinalIgnoreCase)))
                    {
                        statuses.Add(value);
                    }
                }
            }

            ConditionCounterCreator creator = condition as ConditionCounterCreator;
            if (creator == null || creator.Conditions == null)
            {
                return;
            }
            foreach (Condition child in creator.Conditions)
            {
                CollectExitStatuses(child, statuses, visited);
            }
        }

        private static bool ContainsTransitStatus(
            IEnumerable conditions,
            HashSet<Condition> visited)
        {
            if (conditions == null)
            {
                return false;
            }
            foreach (object value in conditions)
            {
                if (ContainsTransitStatus(value as Condition, visited))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ReadFirstMapInternalName(object mapDef)
        {
            IEnumerable names = mapDef != null
                ? DynamicMapsApi.Property(mapDef.GetType(), "MapInternalNames")
                    ?.GetValue(mapDef, null) as IEnumerable
                : null;
            if (names != null)
            {
                foreach (object value in names)
                {
                    if (value is string name && !string.IsNullOrEmpty(name))
                    {
                        return name;
                    }
                }
            }
            return null;
        }

        private static bool TransitMarkerMatchesDescription(
            string markerText,
            string description)
        {
            if (string.IsNullOrEmpty(markerText) || string.IsNullOrEmpty(description))
            {
                return false;
            }

            string destination = markerText;
            const string prefix = "Transit to ";
            if (destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                destination = destination.Substring(prefix.Length);
            }

            return ObjectiveClassifier.TryGetTransitRouteMaps(
                description, out _, out List<string> destinations) &&
                ObjectiveClassifier.MapDescriptionMatches(destination, destinations);
        }

        private static bool ContainsPosition(
            List<ResolvedPosition> positions,
            Vector3 candidate,
            string mapInternalName)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if ((positions[i].MapPosition - candidate).sqrMagnitude < 0.01f &&
                    (string.IsNullOrEmpty(mapInternalName) ||
                     string.Equals(positions[i].MapInternalName, mapInternalName, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class ResolvedPosition
        {
            internal ResolvedPosition(Vector3 mapPosition, string mapInternalName, bool isStatic)
            {
                MapPosition = mapPosition;
                MapInternalName = mapInternalName;
                IsStatic = isStatic;
            }

            internal Vector3 MapPosition { get; }

            internal string MapInternalName { get; }

            internal bool IsStatic { get; }
        }
    }
}
