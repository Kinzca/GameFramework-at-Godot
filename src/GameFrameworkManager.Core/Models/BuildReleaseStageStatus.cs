namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Status of a single GF-BUILD release evidence stage.
/// </summary>
public enum BuildReleaseStageStatus
{
    /// <summary>The stage passed with no warnings.</summary>
    Passed,

    /// <summary>The stage completed with reviewable warnings.</summary>
    Warning,

    /// <summary>The stage found a blocker.</summary>
    Blocked,

    /// <summary>The stage intentionally ran as dry-run evidence.</summary>
    DryRun,

    /// <summary>The stage was not run or local proof was not provided.</summary>
    NotRun,

    /// <summary>The stage is complete as a handoff, but a human or later ADR owns the next action.</summary>
    ManualHandoff
}
