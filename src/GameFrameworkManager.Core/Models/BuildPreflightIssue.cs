namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable sanitized issue emitted by GF-BUILD preflight.
/// </summary>
public sealed class BuildPreflightIssue
{
    /// <summary>Check id that produced the issue.</summary>
    public string CheckId { get; init; } = string.Empty;

    /// <summary>Stable machine-readable issue id.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Issue severity.</summary>
    public BuildPreflightIssueSeverity Severity { get; init; } = BuildPreflightIssueSeverity.Blocking;

    /// <summary>Human-readable sanitized summary.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Human-readable remediation hint.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized issue context. Secret and machine-local values must be redacted.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
