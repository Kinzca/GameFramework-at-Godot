namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic GF-BUILD export boundary report emitted before real Godot export.
/// </summary>
public sealed class BuildExportBoundaryReport
{
    /// <summary>Aggregated status derived from all checks and issues.</summary>
    public BuildExportBoundaryStatus Status { get; init; } = BuildExportBoundaryStatus.Passed;

    /// <summary>True when no blocking issue prevents a later export command from running.</summary>
    public bool CanContinue => Status != BuildExportBoundaryStatus.Blocked;

    /// <summary>Ordered export boundary checks.</summary>
    public IReadOnlyList<BuildExportCheckResult> Checks { get; init; } = [];

    /// <summary>Flattened ordered issue list.</summary>
    public IReadOnlyList<BuildExportIssue> Issues { get; init; } = [];

    /// <summary>Blocking issue count.</summary>
    public int BlockingIssueCount => Issues.Count(issue => issue.Severity == BuildExportIssueSeverity.Blocking);

    /// <summary>Warning issue count.</summary>
    public int WarningIssueCount => Issues.Count(issue => issue.Severity == BuildExportIssueSeverity.Warning);

    /// <summary>Creates a report from ordered checks.</summary>
    public static BuildExportBoundaryReport FromChecks(IReadOnlyList<BuildExportCheckResult> checks)
    {
        ArgumentNullException.ThrowIfNull(checks);

        var issues = checks.SelectMany(check => check.Issues).ToList();
        var status = checks.Any(check => check.Status == BuildExportBoundaryStatus.Blocked) ||
                     issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Blocking)
            ? BuildExportBoundaryStatus.Blocked
            : checks.Any(check => check.Status == BuildExportBoundaryStatus.NotRun)
                ? BuildExportBoundaryStatus.NotRun
                : checks.Any(check => check.Status == BuildExportBoundaryStatus.Warning) ||
                  issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Warning)
                    ? BuildExportBoundaryStatus.Warning
                    : BuildExportBoundaryStatus.Passed;

        return new BuildExportBoundaryReport
        {
            Status = status,
            Checks = checks.ToList(),
            Issues = issues
        };
    }
}
