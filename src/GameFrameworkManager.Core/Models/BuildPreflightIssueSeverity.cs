namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Severity for stable GF-BUILD preflight issues.
/// </summary>
public enum BuildPreflightIssueSeverity
{
    /// <summary>The condition is informational and does not require action.</summary>
    Info,

    /// <summary>The condition should be reviewed before export or release.</summary>
    Warning,

    /// <summary>The condition blocks export or release evidence.</summary>
    Blocking
}
