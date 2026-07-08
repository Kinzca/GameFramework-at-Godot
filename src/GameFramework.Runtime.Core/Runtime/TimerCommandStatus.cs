namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result status for timer service commands.
/// </summary>
public enum TimerCommandStatus
{
    /// <summary>The command was applied by a concrete scheduler.</summary>
    Applied,

    /// <summary>The Core fallback boundary could not apply the command because no concrete scheduler is active.</summary>
    FallbackUnavailable,

    /// <summary>The requested timer handle is invalid or unknown.</summary>
    InvalidHandle,

    /// <summary>The requested owner token is invalid.</summary>
    InvalidOwner,

    /// <summary>The requested time-scale value is invalid.</summary>
    InvalidTimeScale
}
