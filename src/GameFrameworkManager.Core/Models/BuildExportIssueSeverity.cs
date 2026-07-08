namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Severity for stable GF-BUILD export boundary issues.
/// </summary>
public enum BuildExportIssueSeverity
{
    /// <summary>The condition is informational and does not require action.</summary>
    Info,

    /// <summary>The condition should be reviewed before export evidence is treated as final.</summary>
    Warning,

    /// <summary>The condition blocks export boundary validation.</summary>
    Blocking
}
