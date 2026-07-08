using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Generated baseline resource manifest owned by GF-BUILD and consumed by GF-RESOURCE/GF-VERSION.
/// </summary>
public sealed class BaselineResourceManifest
{
    /// <summary>Baseline manifest schema or format version.</summary>
    [JsonPropertyName("manifest_format_version")]
    public string ManifestFormatVersion { get; init; } = string.Empty;

    /// <summary>Application version targeted by this manifest.</summary>
    [JsonPropertyName("app_version")]
    public string AppVersion { get; init; } = string.Empty;

    /// <summary>Resource manifest version targeted by this manifest.</summary>
    [JsonPropertyName("resource_manifest_version")]
    public string ResourceManifestVersion { get; init; } = string.Empty;

    /// <summary>Immutable build id targeted by this manifest.</summary>
    [JsonPropertyName("build_id")]
    public string BuildId { get; init; } = string.Empty;

    /// <summary>Generated config build id targeted by this manifest.</summary>
    [JsonPropertyName("config_build_id")]
    public string ConfigBuildId { get; init; } = string.Empty;

    /// <summary>Distribution channel targeted by this manifest.</summary>
    [JsonPropertyName("channel")]
    public string Channel { get; init; } = string.Empty;

    /// <summary>Target platform for this manifest.</summary>
    [JsonPropertyName("platform")]
    public string Platform { get; init; } = string.Empty;

    /// <summary>Optional minimum app version required by this manifest.</summary>
    [JsonPropertyName("minimum_app_version")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MinimumAppVersion { get; init; }

    /// <summary>Baseline resource catalog entries.</summary>
    [JsonPropertyName("catalog_entries")]
    public IReadOnlyList<ResourceManifestCatalogEntry> CatalogEntries { get; init; } = [];

    /// <summary>Baseline package entries.</summary>
    [JsonPropertyName("package_entries")]
    public IReadOnlyList<ResourceManifestPackageEntry> PackageEntries { get; init; } = [];
}
