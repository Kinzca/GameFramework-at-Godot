namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain snapshot describing a scheduled framework timer.
/// </summary>
public sealed record TimerInfo
{
    /// <summary>Creates timer info.</summary>
    public TimerInfo(
        TimerHandle handle,
        string ownerId,
        FrameworkClock clock,
        TimerPausePolicy pausePolicy,
        TimeSpan delay,
        TimeSpan interval,
        TimeSpan remaining,
        bool repeating,
        TimerLifecycleState state,
        string? label = null)
    {
        if (!handle.IsValid)
        {
            throw new ArgumentException("Timer info requires a valid handle.", nameof(handle));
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

        if (remaining < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(remaining), "Remaining time cannot be negative.");
        }

        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), "Timer lifecycle state must be defined.");
        }

        Handle = handle;
        OwnerId = TimerScheduleOptions.NormalizeOwnerOrThrow(ownerId);
        Clock = clock;
        PausePolicy = pausePolicy;
        Delay = delay;
        Interval = interval;
        Remaining = remaining;
        Repeating = repeating;
        State = state;
        Label = string.IsNullOrWhiteSpace(label) ? null : label.Trim();
    }

    /// <summary>Gets the timer handle.</summary>
    public TimerHandle Handle { get; }

    /// <summary>Gets the normalized owner token.</summary>
    public string OwnerId { get; }

    /// <summary>Gets the clock domain used by the timer.</summary>
    public FrameworkClock Clock { get; }

    /// <summary>Gets the pause policy used by the timer.</summary>
    public TimerPausePolicy PausePolicy { get; }

    /// <summary>Gets the initial delay.</summary>
    public TimeSpan Delay { get; }

    /// <summary>Gets the repeating interval, or zero for one-shot timers.</summary>
    public TimeSpan Interval { get; }

    /// <summary>Gets the current remaining time.</summary>
    public TimeSpan Remaining { get; }

    /// <summary>Gets whether this timer repeats.</summary>
    public bool Repeating { get; }

    /// <summary>Gets the timer lifecycle state.</summary>
    public TimerLifecycleState State { get; }

    /// <summary>Gets an optional diagnostic label.</summary>
    public string? Label { get; }
}
