namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain GF-BUILD input row used to assemble the baseline resource manifest.
/// </summary>
public sealed class ResourceManifestCatalogEntryDefinition
{
    /// <summary>Stable framework resource key used by runtime callers.</summary>
    public string ResourceKey { get; init; } = string.Empty;

    /// <summary>Logical resource type such as scene, ui, config, audio, prefab, or generic.</summary>
    public string LogicalType { get; init; } = "generic";

    /// <summary>Bundled Godot project path. Only local res:// paths are accepted.</summary>
    public string BaselinePath { get; init; } = string.Empty;

    /// <summary>Expected resource type label used by diagnostics.</summary>
    public string ExpectedType { get; init; } = "Resource";

    /// <summary>Baseline load mode label.</summary>
    public string LoadMode { get; init; } = "synchronous";

    /// <summary>Baseline cache policy label.</summary>
    public string CachePolicy { get; init; } = "none";

    /// <summary>Declaration source label.</summary>
    public string Source { get; init; } = "built_in";

    /// <summary>Package id that owns this bundled entry.</summary>
    public string PackageId { get; init; } = string.Empty;

    /// <summary>Stable dependency resource keys required by this entry.</summary>
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    /// <summary>True when this entry is required for boot or default flow startup.</summary>
    public bool RequiredForBoot { get; init; }
}
