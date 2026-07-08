namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for disposing a registered pool.
/// </summary>
public sealed record PoolDisposeOptions
{
    /// <summary>Creates dispose options.</summary>
    public PoolDisposeOptions(
        PoolReturnReason reason = PoolReturnReason.PoolDisposed,
        bool allowRentedItemsToReturnLater = false)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Pool dispose reason must be defined.");
        }

        Reason = reason;
        AllowRentedItemsToReturnLater = allowRentedItemsToReturnLater;
    }

    /// <summary>Gets why the pool is being disposed.</summary>
    public PoolReturnReason Reason { get; }

    /// <summary>Gets whether late returns after dispose are accepted as deterministic no-ops.</summary>
    public bool AllowRentedItemsToReturnLater { get; }
}
