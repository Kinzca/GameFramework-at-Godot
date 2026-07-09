namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic result returned by a GF-BUILD minimal command.
/// </summary>
public sealed class BuildCliCommandResult
{
    /// <summary>Command name that was executed.</summary>
    public string CommandName { get; init; } = string.Empty;

    /// <summary>Pipeline stage represented by the command.</summary>
    public string Stage { get; init; } = string.Empty;

    /// <summary>Stable command status.</summary>
    public BuildCliCommandStatus Status { get; init; } = BuildCliCommandStatus.Invalid;

    /// <summary>Deterministic process exit code for CLI callers.</summary>
    public int ExitCode { get; init; } = 2;

    /// <summary>Short sanitized summary.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Profile id selected by the command when parsing succeeded.</summary>
    public string ProfileId { get; init; } = string.Empty;

    /// <summary>Target platform selected by the command when parsing succeeded.</summary>
    public string TargetPlatform { get; init; } = string.Empty;

    /// <summary>Repository-relative build-info path used by the command.</summary>
    public string BuildInfoPath { get; init; } = string.Empty;

    /// <summary>Repository-relative resource manifest path used by the command.</summary>
    public string ResourceManifestPath { get; init; } = string.Empty;

    /// <summary>Repository-relative exported artifact path used by real export commands.</summary>
    public string ExportedArtifactPath { get; init; } = string.Empty;

    /// <summary>Repository-relative export matrix path used by matrix commands.</summary>
    public string ExportMatrixPath { get; init; } = string.Empty;

    /// <summary>Repository-relative evidence path written by the command.</summary>
    public string EvidencePath { get; init; } = string.Empty;

    /// <summary>Ordered sanitized output lines for CLI rendering.</summary>
    public IReadOnlyList<string> OutputLines { get; init; } = [];

    /// <summary>Sanitized command issues.</summary>
    public IReadOnlyList<BuildCliCommandIssue> Issues { get; init; } = [];

    /// <summary>True when the command finished with success status.</summary>
    public bool Succeeded => Status == BuildCliCommandStatus.Success;
}
