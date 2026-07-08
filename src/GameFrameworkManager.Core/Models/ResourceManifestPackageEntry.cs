using System.Text.Json.Serialization;

namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Generated baseline manifest package row.
/// </summary>
public sealed class ResourceManifestPackageEntry
{
    /// <summary>Stable package id.</summary>
    [JsonPropertyName("package_id")]
    public string PackageId { get; init; } = string.Empty;

    /// <summary>True when the package is bundled with the build baseline.</summary>
    [JsonPropertyName("baseline")]
    public bool Baseline { get; init; } = true;

    /// <summary>Number of catalog entries in the package.</summary>
    [JsonPropertyName("resource_count")]
    public int ResourceCount { get; init; }

    /// <summary>Total local file size for package entries.</summary>
    [JsonPropertyName("size_bytes")]
    public long SizeBytes { get; init; }

    /// <summary>Deterministic hash over package entry identities and content hashes.</summary>
    [JsonPropertyName("content_hash")]
    public string ContentHash { get; init; } = string.Empty;
}
