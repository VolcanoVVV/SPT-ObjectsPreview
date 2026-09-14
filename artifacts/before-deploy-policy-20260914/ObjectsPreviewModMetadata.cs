using SPTarkov.Server.Core.Models.Spt.Mod;
using SemVersion = SemanticVersioning.Version;
using SemVersionRange = SemanticVersioning.Range;

namespace ObjectsPreview.Server;

/// <summary>
/// Metadata entry point required by the SPT 4.x server mod loader.
/// </summary>
public sealed class ObjectsPreviewModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.volcano.objectspreview";

    public string Name { get; init; } = "ObjectsPreview Server Companion";

    public string Author { get; init; } = "Volcano";

    public List<string>? Contributors { get; init; }

    public SemVersion Version { get; init; } = new("0.26.2");

    public SemVersionRange SptVersion { get; init; } = new("~4.1.0");

    public bool HasPrepatcher { get; init; }

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemVersionRange>? ModDependencies { get; init; }

    public string? Url { get; init; }

    public string License { get; init; } = "All Rights Reserved";
}
