namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level object-pool contract.
/// </summary>
public interface IObjectPoolService : IFrameworkService
{
    /// <summary>Gets whether this service is a concrete pool implementation or a Core fallback boundary.</summary>
    PoolFallbackStatus FallbackStatus { get; }

    /// <summary>Gets current plain snapshots for registered pools.</summary>
    IReadOnlyList<PoolSnapshot> Snapshots { get; }

    /// <summary>Registers a pool descriptor.</summary>
    PoolCommandResult RegisterPool(ObjectPoolDescriptor descriptor);

    /// <summary>Prewarms a registered pool.</summary>
    Task<PoolCommandResult> PrewarmAsync(
        string poolId,
        int count,
        PoolWarmupOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Rents an item from a registered pool.</summary>
    PoolRentResult<T> Rent<T>(
        string poolId,
        PoolRentOptions? options = null)
        where T : class;

    /// <summary>Returns a lease to its pool.</summary>
    PoolReturnResult Return<T>(
        PoolLease<T> lease,
        PoolReturnOptions? options = null)
        where T : class;

    /// <summary>Returns all active leases owned by one owner id.</summary>
    PoolCommandResult ReturnOwner(
        string ownerId,
        PoolReturnOptions? options = null);

    /// <summary>Attempts to get one pool snapshot.</summary>
    bool TryGetSnapshot(string poolId, out PoolSnapshot snapshot);

    /// <summary>Gets all current pool snapshots.</summary>
    IReadOnlyList<PoolSnapshot> GetAllSnapshots();

    /// <summary>Trims available items from a pool.</summary>
    PoolCommandResult Trim(
        string poolId,
        PoolTrimOptions? options = null);

    /// <summary>Disposes a pool and its owned items.</summary>
    PoolCommandResult DisposePool(
        string poolId,
        PoolDisposeOptions? options = null);
}
