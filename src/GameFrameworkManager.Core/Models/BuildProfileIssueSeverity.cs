namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Severity for GF-BUILD profile validation issues.
/// </summary>
public enum BuildProfileIssueSeverity
{
    /// <summary>The profile can continue, but the condition should be reviewed before release.</summary>
    Warning,

    /// <summary>The profile cannot continue to later build or release stages.</summary>
    Blocking
}
