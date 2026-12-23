using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using EFT.Quests;
using Newtonsoft.Json;
using UnityEngine;

namespace ObjectsPreview.Integrations
{
    internal sealed class StaticObjectiveLocation
    {
        internal string MapInternalName { get; set; }

        // Dynamic Maps uses (world X, world Z, world Y) for its map-space Vector3.
        internal Vector3 MapPosition { get; set; }
    }

    internal static class StaticObjectiveLocationProvider
    {
        private const string DataDirectoryName = "data";
        private const string DataFileName = "objective_locations.jsonc";
        private const string LegacyDataFileName = "objective_locations.json";

        private static readonly Dictionary<string, List<StaticObjectiveLocation>> LocationsByObjective =
            new Dictionary<string, List<StaticObjectiveLocation>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<StaticObjectiveLocation>> LocationsByZone =
            new Dictionary<string, List<StaticObjectiveLocation>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<StaticObjectiveLocation>> ServerLocationsByZone =
            new Dictionary<string, List<StaticObjectiveLocation>>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, List<StaticObjectiveLocation>> ServerLocationsByObjective =
            new Dictionary<string, List<StaticObjectiveLocation>>(StringComparer.OrdinalIgnoreCase);

        private static bool _loaded;
        private static int _serverRevision = -1;

        internal static bool TryGetLocations(Condition condition, out List<StaticObjectiveLocation> locations)
        {
            EnsureLoaded();
            locations = new List<StaticObjectiveLocation>();

            var objectiveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var zoneIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectConditionKeys(condition, objectiveIds, zoneIds, new HashSet<Condition>());

            // The server links final quest objective IDs to registered zones. This
            // survives third-party client condition types that omit their zoneId.
            foreach (string objectiveId in objectiveIds)
            {
                AddMatches(ServerLocationsByObjective, objectiveId, locations);
            }

            // Direct zone IDs remain the preferred exact match when available.
            foreach (string zoneId in zoneIds)
            {
                AddMatches(ServerLocationsByZone, zoneId, locations);
            }

            if (locations.Count == 0)
            {
                foreach (string objectiveId in objectiveIds)
                {
                    AddMatches(LocationsByObjective, objectiveId, locations);
                }
            }

            // Prefer exact objective IDs. Zone IDs are a compatibility fallback for
            // wrapper conditions and custom quest condition layouts.
            if (locations.Count == 0)
            {
                foreach (string zoneId in zoneIds)
                {
                    AddMatches(LocationsByZone, zoneId, locations);
                }
            }

            return locations.Count > 0;
        }

        internal static bool TryGetLocationsByZoneIds(
            IList<string> zoneIds,
            out List<StaticObjectiveLocation> locations)
        {
            EnsureLoaded();
            locations = new List<StaticObjectiveLocation>();
            if (zoneIds == null)
            {
                return false;
            }

            for (int i = 0; i < zoneIds.Count; i++)
            {
                AddMatches(ServerLocationsByZone, zoneIds[i], locations);
                AddMatches(LocationsByZone, zoneIds[i], locations);
            }

            return locations.Count > 0;
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                MergeServerLocations();
                return;
            }

            _loaded = true;
            try
            {
                string dataPath = ResolveDataPath();
                if (dataPath == null)
                {
                    ObjectsPreviewPlugin.LogWarning(
                        "Objective location data was not found. Expected: " + GetExpectedDataPath() +
                        ". Static out-of-raid locations are disabled; in-raid live triggers still work.");
                    MergeServerLocations();
                    return;
                }

                // Newtonsoft.Json skips // and /* */ comments by default, so the JSONC
                // file can carry a documentation header without a custom reader.
                var data = JsonConvert.DeserializeObject<LocationDataFile>(File.ReadAllText(dataPath));
                if (data == null || data.Locations == null)
                {
                    MergeServerLocations();
                    return;
                }

                for (int i = 0; i < data.Locations.Count; i++)
                {
                    LocationRecord record = data.Locations[i];
                    string mapInternalName = ToMapInternalName(record.Map);
                    if (string.IsNullOrEmpty(mapInternalName))
                    {
                        continue;
                    }

                    var location = new StaticObjectiveLocation
                    {
                        MapInternalName = mapInternalName,
                        MapPosition = new Vector3(record.X, record.Z, record.Y)
                    };

                    AddToIndex(LocationsByObjective, record.ObjectiveId, location);
                    AddToIndex(LocationsByZone, record.ZoneId, location);
                }

                ObjectsPreviewPlugin.LogDebug(string.Format(
                    "Loaded static objective locations: objectives={0}, zones={1}, source={2}, generated={3}",
                    LocationsByObjective.Count,
                    LocationsByZone.Count,
                    data.Source,
                    data.Generated));
            }
            catch (Exception ex)
            {
                ObjectsPreviewPlugin.LogWarning("Unable to load static objective locations: " + ex);
            }

