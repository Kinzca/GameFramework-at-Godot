namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic result returned by GF-BUILD build-info generation.
/// </summary>
public sealed class BuildInfoGenerationResult
{
    /// <summary>Generation outcome.</summary>
    public BuildInfoGenerationStatus Status { get; init; } = BuildInfoGenerationStatus.InvalidProfile;

    /// <summary>True when the metadata file was written by this operation.</summary>
    public bool Changed { get; init; }

    /// <summary>Repository-relative output path when path validation succeeded.</summary>
    public string OutputPath { get; init; } = string.Empty;

    /// <summary>Generated JSON text when metadata was created or already matched.</summary>
    public string Json { get; init; } = string.Empty;

    /// <summary>Sanitized generation issues.</summary>
    public IReadOnlyList<BuildInfoGenerationIssue> Issues { get; init; } = [];

    /// <summary>True when the generator produced or confirmed usable metadata.</summary>
    public bool Succeeded => Status is BuildInfoGenerationStatus.Generated or BuildInfoGenerationStatus.Unchanged;
}
