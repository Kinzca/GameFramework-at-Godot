namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Aggregated validation status for a GF-BUILD release profile.
/// </summary>
public enum BuildProfileValidationStatus
{
    /// <summary>The profile is valid and can continue to later tooling stages.</summary>
    Valid,

    /// <summary>The profile can continue, but the warning should be reviewed before release.</summary>
    Warning,

    /// <summary>The profile is blocked and cannot continue to later tooling stages.</summary>
    Blocking
}
