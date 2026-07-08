namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned framework scheduling contract for delayed and lifecycle-aware work.
/// </summary>
public interface ITimerService : IFrameworkService
{
    /// <summary>Gets whether the active service is fallback or concrete.</summary>
    TimerFallbackStatus FallbackStatus { get; }

    /// <summary>Gets the current framework pause and time-scale state.</summary>
    FrameworkTimeState TimeState { get; }

    /// <summary>Gets active timer snapshots known to the service.</summary>
    IReadOnlyList<TimerInfo> ActiveTimers { get; }

    /// <summary>Gets a non-mutating health snapshot for scheduler diagnostics.</summary>
    TimerHealthSnapshot HealthSnapshot { get; }

    /// <summary>Schedules a one-shot timer.</summary>
    TimerScheduleResult ScheduleOnce(TimeSpan delay, TimerCallback callback, TimerScheduleOptions? options = null);

    /// <summary>Schedules a repeating timer.</summary>
    TimerScheduleResult ScheduleRepeating(TimeSpan interval, TimerCallback callback, TimerScheduleOptions? options = null);

    /// <summary>Schedules a callback for the next framework tick.</summary>
    TimerScheduleResult ScheduleNextFrame(TimerCallback callback, TimerScheduleOptions? options = null);

    /// <summary>Cancels a timer handle.</summary>
    TimerCommandResult Cancel(TimerHandle handle);

    /// <summary>Cancels all timers owned by the supplied owner token.</summary>
    TimerCommandResult CancelOwner(string ownerId);

    /// <summary>Sets global framework gameplay pause state.</summary>
    TimerCommandResult SetGameplayPaused(bool paused, string? reason = null);

    /// <summary>Sets pause state for one timer owner token.</summary>
    TimerCommandResult SetOwnerPaused(string ownerId, bool paused);

    /// <summary>Sets framework gameplay time scale without touching engine global time scale.</summary>
    TimerCommandResult SetGameplayTimeScale(double timeScale, string? reason = null);

    /// <summary>Attempts to query a timer snapshot by handle.</summary>
    bool TryGetInfo(TimerHandle handle, out TimerInfo info);

    /// <summary>Advances one framework clock and dispatches due timer callbacks.</summary>
    ValueTask<TimerTickResult> TickAsync(
        FrameworkClock clock,
        TimeSpan delta,
        CancellationToken cancellationToken = default);
}
