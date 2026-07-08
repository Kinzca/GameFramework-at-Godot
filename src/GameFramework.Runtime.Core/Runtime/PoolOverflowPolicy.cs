namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines how a pool behaves when no available item exists.
/// </summary>
public enum PoolOverflowPolicy
{
    /// <summary>Reject the rent request when capacity is exhausted.</summary>
    FailFast = 0,

    /// <summary>Reject the rent request when capacity is exhausted.</summary>
    RejectWhenFull = FailFast,

    /// <summary>Create new pooled items until the configured maximum capacity is reached.</summary>
    ExpandUntilMax = 1,

    /// <summary>Allow a caller-owned transient object that will not return to pool storage.</summary>
    RentTransientUnpooled = 2
}
