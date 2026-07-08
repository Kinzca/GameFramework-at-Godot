namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable GF-BUILD command status used by CLI and future editor command surfaces.
/// </summary>
public enum BuildCliCommandStatus
{
    /// <summary>The command completed and no warning or blocker was reported.</summary>
    Success,

    /// <summary>The command completed with warnings or degraded evidence.</summary>
    Warning,

    /// <summary>The command cannot continue because a blocking validation issue exists.</summary>
    Blocked,

    /// <summary>The command or arguments are invalid.</summary>
    Invalid,

    /// <summary>The command intentionally did not run a stage and requires manual/local evidence.</summary>
    ManualRequired
}
