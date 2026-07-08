namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic result returned by GF-BUILD baseline resource manifest generation.
/// </summary>
public sealed class ResourceManifestGenerationResult
{
    /// <summary>Generation outcome.</summary>
    public ResourceManifestGenerationStatus Status { get; init; } = ResourceManifestGenerationStatus.InvalidProfile;

    /// <summary>True when the manifest file was written by this operation.</summary>
    public bool Changed { get; init; }

    /// <summary>Repository-relative output path when path validation succeeded.</summary>
    public string OutputPath { get; init; } = string.Empty;

    /// <summary>Generated JSON text when metadata was created or already matched.</summary>
    public string Json { get; init; } = string.Empty;

    /// <summary>Generated manifest model when generation succeeded.</summary>
    public BaselineResourceManifest? Manifest { get; init; }

    /// <summary>Sanitized generation issues.</summary>
    public IReadOnlyList<ResourceManifestGenerationIssue> Issues { get; init; } = [];

    /// <summary>True when the generator produced or confirmed usable baseline manifest metadata.</summary>
    public bool Succeeded => Status is ResourceManifestGenerationStatus.Generated or ResourceManifestGenerationStatus.Unchanged;
}
