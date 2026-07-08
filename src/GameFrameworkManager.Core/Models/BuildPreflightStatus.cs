namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Aggregated status for a GF-BUILD preflight check or report.
/// </summary>
public enum BuildPreflightStatus
{
    /// <summary>The preflight check passed without warnings.</summary>
    Passed,

    /// <summary>The preflight check can continue but needs review.</summary>
    Warning,

    /// <summary>The preflight check did not run because the local probe was unavailable or intentionally skipped.</summary>
    NotRun,

    /// <summary>The preflight check found a blocker and export must not continue.</summary>
    Blocked
}
