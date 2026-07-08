namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Sanitized issue emitted by a GF-BUILD command.
/// </summary>
public sealed class BuildCliCommandIssue
{
    /// <summary>Stable machine-readable issue code.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Sanitized issue severity label.</summary>
    public string Severity { get; init; } = string.Empty;

    /// <summary>Sanitized issue message.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Sanitized remediation hint.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized issue context. Local paths and secret-like values must be redacted.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
