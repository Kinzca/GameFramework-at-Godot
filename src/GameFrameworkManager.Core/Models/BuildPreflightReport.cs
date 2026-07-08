namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic GF-BUILD preflight report emitted before export.
/// </summary>
public sealed class BuildPreflightReport
{
    /// <summary>Aggregated status derived from all checks and issues.</summary>
    public BuildPreflightStatus Status { get; init; } = BuildPreflightStatus.Passed;

    /// <summary>True when no blocking issue prevents later build stages.</summary>
    public bool CanContinue => Status != BuildPreflightStatus.Blocked;

    /// <summary>Ordered preflight checks.</summary>
    public IReadOnlyList<BuildPreflightCheckResult> Checks { get; init; } = [];

    /// <summary>Flattened ordered issue list.</summary>
    public IReadOnlyList<BuildPreflightIssue> Issues { get; init; } = [];

    /// <summary>Blocking issue count.</summary>
    public int BlockingIssueCount => Issues.Count(issue => issue.Severity == BuildPreflightIssueSeverity.Blocking);

    /// <summary>Warning issue count.</summary>
    public int WarningIssueCount => Issues.Count(issue => issue.Severity == BuildPreflightIssueSeverity.Warning);

    /// <summary>Creates a report from ordered checks.</summary>
    public static BuildPreflightReport FromChecks(IReadOnlyList<BuildPreflightCheckResult> checks)
    {
        ArgumentNullException.ThrowIfNull(checks);

        var issues = checks.SelectMany(check => check.Issues).ToList();
        var status = checks.Any(check => check.Status == BuildPreflightStatus.Blocked) ||
                     issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Blocking)
            ? BuildPreflightStatus.Blocked
            : checks.Any(check => check.Status is BuildPreflightStatus.Warning or BuildPreflightStatus.NotRun) ||
              issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Warning)
                ? BuildPreflightStatus.Warning
                : BuildPreflightStatus.Passed;

        return new BuildPreflightReport
        {
            Status = status,
            Checks = checks.ToList(),
            Issues = issues
        };
    }
}
