namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable plain handle for a pooled item lease.
/// </summary>
public readonly record struct PoolHandle
{
    /// <summary>Creates a pool handle.</summary>
    public PoolHandle(string poolId, long itemId, int generation)
    {
        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Pool item id must be positive.");
        }

        if (generation <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(generation), generation, "Pool handle generation must be positive.");
        }

        ItemId = itemId;
        Generation = generation;
    }

    /// <summary>Gets the pool id that created this handle.</summary>
    public string PoolId { get; }

    /// <summary>Gets the stable item id inside the pool.</summary>
    public long ItemId { get; }

    /// <summary>Gets the handle generation used to detect stale or double returns.</summary>
    public int Generation { get; }

    /// <summary>Gets whether this handle can identify a pool item.</summary>
    public bool IsValid => GameFrameworkAtGodot.Core.PoolId.TryNormalize(PoolId, out _) && ItemId > 0 && Generation > 0;
}