            MergeServerLocations();
        }

        private static void MergeServerLocations()
        {
            if (!ServerMetadataProvider.TryGetZonesAfter(
                _serverRevision,
                out int revision,
                out List<ServerZoneMetadata> zones))
            {
                return;
            }

            ServerLocationsByZone.Clear();
            ServerLocationsByObjective.Clear();
            for (int i = 0; i < zones.Count; i++)
            {
                ServerZoneMetadata zone = zones[i];
                if (zone == null || string.IsNullOrEmpty(zone.Id) || string.IsNullOrEmpty(zone.Map) ||
                    zone.Position == null)
                {
                    continue;
                }

                AddServerLocation(zone.Id, zone.Map, zone.Position, zone.ObjectiveIds);
                if (zone.Groups != null)
                {
                    for (int groupIndex = 0; groupIndex < zone.Groups.Count; groupIndex++)
                    {
                        ServerZoneBoxMetadata group = zone.Groups[groupIndex];
                        if (group != null && group.Position != null)
                        {
                            AddServerLocation(zone.Id, zone.Map, group.Position, zone.ObjectiveIds);
                        }
                    }
                }
            }

            _serverRevision = revision;
            ObjectsPreviewPlugin.LogDebug(
                "Merged server objective zones into the client location index: " + zones.Count);
        }

        private static void AddServerLocation(
            string zoneId,
            string map,
            ServerTransformMetadata position,
            IList<string> objectiveIds)
        {
            var location = new StaticObjectiveLocation
            {
                MapInternalName = map,
                MapPosition = new Vector3(
                    (float)position.X,
                    (float)position.Z,
                    (float)position.Y)
            };
            AddToIndex(ServerLocationsByZone, zoneId, location);

            if (objectiveIds == null)
            {
                return;
            }

            for (int i = 0; i < objectiveIds.Count; i++)
            {
                AddToIndex(ServerLocationsByObjective, objectiveIds[i], location);
            }
        }

        private static string GetExpectedDataPath()
        {
            string pluginDir = Path.GetDirectoryName(typeof(StaticObjectiveLocationProvider).Assembly.Location);
            return Path.Combine(Path.Combine(pluginDir, DataDirectoryName), DataFileName);
        }

        private static string ResolveDataPath()
        {
            string expected = GetExpectedDataPath();
            if (File.Exists(expected))
            {
                return expected;
            }

            string legacy = Path.Combine(Path.GetDirectoryName(expected), LegacyDataFileName);
            return File.Exists(legacy) ? legacy : null;
        }

