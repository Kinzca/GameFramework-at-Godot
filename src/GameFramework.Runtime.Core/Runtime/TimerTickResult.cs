namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by a concrete scheduler tick.
/// </summary>
public sealed record TimerTickResult
{
    /// <summary>Creates a timer tick result.</summary>
    public TimerTickResult(
        FrameworkClock clock,
        TimeSpan delta,
        TimeSpan effectiveDelta,
        int dispatchCount,
        int activeTimerCount,
        int overdueTimerCount,
        bool callbackBudgetExhausted)
    {
        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "Framework clock must be defined.");
        }

        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), "Tick delta cannot be negative.");
        }

        if (effectiveDelta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(effectiveDelta), "Effective tick delta cannot be negative.");
        }

        if (dispatchCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dispatchCount), "Dispatch count cannot be negative.");
        }

        if (activeTimerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activeTimerCount), "Active timer count cannot be negative.");
        }

        if (overdueTimerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(overdueTimerCount), "Overdue timer count cannot be negative.");
        }

        Clock = clock;
        Delta = delta;
        EffectiveDelta = effectiveDelta;
        DispatchCount = dispatchCount;
        ActiveTimerCount = activeTimerCount;
        OverdueTimerCount = overdueTimerCount;
        CallbackBudgetExhausted = callbackBudgetExhausted;
    }

    /// <summary>Gets the clock domain that was ticked.</summary>
    public FrameworkClock Clock { get; }

    /// <summary>Gets the raw unscaled tick delta supplied by the caller.</summary>
    public TimeSpan Delta { get; }

    /// <summary>Gets the delta applied after framework pause and time-scale policy.</summary>
    public TimeSpan EffectiveDelta { get; }

    /// <summary>Gets the number of callbacks dispatched by this tick.</summary>
    public int DispatchCount { get; }

    /// <summary>Gets active timers remaining after the tick.</summary>
    public int ActiveTimerCount { get; }

    /// <summary>Gets timers that are still due after bounded catch-up and callback budget limits.</summary>
    public int OverdueTimerCount { get; }

    /// <summary>Gets whether the global callback budget stopped further dispatch in this tick.</summary>
    public bool CallbackBudgetExhausted { get; }
}
