namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Sanitized issue recorded by the final GF-BUILD release evidence report.
/// </summary>
public sealed class BuildReleaseEvidenceIssue
{
    /// <summary>Stage identifier that emitted the issue.</summary>
    public string StageId { get; init; } = string.Empty;

    /// <summary>Stable diagnostic code.</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Plain severity label.</summary>
    public string Severity { get; init; } = string.Empty;

    /// <summary>Sanitized diagnostic message.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Actionable next step.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>Sanitized context values.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);
}
