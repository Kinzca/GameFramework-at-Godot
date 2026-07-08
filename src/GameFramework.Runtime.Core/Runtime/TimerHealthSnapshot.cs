namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain non-mutating health snapshot for the framework timer scheduler.
/// </summary>
public sealed record TimerHealthSnapshot
{
    /// <summary>Creates a timer health snapshot.</summary>
    public TimerHealthSnapshot(
        int activeTimerCount,
        int pausedOwnerCount,
        int pausedScopeCount,
        bool gameplayPaused,
        double gameplayTimeScale,
        int overdueTimerCount,
        int callbackFailureCount,
        TimerFallbackStatus fallbackStatus)
    {
        if (activeTimerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activeTimerCount), "Active timer count cannot be negative.");
        }

        if (pausedOwnerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pausedOwnerCount), "Paused owner count cannot be negative.");
        }

        if (pausedScopeCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pausedScopeCount), "Paused scope count cannot be negative.");
        }

        if (double.IsNaN(gameplayTimeScale) ||
            double.IsInfinity(gameplayTimeScale) ||
            gameplayTimeScale < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(gameplayTimeScale), "Gameplay time scale must be finite and non-negative.");
        }

        if (overdueTimerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overdueTimerCount), "Overdue timer count cannot be negative.");
        }

        if (callbackFailureCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(callbackFailureCount), "Callback failure count cannot be negative.");
        }

        if (!Enum.IsDefined(fallbackStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackStatus), "Timer fallback status must be defined.");
        }

        ActiveTimerCount = activeTimerCount;
        PausedOwnerCount = pausedOwnerCount;
        PausedScopeCount = pausedScopeCount;
        GameplayPaused = gameplayPaused;
        GameplayTimeScale = gameplayTimeScale;
        OverdueTimerCount = overdueTimerCount;
        CallbackFailureCount = callbackFailureCount;
        FallbackStatus = fallbackStatus;
    }

    /// <summary>Gets active timers currently known to the scheduler.</summary>
    public int ActiveTimerCount { get; }

    /// <summary>Gets the number of paused owner tokens.</summary>
    public int PausedOwnerCount { get; }

    /// <summary>Gets the number of paused scheduler scopes.</summary>
    public int PausedScopeCount { get; }

    /// <summary>Gets whether framework gameplay time is paused.</summary>
    public bool GameplayPaused { get; }

    /// <summary>Gets the framework gameplay time-scale value.</summary>
    public double GameplayTimeScale { get; }

    /// <summary>Gets timers that are currently due and blocked by catch-up or callback budget limits.</summary>
    public int OverdueTimerCount { get; }

    /// <summary>Gets callback failures observed since service initialization.</summary>
    public int CallbackFailureCount { get; }

    /// <summary>Gets whether the active timer service is fallback or concrete.</summary>
    public TimerFallbackStatus FallbackStatus { get; }

    /// <summary>Creates an empty fallback health snapshot.</summary>
    public static TimerHealthSnapshot Fallback()
    {
        return new TimerHealthSnapshot(
            activeTimerCount: 0,
            pausedOwnerCount: 0,
            pausedScopeCount: 0,
            gameplayPaused: false,
            gameplayTimeScale: 1d,
            overdueTimerCount: 0,
            callbackFailureCount: 0,
            TimerFallbackStatus.FallbackActive);
    }
}
