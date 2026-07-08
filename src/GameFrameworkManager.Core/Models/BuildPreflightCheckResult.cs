namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Result for one deterministic GF-BUILD preflight check.
/// </summary>
public sealed class BuildPreflightCheckResult
{
    /// <summary>Stable check id.</summary>
    public string CheckId { get; init; } = string.Empty;

    /// <summary>Readable check name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Aggregated check status.</summary>
    public BuildPreflightStatus Status { get; init; } = BuildPreflightStatus.Passed;

    /// <summary>Sanitized summary.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Sanitized check context.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Issues emitted by this check.</summary>
    public IReadOnlyList<BuildPreflightIssue> Issues { get; init; } = [];
}
