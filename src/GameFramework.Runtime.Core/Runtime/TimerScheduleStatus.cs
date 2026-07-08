namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result status for timer scheduling requests.
/// </summary>
public enum TimerScheduleStatus
{
    /// <summary>The timer was accepted by a concrete scheduler.</summary>
    Scheduled,

    /// <summary>The Core fallback boundary rejected scheduling because no concrete scheduler is active.</summary>
    FallbackUnavailable,

    /// <summary>The requested delay or interval is invalid.</summary>
    InvalidInterval,

    /// <summary>The requested owner token is invalid.</summary>
    InvalidOwner,

    /// <summary>The callback delegate is missing.</summary>
    InvalidCallback
}
