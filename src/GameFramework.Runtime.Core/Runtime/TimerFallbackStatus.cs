namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Indicates whether the timer service is a real scheduler or the Core fallback boundary.
/// </summary>
public enum TimerFallbackStatus
{
    /// <summary>The Core fallback boundary is active and does not dispatch scheduled callbacks.</summary>
    FallbackActive,

    /// <summary>A concrete scheduler implementation is active.</summary>
    ConcreteScheduler
}
