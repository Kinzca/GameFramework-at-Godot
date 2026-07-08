namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Final GF-BUILD release evidence and gate handoff report.
/// </summary>
public sealed class BuildReleaseEvidenceReport
{
    /// <summary>Aggregated release evidence status.</summary>
    public BuildReleaseEvidenceStatus Status { get; init; } = BuildReleaseEvidenceStatus.NotRun;

    /// <summary>True when no blocking stage exists.</summary>
    public bool CanHandoff => Status != BuildReleaseEvidenceStatus.Blocked;

    /// <summary>Selected profile id.</summary>
    public string ProfileId { get; init; } = string.Empty;

    /// <summary>Selected target platform.</summary>
    public string TargetPlatform { get; init; } = string.Empty;

    /// <summary>Selected distribution channel.</summary>
    public string Channel { get; init; } = string.Empty;

    /// <summary>Selected runtime environment.</summary>
    public string Environment { get; init; } = string.Empty;

    /// <summary>Selected build mode.</summary>
    public string BuildMode { get; init; } = string.Empty;

    /// <summary>True when Project Default is selected by the profile.</summary>
    public bool IncludeProjectDefault { get; init; }

    /// <summary>Selected Optional packages.</summary>
    public IReadOnlyList<string> SelectedOptionalPackages { get; init; } = [];

    /// <summary>Selected Platform SDK packages.</summary>
    public IReadOnlyList<string> SelectedPlatformSdkPackages { get; init; } = [];

    /// <summary>Sanitized signing profile id.</summary>
    public string SigningProfileId { get; init; } = string.Empty;

    /// <summary>Repository-relative build-info path.</summary>
    public string BuildInfoPath { get; init; } = string.Empty;

    /// <summary>Repository-relative baseline manifest path.</summary>
    public string ResourceManifestPath { get; init; } = string.Empty;

    /// <summary>Repository-relative final release evidence path.</summary>
    public string EvidencePath { get; init; } = string.Empty;

    /// <summary>Repository-relative build/test evidence path.</summary>
    public string BuildTestEvidencePath { get; init; } = string.Empty;

    /// <summary>Ordered release evidence stages.</summary>
    public IReadOnlyList<BuildReleaseEvidenceStage> Stages { get; init; } = [];

    /// <summary>Explicit deferred capabilities.</summary>
    public IReadOnlyList<BuildReleaseDeferredCapability> DeferredCapabilities { get; init; } = [];

    /// <summary>Flattened sanitized issues from all stages and evidence writing.</summary>
    public IReadOnlyList<BuildReleaseEvidenceIssue> Issues { get; init; } = [];
}
