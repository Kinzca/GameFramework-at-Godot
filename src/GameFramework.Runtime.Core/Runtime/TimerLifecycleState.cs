namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain lifecycle state for a framework timer handle.
/// </summary>
public enum TimerLifecycleState
{
    /// <summary>The timer is scheduled and may dispatch in a future tick.</summary>
    Scheduled,

    /// <summary>The timer is currently paused by gameplay or owner policy.</summary>
    Paused,

    /// <summary>The timer was cancelled.</summary>
    Cancelled,

    /// <summary>The timer completed normally.</summary>
    Completed,

    /// <summary>The timer callback failed and the timer was removed from the active scheduler.</summary>
    Failed,

    /// <summary>The timer is only a fallback placeholder and will not dispatch.</summary>
    FallbackUnavailable
}