        private static void CollectConditionKeys(
            Condition condition,
            HashSet<string> objectiveIds,
            HashSet<string> zoneIds,
            HashSet<Condition> visited)
        {
            if (condition == null || !visited.Add(condition))
            {
                return;
            }

            AddKey(condition.id.ToString(), objectiveIds);

            var location = condition as ConditionLocation;
            if (location != null && location.target != null)
            {
                for (int i = 0; i < location.target.Length; i++)
                {
                    AddKey(location.target[i], zoneIds);
                }
            }

            var oneTarget = condition as ConditionOneTarget;
            if (oneTarget != null)
            {
                AddKey(oneTarget.target, zoneIds);
            }

            var inZone = condition as ConditionInZone;
            if (inZone != null && inZone.zoneIds != null)
            {
                for (int i = 0; i < inZone.zoneIds.Length; i++)
                {
                    AddKey(inZone.zoneIds[i], zoneIds);
                }
            }

#if IL2CPP
            if (condition is ConditionZone zone && zone.zoneIds != null)
                foreach (string id in zone.zoneIds) AddKey(id, zoneIds);
            if (condition is ConditionSearchAndDestroy destroy && destroy.target != null)
                foreach (string id in destroy.target) AddKey(id, zoneIds);
#endif
            AddKey(ReadStringMember(condition, "zoneId"), zoneIds);
            AddKey(ReadStringMember(condition, "zoneID"), zoneIds);
            AddKey(ReadStringMember(condition, "exitName"), zoneIds);

            // LaunchFlare stores its zone in the JSON `target` field, exposed by the
            // client as zoneID. Keep a target fallback for third-party conditions that
            // follow the JSON shape but use a different client-side member name.
            if (string.Equals(condition.GetType().Name, "ConditionLaunchFlare", StringComparison.Ordinal))
            {
                AddKey(ReadStringMember(condition, "target"), zoneIds);
            }

            var creator = condition as ConditionCounterCreator;
            if (creator != null && creator.Conditions != null)
            {
                foreach (Condition child in creator.Conditions)
                {
                    CollectConditionKeys(child, objectiveIds, zoneIds, visited);
                }
            }

        }

        private static string ReadStringMember(object instance, string name)
        {
            Type type = instance.GetType();
            PropertyInfo property = type.GetProperty(
                name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
            if (property != null && property.PropertyType == typeof(string))
            {
                return property.GetValue(instance, null) as string;
            }

            FieldInfo field = type.GetField(
                name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
            return field != null && field.FieldType == typeof(string)
                ? field.GetValue(instance) as string
                : null;
        }

        private static void AddMatches(
            Dictionary<string, List<StaticObjectiveLocation>> index,
            string key,
            List<StaticObjectiveLocation> output)
        {
            key = (key ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(key) || !index.TryGetValue(key, out List<StaticObjectiveLocation> matches))
            {
                return;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                StaticObjectiveLocation candidate = matches[i];
                bool duplicate = false;
                for (int j = 0; j < output.Count; j++)
                {
                    if (string.Equals(output[j].MapInternalName, candidate.MapInternalName, StringComparison.OrdinalIgnoreCase) &&
                        (output[j].MapPosition - candidate.MapPosition).sqrMagnitude < 0.01f)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    output.Add(candidate);
                }
            }
        }

        private static void AddToIndex(
            Dictionary<string, List<StaticObjectiveLocation>> index,
            string key,
            StaticObjectiveLocation location)
        {
            key = (key ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (!index.TryGetValue(key, out List<StaticObjectiveLocation> values))
            {
                values = new List<StaticObjectiveLocation>();
                index[key] = values;
            }

            values.Add(location);
        }

        private static void AddKey(string value, HashSet<string> values)
        {
            value = (value ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(value))
            {
                values.Add(value);
            }
        }

        private static string ToMapInternalName(string map)
        {
            switch ((map ?? string.Empty).ToLowerInvariant())
            {
                case "customs":
                    return "bigmap";
                case "factory":
                    return "factory4_day";
                case "factory4_day":
                    return "factory4_day";
                case "factory4_night":
                    return "factory4_night";
                case "ground-zero":
                    return "Sandbox";
                case "interchange":
                    return "Interchange";
                case "lighthouse":
                    return "Lighthouse";
                case "reserve":
                    return "RezervBase";
                case "shoreline":
                    return "Shoreline";
                case "streets-of-tarkov":
                    return "TarkovStreets";
                case "the-lab":
                    return "laboratory";
                case "woods":
                    return "Woods";
                default:
                    return null;
            }
        }

        private sealed class LocationDataFile
        {
            [JsonProperty("source")]
            public string Source { get; set; }

            [JsonProperty("generated")]
            public string Generated { get; set; }

            [JsonProperty("locations")]
            public List<LocationRecord> Locations { get; set; }
        }

        private sealed class LocationRecord
        {
            [JsonProperty("id")]
            public string ObjectiveId { get; set; }

            [JsonProperty("m")]
            public string Map { get; set; }

            [JsonProperty("zone")]
            public string ZoneId { get; set; }

            [JsonProperty("x")]
            public float X { get; set; }

            [JsonProperty("y")]
            public float Y { get; set; }

            [JsonProperty("z")]
            public float Z { get; set; }
        }
    }
}
