namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain callback context supplied when a timer dispatches.
/// </summary>
public sealed record TimerCallbackContext
{
    /// <summary>Creates a timer callback context.</summary>
    public TimerCallbackContext(
        TimerHandle handle,
        string ownerId,
        FrameworkClock clock,
        TimeSpan scheduledDelay,
        TimeSpan elapsed,
        TimeSpan delta,
        bool isCatchUpDispatch,
        int dispatchIndex)
    {
        if (!handle.IsValid)
        {
            throw new ArgumentException("Timer callback context requires a valid handle.", nameof(handle));
        }

        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "Framework clock must be defined.");
        }

        if (scheduledDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(scheduledDelay), "Scheduled delay cannot be negative.");
        }

        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Elapsed time cannot be negative.");
        }

        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), "Delta time cannot be negative.");
        }

        if (dispatchIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dispatchIndex), "Dispatch index cannot be negative.");
        }

        Handle = handle;
        OwnerId = TimerScheduleOptions.NormalizeOwnerOrThrow(ownerId);
        Clock = clock;
        ScheduledDelay = scheduledDelay;
        Elapsed = elapsed;
        Delta = delta;
        IsCatchUpDispatch = isCatchUpDispatch;
        DispatchIndex = dispatchIndex;
    }

    /// <summary>Gets the timer handle being dispatched.</summary>
    public TimerHandle Handle { get; }

    /// <summary>Gets the normalized owner token.</summary>
    public string OwnerId { get; }

    /// <summary>Gets the clock domain used by the timer.</summary>
    public FrameworkClock Clock { get; }

    /// <summary>Gets the originally scheduled delay.</summary>
    public TimeSpan ScheduledDelay { get; }

    /// <summary>Gets elapsed time for this timer.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Gets the scheduler delta that produced this callback.</summary>
    public TimeSpan Delta { get; }

    /// <summary>Gets whether this callback is part of bounded catch-up dispatch.</summary>
    public bool IsCatchUpDispatch { get; }

    /// <summary>Gets this callback's stable index within the dispatch frame.</summary>
    public int DispatchIndex { get; }
}
