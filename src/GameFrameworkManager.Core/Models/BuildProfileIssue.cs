namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable sanitized issue returned by GF-BUILD profile parsing and validation.
/// </summary>
public sealed class BuildProfileIssue
{
    /// <summary>Stable machine-readable issue id.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Issue severity used to aggregate profile validation status.</summary>
    public BuildProfileIssueSeverity Severity { get; init; } = BuildProfileIssueSeverity.Blocking;

    /// <summary>Profile field associated with the issue, when applicable.</summary>
    public string Field { get; init; } = string.Empty;

    /// <summary>Human-readable sanitized summary.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Human-readable remediation hint.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized issue context. Secret and machine-local values must be redacted.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
