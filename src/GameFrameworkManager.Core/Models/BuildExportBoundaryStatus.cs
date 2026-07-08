namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Aggregated GF-BUILD export boundary validation status.
/// </summary>
public enum BuildExportBoundaryStatus
{
    /// <summary>The export boundary check passed without warnings.</summary>
    Passed,

    /// <summary>The export boundary can continue but has non-final evidence such as dry-run or not-run export status.</summary>
    Warning,

    /// <summary>The export boundary did not run a required local probe or export invocation.</summary>
    NotRun,

    /// <summary>The export boundary found a blocker and export must not continue.</summary>
    Blocked
}
