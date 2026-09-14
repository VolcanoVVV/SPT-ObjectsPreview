using System.Text.Json.Serialization;

namespace ObjectsPreview.Server;

internal sealed class MetadataEnvelope
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; } = 1;

    [JsonPropertyName("componentVersion")]
    public string ComponentVersion { get; init; } = "1.0.0";

    [JsonPropertyName("generatedUtc")]
    public string GeneratedUtc { get; init; } = DateTime.UtcNow.ToString("O");

    [JsonPropertyName("quests")]
    public List<QuestMetadata> Quests { get; init; } = [];

    // IDs can be known without coordinates (for example built-in achievement triggers).
    [JsonPropertyName("locationZoneIds")]
    public List<string> LocationZoneIds { get; init; } = [];

    [JsonPropertyName("zones")]
    public List<ZoneMetadata> Zones { get; init; } = [];

    [JsonPropertyName("sources")]
    public List<ZoneSourceMetadata> Sources { get; init; } = [];
}

internal sealed class QuestMetadata
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("traderId")]
    public string TraderId { get; init; } = string.Empty;

    [JsonPropertyName("map")]
    public string Map { get; init; } = string.Empty;
}

internal sealed class ZoneMetadata
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("map")]
    public string Map { get; init; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; init; } = string.Empty;

    [JsonPropertyName("position")]
    public TransformMetadata Position { get; init; } = new();

    [JsonPropertyName("rotation")]
    public TransformMetadata Rotation { get; init; } = new();

    [JsonPropertyName("scale")]
    public TransformMetadata Scale { get; init; } = new();

    [JsonPropertyName("groups")]
    public List<ZoneBoxMetadata> Groups { get; init; } = [];

    [JsonPropertyName("objectiveIds")]
    public List<string> ObjectiveIds { get; init; } = [];
}

internal sealed class ZoneSourceMetadata
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("count")]
    public int Count { get; init; }
}

internal sealed class ZoneBoxMetadata
{
    [JsonPropertyName("position")]
    public TransformMetadata Position { get; init; } = new();

    [JsonPropertyName("rotation")]
    public TransformMetadata Rotation { get; init; } = new();

    [JsonPropertyName("scale")]
    public TransformMetadata Scale { get; init; } = new();
}

internal sealed class TransformMetadata
{
    [JsonPropertyName("x")]
    public double X { get; init; }

    [JsonPropertyName("y")]
    public double Y { get; init; }

    [JsonPropertyName("z")]
    public double Z { get; init; }

    [JsonPropertyName("w")]
    public double W { get; init; }
}
