namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by timer scheduling requests.
/// </summary>
public sealed record TimerScheduleResult
{
    /// <summary>Creates a timer schedule result.</summary>
    public TimerScheduleResult(
        TimerScheduleStatus status,
        TimerHandle handle,
        FrameworkClock clock,
        TimerPausePolicy pausePolicy,
        string ownerId,
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Timer schedule status must be defined.");
        }

        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "Framework clock must be defined.");
        }

        if (!Enum.IsDefined(pausePolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(pausePolicy), "Timer pause policy must be defined.");
        }

        if (delay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delay), "Timer delay cannot be negative.");
        }

        if (interval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "Timer interval cannot be negative.");
        }

        ValidateInvariants(status, handle, errorCode);

        Status = status;
        Handle = handle;
        Clock = clock;
        PausePolicy = pausePolicy;
        OwnerId = TimerScheduleOptions.NormalizeOwnerOrThrow(ownerId);
        Delay = delay;
        Interval = interval;
        Repeating = repeating;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = (message ?? string.Empty).Trim();
    }

    /// <summary>Gets whether scheduling succeeded.</summary>
    public bool Succeeded => Status == TimerScheduleStatus.Scheduled;

    /// <summary>Gets the schedule status.</summary>
    public TimerScheduleStatus Status { get; }

    /// <summary>Gets the timer handle when scheduling succeeded.</summary>
    public TimerHandle Handle { get; }

    /// <summary>Gets the clock domain requested for this timer.</summary>
    public FrameworkClock Clock { get; }

    /// <summary>Gets the pause policy requested for this timer.</summary>
    public TimerPausePolicy PausePolicy { get; }

    /// <summary>Gets the normalized owner token.</summary>
    public string OwnerId { get; }

    /// <summary>Gets the requested initial delay.</summary>
    public TimeSpan Delay { get; }

    /// <summary>Gets the requested interval for repeating timers.</summary>
    public TimeSpan Interval { get; }

    /// <summary>Gets whether the request was for a repeating timer.</summary>
    public bool Repeating { get; }

    /// <summary>Gets the stable diagnostic code when scheduling did not succeed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a scheduled result.</summary>
    public static TimerScheduleResult Scheduled(
        TimerHandle handle,
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        TimerScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TimerScheduleResult(
            TimerScheduleStatus.Scheduled,
            handle,
            options.Clock,
            options.PausePolicy,
            options.OwnerId,
            delay,
            interval,
            repeating,
            errorCode: null,
            "Timer scheduled.");
    }

    /// <summary>Creates a fallback-unavailable result.</summary>
    public static TimerScheduleResult FallbackUnavailable(
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        TimerScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TimerScheduleResult(
            TimerScheduleStatus.FallbackUnavailable,
            default,
            options.Clock,
            options.PausePolicy,
            options.OwnerId,
            delay < TimeSpan.Zero ? TimeSpan.Zero : delay,
            interval < TimeSpan.Zero ? TimeSpan.Zero : interval,
            repeating,
            "gf.timer.scheduler.unavailable",
            "No concrete timer scheduler is registered; fallback service will not dispatch callbacks.");
    }

    /// <summary>Creates a scheduler-shutdown result.</summary>
    public static TimerScheduleResult SchedulerShutdown(
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        TimerScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TimerScheduleResult(
            TimerScheduleStatus.FallbackUnavailable,
            default,
            options.Clock,
            options.PausePolicy,
            options.OwnerId,
            delay < TimeSpan.Zero ? TimeSpan.Zero : delay,
            interval < TimeSpan.Zero ? TimeSpan.Zero : interval,
            repeating,
            "gf.timer.scheduler.shutdown",
            "Timer scheduler has shut down and will not accept new callbacks.");
    }

    /// <summary>Creates an invalid-interval result.</summary>
    public static TimerScheduleResult InvalidInterval(
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        TimerScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TimerScheduleResult(
            TimerScheduleStatus.InvalidInterval,
            default,
            options.Clock,
            options.PausePolicy,
            options.OwnerId,
            delay < TimeSpan.Zero ? TimeSpan.Zero : delay,
            interval < TimeSpan.Zero ? TimeSpan.Zero : interval,
            repeating,
            "gf.timer.interval.invalid",
            "Timer delay or interval is invalid.");
    }

    /// <summary>Creates an invalid-callback result.</summary>
    public static TimerScheduleResult InvalidCallback(TimeSpan delay, TimeSpan interval, bool repeating, TimerScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new TimerScheduleResult(
            TimerScheduleStatus.InvalidCallback,
            default,
            options.Clock,
            options.PausePolicy,
            options.OwnerId,
            delay < TimeSpan.Zero ? TimeSpan.Zero : delay,
            interval < TimeSpan.Zero ? TimeSpan.Zero : interval,
            repeating,
            "gf.timer.callback.invalid",
            "Timer callback is missing.");
    }

    private static void ValidateInvariants(TimerScheduleStatus status, TimerHandle handle, string? errorCode)
    {
        if (status == TimerScheduleStatus.Scheduled)
        {
            if (!handle.IsValid)
            {
                throw new ArgumentException("Scheduled timer results require a valid handle.", nameof(handle));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Scheduled timer results cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Unsuccessful timer schedule results require an error code.", nameof(errorCode));
        }
    }
}
