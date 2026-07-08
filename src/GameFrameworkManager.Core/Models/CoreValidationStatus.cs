namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable status values used by Core validation reports and sections.
/// </summary>
public enum CoreValidationStatus
{
    /// <summary>Status has not been evaluated.</summary>
    Unknown,

    /// <summary>No blocking errors or warnings were found for the evaluated scope.</summary>
    Healthy,

    /// <summary>The evaluated scope is usable but has warnings or non-blocking errors.</summary>
    Degraded,

    /// <summary>A blocking Core boot issue was found.</summary>
    Failed
}
