namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable sanitized issue emitted by GF-BUILD export boundary validation.
/// </summary>
public sealed class BuildExportIssue
{
    /// <summary>Check id that produced the issue.</summary>
    public string CheckId { get; init; } = string.Empty;

    /// <summary>Stable machine-readable issue id.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Issue severity.</summary>
    public BuildExportIssueSeverity Severity { get; init; } = BuildExportIssueSeverity.Blocking;

    /// <summary>Human-readable sanitized summary.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Human-readable remediation hint.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized issue context. Secret and machine-local values must be redacted.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
