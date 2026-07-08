namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for object-pool rent requests.
/// </summary>
public sealed record PoolRentResult<T> where T : class
{
    private const string RedactedPoolId = "[redacted]";

    /// <summary>Creates a rent result.</summary>
    public PoolRentResult(
        PoolCommandStatus status,
        string poolId,
        PoolLease<T>? lease,
        Type requestedType,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Pool rent status must be defined.");
        }

        ArgumentNullException.ThrowIfNull(requestedType);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var hasValidPoolId = GameFrameworkAtGodot.Core.PoolId.TryNormalize(poolId, out var normalizedPoolId);
        ValidateInvariants(status, lease, requestedType, errorCode, hasValidPoolId, normalizedPoolId, nameof(poolId));

        Status = status;
        PoolId = hasValidPoolId ? normalizedPoolId : RedactedPoolId;
        Lease = lease;
        RequestedType = requestedType;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether an item was rented.</summary>
    public bool Succeeded => Status == PoolCommandStatus.Rented;

    /// <summary>Gets the rent status.</summary>
    public PoolCommandStatus Status { get; }

    /// <summary>Gets the normalized pool id or a redacted placeholder for invalid input.</summary>
    public string PoolId { get; }

    /// <summary>Gets the lease when rent succeeded.</summary>
    public PoolLease<T>? Lease { get; }

    /// <summary>Gets the requested runtime type.</summary>
    public Type RequestedType { get; }

    /// <summary>Gets the stable diagnostic code when rent failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful rent result.</summary>
    public static PoolRentResult<T> Rented(string poolId, PoolLease<T> lease)
    {
        return new PoolRentResult<T>(PoolCommandStatus.Rented, poolId, lease, typeof(T), errorCode: null, "Pooled item rented.");
    }

    /// <summary>Creates an invalid-pool-id result.</summary>
    public static PoolRentResult<T> InvalidPoolId(string? poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.InvalidPoolId, poolId ?? string.Empty, lease: null, typeof(T), "gf.pool.id.invalid", "Pool id is empty or malformed.");
    }

    /// <summary>Creates a fallback-unavailable result.</summary>
    public static PoolRentResult<T> FallbackUnavailable(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.FallbackUnavailable, poolId, lease: null, typeof(T), "gf.pool.service.unavailable", "No concrete object-pool implementation is registered.");
    }

    /// <summary>Creates a pool-not-found result.</summary>
    public static PoolRentResult<T> PoolNotFound(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.PoolNotFound, poolId, lease: null, typeof(T), "gf.pool.not_found", "Object pool is not registered.");
    }

    /// <summary>Creates a type-mismatch result.</summary>
    public static PoolRentResult<T> TypeMismatch(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.TypeMismatch, poolId, lease: null, typeof(T), "gf.pool.type_mismatch", "Requested type does not match the pool descriptor.");
    }

    /// <summary>Creates a capacity-exhausted result.</summary>
    public static PoolRentResult<T> CapacityExhausted(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.CapacityExhausted, poolId, lease: null, typeof(T), "gf.pool.capacity_exhausted", "Object pool capacity is exhausted.");
    }

    /// <summary>Creates a disposed-pool result.</summary>
    public static PoolRentResult<T> Disposed(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.Disposed, poolId, lease: null, typeof(T), "gf.pool.disposed", "Object pool is disposed.");
    }

    /// <summary>Creates a lifecycle-hook-failed rent result.</summary>
    public static PoolRentResult<T> HookFailed(string poolId)
    {
        return new PoolRentResult<T>(PoolCommandStatus.HookFailed, poolId, lease: null, typeof(T), "gf.pool.hook.failed", "Pooled item rent hook failed and the item was retired.");
    }

    /// <summary>Creates a resource-load-failed rent result.</summary>
    public static PoolRentResult<T> ResourceLoadFailed(string poolId, string? errorCode = null, string? message = null)
    {
        return new PoolRentResult<T>(
            PoolCommandStatus.ResourceLoadFailed,
            poolId,
            lease: null,
            typeof(T),
            string.IsNullOrWhiteSpace(errorCode) ? "gf.pool.scene.resource_load_failed" : errorCode,
            string.IsNullOrWhiteSpace(message) ? "Scene-node pool resource load failed." : message);
    }

    private static void ValidateInvariants(
        PoolCommandStatus status,
        PoolLease<T>? lease,
        Type requestedType,
        string? errorCode,
        bool hasValidPoolId,
        string normalizedPoolId,
        string poolIdParameterName)
    {
        if (status == PoolCommandStatus.Rented)
        {
            if (!hasValidPoolId)
            {
                throw new ArgumentException("Successful pool rent results require a valid pool id.", poolIdParameterName);
            }

            if (lease is null)
            {
                throw new ArgumentException("Successful pool rent results must include a lease.", nameof(lease));
            }

            if (!string.Equals(normalizedPoolId, lease.Handle.PoolId, StringComparison.Ordinal))
            {
                throw new ArgumentException("Successful pool rent result pool id must match the lease handle pool id.", nameof(lease));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful pool rent results cannot include an error code.", nameof(errorCode));
            }

            if (!requestedType.IsAssignableFrom(lease.Instance.GetType()))
            {
                throw new ArgumentException("Pool rent result lease instance must match the requested type.", nameof(lease));
            }

            return;
        }

        if (lease is not null)
        {
            throw new ArgumentException("Failed pool rent results cannot include a lease.", nameof(lease));
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed pool rent results must include a stable error code.", nameof(errorCode));
        }
    }
}
