namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable sanitized GF-BUILD resource manifest generation diagnostic.
/// </summary>
public sealed class ResourceManifestGenerationIssue
{
    /// <summary>Stable machine-readable issue id.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Issue severity used by downstream evidence.</summary>
    public BuildProfileIssueSeverity Severity { get; init; } = BuildProfileIssueSeverity.Blocking;

    /// <summary>Field or path associated with the issue.</summary>
    public string Field { get; init; } = string.Empty;

    /// <summary>Human-readable sanitized summary.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Human-readable remediation hint.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized issue context. Secret and machine-local values must be redacted.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
