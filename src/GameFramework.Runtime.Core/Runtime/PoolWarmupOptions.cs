namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for pool prewarm operations.
/// </summary>
public sealed record PoolWarmupOptions
{
    /// <summary>Creates warmup options.</summary>
    public PoolWarmupOptions(
        int maxCreatePerFrame = 8,
        TimeSpan? budgetPerFrame = null,
        bool runDuringGameplayPause = true)
    {
        if (maxCreatePerFrame <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCreatePerFrame), maxCreatePerFrame, "Max create per frame must be positive.");
        }

        if (budgetPerFrame.HasValue && budgetPerFrame.Value < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(budgetPerFrame), budgetPerFrame, "Warmup frame budget cannot be negative.");
        }

        MaxCreatePerFrame = maxCreatePerFrame;
        BudgetPerFrame = budgetPerFrame;
        RunDuringGameplayPause = runDuringGameplayPause;
    }

    /// <summary>Gets the maximum number of items a concrete implementation should create per frame.</summary>
    public int MaxCreatePerFrame { get; }

    /// <summary>Gets the optional time budget for one frame of warmup work.</summary>
    public TimeSpan? BudgetPerFrame { get; }

    /// <summary>Gets whether warmup may run while gameplay is paused.</summary>
    public bool RunDuringGameplayPause { get; }
}
