using SPTarkov.Server.Core.Models.Spt.Mod;
using SemVersion = SemanticVersioning.Version;
using SemVersionRange = SemanticVersioning.Range;

namespace ObjectsPreview.Server;

/// <summary>
/// Metadata entry point required by the SPT server mod loader.
/// </summary>
public sealed class ObjectsPreviewModMetadata : IModMetadata
{
    public string ModGuid { get; init; } = "com.volcano.objectspreview";

    public string Name { get; init; } = "Volcano-ObjectsPreview";

    public string Author { get; init; } = "Volcano";

    public List<string>? Contributors { get; init; }

    public SemVersion Version { get; init; } = new("1.0.0");

#if SPT_5_BE
    public SemVersionRange SptVersion { get; init; } = new(">=5.0.0-0 <5.1.0-0");
#else
    public SemVersionRange SptVersion { get; init; } = new("~4.1.0");
#endif

    public bool HasPrepatcher { get; init; }

    public List<string>? Incompatibilities { get; init; }

    public Dictionary<string, SemVersionRange>? ModDependencies { get; init; }

    public string? Url { get; init; }

    public string License { get; init; } = "All Rights Reserved";
}
