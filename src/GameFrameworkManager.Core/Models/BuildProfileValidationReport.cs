namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Aggregated GF-BUILD profile validation report with stable status and issue payloads.
/// </summary>
public sealed class BuildProfileValidationReport
{
    /// <summary>Aggregated status derived from all issues.</summary>
    public BuildProfileValidationStatus Status { get; init; } = BuildProfileValidationStatus.Valid;

    /// <summary>True when no blocking issue prevents later build stages.</summary>
    public bool CanContinue => Status != BuildProfileValidationStatus.Blocking;

    /// <summary>All stable sanitized validation issues.</summary>
    public IReadOnlyList<BuildProfileIssue> Issues { get; init; } = [];

    /// <summary>Creates a report from an ordered issue list.</summary>
    public static BuildProfileValidationReport FromIssues(IReadOnlyList<BuildProfileIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);

        var status = issues.Any(issue => issue.Severity == BuildProfileIssueSeverity.Blocking)
            ? BuildProfileValidationStatus.Blocking
            : issues.Any(issue => issue.Severity == BuildProfileIssueSeverity.Warning)
                ? BuildProfileValidationStatus.Warning
                : BuildProfileValidationStatus.Valid;

        return new BuildProfileValidationReport
        {
            Status = status,
            Issues = issues.ToList()
        };
    }
}
