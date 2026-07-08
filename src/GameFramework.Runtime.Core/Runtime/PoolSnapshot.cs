namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain health snapshot for one object pool.
/// </summary>
public sealed record PoolSnapshot
{
    /// <summary>Creates a pool snapshot.</summary>
    public PoolSnapshot(
        string poolId,
        PoolObjectKind kind,
        PoolState state,
        int availableCount,
        int rentedCount,
        int capacity,
        int maxCapacity,
        int highWaterMark,
        long totalCreated,
        long totalRetired,
        long rentMisses,
        long invalidReturns,
        int ownerCount,
        int leakCandidateCount)
    {
        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Pool object kind must be defined.");
        }

        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), state, "Pool state must be defined.");
        }

        EnsureNonNegative(availableCount, nameof(availableCount));
        EnsureNonNegative(rentedCount, nameof(rentedCount));
        EnsureNonNegative(capacity, nameof(capacity));
        EnsureNonNegative(maxCapacity, nameof(maxCapacity));
        EnsureNonNegative(highWaterMark, nameof(highWaterMark));
        EnsureNonNegative(totalCreated, nameof(totalCreated));
        EnsureNonNegative(totalRetired, nameof(totalRetired));
        EnsureNonNegative(rentMisses, nameof(rentMisses));
        EnsureNonNegative(invalidReturns, nameof(invalidReturns));
        EnsureNonNegative(ownerCount, nameof(ownerCount));
        EnsureNonNegative(leakCandidateCount, nameof(leakCandidateCount));

        Kind = kind;
        State = state;
        AvailableCount = availableCount;
        RentedCount = rentedCount;
        Capacity = capacity;
        MaxCapacity = maxCapacity;
        HighWaterMark = highWaterMark;
        TotalCreated = totalCreated;
        TotalRetired = totalRetired;
        RentMisses = rentMisses;
        InvalidReturns = invalidReturns;
        OwnerCount = ownerCount;
        LeakCandidateCount = leakCandidateCount;
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the pool object kind.</summary>
    public PoolObjectKind Kind { get; }

    /// <summary>Gets the pool lifecycle state.</summary>
    public PoolState State { get; }

    /// <summary>Gets the number of currently available items.</summary>
    public int AvailableCount { get; }

    /// <summary>Gets the number of currently rented items.</summary>
    public int RentedCount { get; }

    /// <summary>Gets the currently created pool capacity.</summary>
    public int Capacity { get; }

    /// <summary>Gets the configured maximum capacity.</summary>
    public int MaxCapacity { get; }

    /// <summary>Gets the maximum simultaneous rented count observed by the pool.</summary>
    public int HighWaterMark { get; }

    /// <summary>Gets the total number of items ever created by the pool.</summary>
    public long TotalCreated { get; }

    /// <summary>Gets the total number of items retired by the pool.</summary>
    public long TotalRetired { get; }

    /// <summary>Gets the number of rent requests that could not use an available item.</summary>
    public long RentMisses { get; }

    /// <summary>Gets the number of invalid return attempts observed by the pool.</summary>
    public long InvalidReturns { get; }

    /// <summary>Gets the number of owners with active leases.</summary>
    public int OwnerCount { get; }

    /// <summary>Gets the number of leases considered leak candidates by diagnostics.</summary>
    public int LeakCandidateCount { get; }

    /// <summary>Creates the fallback snapshot used when no concrete pool implementation is registered.</summary>
    public static PoolSnapshot Fallback(string poolId)
    {
        return new PoolSnapshot(
            poolId,
            PoolObjectKind.ManagedObject,
            PoolState.Unavailable,
            availableCount: 0,
            rentedCount: 0,
            capacity: 0,
            maxCapacity: 0,
            highWaterMark: 0,
            totalCreated: 0,
            totalRetired: 0,
            rentMisses: 0,
            invalidReturns: 0,
            ownerCount: 0,
            leakCandidateCount: 0);
    }

    private static void EnsureNonNegative(int value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Pool snapshot counts cannot be negative.");
        }
    }

    private static void EnsureNonNegative(long value, string parameterName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Pool snapshot counters cannot be negative.");
        }
    }
}
