using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

namespace ObjectsPreview.Server;

[Injectable(InjectionType.Singleton)]
public sealed class ObjectsPreviewMetadataService(
    TemplateTable templateTable,
    IServiceProvider serviceProvider,
    JsonUtil jsonUtil)
{
    internal string BuildJson()
    {
        MetadataEnvelope envelope = BuildEnvelope();
        return jsonUtil.Serialize(envelope) ?? "{}";
    }

    internal MetadataEnvelope BuildEnvelope()
    {
        var envelope = new MetadataEnvelope();
        var objectiveIdsByZone = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in templateTable.Quests.OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal))
        {
            var quest = pair.Value;
            var finishConditions = quest.Conditions?.AvailableForFinish ?? [];
            foreach (object condition in finishConditions)
            {
                string rootObjectiveId = ReadString(condition, "Id");
                CollectZoneObjectiveLinks(
                    condition,
                    rootObjectiveId,
                    objectiveIdsByZone,
                    new HashSet<object>(ReferenceEqualityComparer.Instance));
            }

            envelope.Quests.Add(new QuestMetadata
            {
                Id = pair.Key.ToString(),
                TraderId = quest.TraderId.ToString(),
                Map = CanonicalMap(quest.Location)
            });
        }

        envelope.LocationZoneIds.AddRange(objectiveIdsByZone.Keys.OrderBy(id => id, StringComparer.Ordinal));
        var seenZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ZoneSourceBatch batch in ZoneMetadataSourceDiscovery.Collect(serviceProvider))
        {
            int accepted = 0;
            foreach (ZoneSourceRecord zone in batch.Zones)
            {
                string id = zone.Id.Trim();
                string map = CanonicalMap(zone.Map);
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(map) ||
                    !seenZones.Add(map + "\0" + id))
                {
                    continue;
                }

                envelope.Zones.Add(new ZoneMetadata
                {
                    Id = id,
                    Name = zone.Name,
                    Map = map,
                    Type = zone.Type,
                    Source = batch.Name,
                    Position = ConvertTransform(zone.Position),
                    Rotation = ConvertTransform(zone.Rotation),
                    Scale = ConvertTransform(zone.Scale),
                    Groups = zone.Groups.Select(group => new ZoneBoxMetadata
                    {
                        Position = ConvertTransform(group.Position),
                        Rotation = ConvertTransform(group.Rotation),
                        Scale = ConvertTransform(group.Scale)
                    }).ToList(),
                    ObjectiveIds = objectiveIdsByZone.TryGetValue(id, out HashSet<string>? objectiveIds)
                        ? objectiveIds.OrderBy(value => value, StringComparer.Ordinal).ToList()
                        : []
                });
                accepted++;
            }

            if (accepted > 0)
            {
                envelope.Sources.Add(new ZoneSourceMetadata { Name = batch.Name, Count = accepted });
            }
        }

        return envelope;
    }

    private static void CollectZoneObjectiveLinks(
        object condition,
        string rootObjectiveId,
        Dictionary<string, HashSet<string>> objectiveIdsByZone,
        HashSet<object> visited)
    {
        if (condition == null || !visited.Add(condition))
        {
            return;
        }

        string conditionId = ReadString(condition, "Id");
        var objectiveIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddNonEmpty(rootObjectiveId, objectiveIds);
        AddNonEmpty(conditionId, objectiveIds);

        AddZoneValues(ReadMember(condition, "ZoneId"), objectiveIds, objectiveIdsByZone);
        AddZoneValues(ReadMember(condition, "ZoneIds"), objectiveIds, objectiveIdsByZone);
        AddZoneValues(ReadMember(condition, "Zones"), objectiveIds, objectiveIdsByZone);

        string conditionType = ReadString(condition, "ConditionType");
        if (string.Equals(conditionType, "VisitPlace", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "LocationTrigger", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "SearchAndDestroy", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(conditionType, "InZone", StringComparison.OrdinalIgnoreCase))
        {
            AddZoneValues(ReadMember(condition, "Target"), objectiveIds, objectiveIdsByZone);
        }

        if (ReadMember(condition, "ExtensionData") is IDictionary extensionData)
        {
            foreach (DictionaryEntry pair in extensionData)
            {
                string key = Convert.ToString(pair.Key, CultureInfo.InvariantCulture) ?? string.Empty;
                if (string.Equals(key, "zoneId", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "zoneIds", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "zones", StringComparison.OrdinalIgnoreCase))
                {
                    AddZoneValues(pair.Value, objectiveIds, objectiveIdsByZone);
                }
            }
        }

        object? counter = ReadMember(condition, "Counter");
        CollectConditionChildren(
            counter == null ? null : ReadMember(counter, "Conditions"),
            rootObjectiveId,
            objectiveIdsByZone,
            visited);
        CollectConditionChildren(
            ReadMember(condition, "Conditions"),
            rootObjectiveId,
            objectiveIdsByZone,
            visited);
        CollectConditionChildren(
            ReadMember(condition, "ChildConditions"),
            rootObjectiveId,
            objectiveIdsByZone,
            visited);
    }

    private static void CollectConditionChildren(
        object? value,
        string rootObjectiveId,
        Dictionary<string, HashSet<string>> objectiveIdsByZone,
        HashSet<object> visited)
    {
        if (value is not IEnumerable values || value is string)
        {
            return;
        }

        foreach (object child in values)
        {
            if (child != null)
            {
                CollectZoneObjectiveLinks(child, rootObjectiveId, objectiveIdsByZone, visited);
            }
        }
    }

    private static void AddZoneValues(
        object? value,
        HashSet<string> objectiveIds,
        Dictionary<string, HashSet<string>> objectiveIdsByZone)
    {
        if (value == null)
        {
            return;
        }

        // SPT deserializes target (string or string[]) into this non-enumerable
        // wrapper. Treat both variants like their original JSON representation.
        if (value is ListOrT<string> target)
        {
            AddZoneValues(target.Item, objectiveIds, objectiveIdsByZone);
            AddZoneValues(target.List, objectiveIds, objectiveIdsByZone);
            return;
        }

        if (value is JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                AddZoneLink(element.GetString(), objectiveIds, objectiveIdsByZone);
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement child in element.EnumerateArray())
                {
                    AddZoneValues(child, objectiveIds, objectiveIdsByZone);
                }
            }
            return;
        }

        if (value is string text)
        {
            AddZoneLink(text, objectiveIds, objectiveIdsByZone);
            return;
        }

        if (value is IEnumerable values)
        {
            foreach (object child in values)
            {
                AddZoneValues(child, objectiveIds, objectiveIdsByZone);
            }
        }
    }

    private static void AddZoneLink(
        string? zoneId,
        HashSet<string> objectiveIds,
        Dictionary<string, HashSet<string>> objectiveIdsByZone)
    {
        zoneId = (zoneId ?? string.Empty).Trim();
        if (zoneId.Length == 0 || objectiveIds.Count == 0)
        {
            return;
        }

        if (!objectiveIdsByZone.TryGetValue(zoneId, out HashSet<string>? linkedObjectives))
        {
            linkedObjectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            objectiveIdsByZone[zoneId] = linkedObjectives;
        }

        linkedObjectives.UnionWith(objectiveIds);
    }

    private static void AddNonEmpty(string? value, HashSet<string> output)
    {
        value = (value ?? string.Empty).Trim();
        if (value.Length > 0)
        {
            output.Add(value);
        }
    }

    private static object? ReadMember(object instance, string name)
    {
        Type type = instance.GetType();
        PropertyInfo? property = type.GetProperty(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
        if (property != null)
        {
            return property.GetValue(instance);
        }

        FieldInfo? field = type.GetField(
            name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase);
        return field?.GetValue(instance);
    }

    private static string ReadString(object instance, string name)
    {
        return Convert.ToString(ReadMember(instance, name), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static TransformMetadata ConvertTransform(ZoneSourceTransform transform)
    {
        return new TransformMetadata
        {
            X = transform.X,
            Y = transform.Y,
            Z = transform.Z,
            W = transform.W
        };
    }

    private static string CanonicalMap(string? location)
    {
        return (location ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "55f2d3fd4bdc2d5f408b4567" or "factory" or "factory4_day" => "factory4_day",
            "59fc81d786f774390775787e" or "factory4_night" => "factory4_night",
            "56f40101d2720b2a4d8b45d6" or "customs" or "bigmap" => "bigmap",
            "5704e3c2d2720bac5b8b4567" or "woods" => "Woods",
            "5704e4dad2720bb55b8b4567" or "lighthouse" => "Lighthouse",
            "5704e554d2720bac5b8b456e" or "shoreline" => "Shoreline",
            "5704e5fad2720bc05b8b4567" or "reserve" or "rezervbase" => "RezervBase",
            "5714dbc024597771384a510d" or "interchange" => "Interchange",
            "5714dc692459777137212e12" or "streets" or "tarkovstreets" => "TarkovStreets",
            "5b0fc42d86f7744a585f9105" or "lab" or "laboratory" => "laboratory",
            "653e6760052c01c1c805532f" or "ground-zero" or "sandbox" => "Sandbox",
            "sandbox_high" => "Sandbox_high",
            "6733700029c367a3d40b02af" or "labyrinth" => "Labyrinth",
            _ => location?.Trim() ?? string.Empty
        };
    }
}
