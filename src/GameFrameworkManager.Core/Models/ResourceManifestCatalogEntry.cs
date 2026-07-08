using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Generated baseline manifest catalog row.
/// </summary>
public sealed class ResourceManifestCatalogEntry
{
    /// <summary>Stable framework resource key used by runtime callers.</summary>
    [JsonPropertyName("resource_key")]
    public string ResourceKey { get; init; } = string.Empty;

    /// <summary>Logical resource type used by GF-RESOURCE diagnostics.</summary>
    [JsonPropertyName("logical_type")]
    public string LogicalType { get; init; } = string.Empty;

    /// <summary>Bundled project-local resource path.</summary>
    [JsonPropertyName("baseline_path")]
    public string BaselinePath { get; init; } = string.Empty;

    /// <summary>Expected runtime type label.</summary>
    [JsonPropertyName("expected_type")]
    public string ExpectedType { get; init; } = string.Empty;

    /// <summary>Baseline load mode label.</summary>
    [JsonPropertyName("load_mode")]
    public string LoadMode { get; init; } = string.Empty;

    /// <summary>Baseline cache policy label.</summary>
    [JsonPropertyName("cache_policy")]
    public string CachePolicy { get; init; } = string.Empty;

    /// <summary>Declaration source label.</summary>
    [JsonPropertyName("source")]
    public string Source { get; init; } = string.Empty;

    /// <summary>Package id that owns this bundled entry.</summary>
    [JsonPropertyName("package_id")]
    public string PackageId { get; init; } = string.Empty;

    /// <summary>SHA-256 content hash for the local baseline file.</summary>
    [JsonPropertyName("content_hash")]
    public string ContentHash { get; init; } = string.Empty;

    /// <summary>Local baseline file size in bytes.</summary>
    [JsonPropertyName("size_bytes")]
    public long SizeBytes { get; init; }

    /// <summary>Stable dependency resource keys required by this entry.</summary>
    [JsonPropertyName("dependencies")]
    public IReadOnlyList<string> Dependencies { get; init; } = [];

    /// <summary>True when this entry is required for boot or default flow startup.</summary>
    [JsonPropertyName("required_for_boot")]
    public bool RequiredForBoot { get; init; }
}
