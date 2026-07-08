namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for object-pool return requests.
/// </summary>
public sealed record PoolReturnResult
{
    private const string RedactedPoolId = "[redacted]";

    /// <summary>Creates a return result.</summary>
    public PoolReturnResult(
        PoolCommandStatus status,
        string poolId,
        PoolHandle? handle,
        string? ownerId,
        PoolReturnReason reason,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Pool return status must be defined.");
        }

        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Pool return reason must be defined.");
        }

        if (!string.IsNullOrWhiteSpace(ownerId) &&
            !PoolRentOptions.TryNormalizeOwner(ownerId, out ownerId))
        {
            throw new ArgumentException("Pool owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.", nameof(ownerId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var hasValidPoolId = GameFrameworkAtGodot.Core.PoolId.TryNormalize(poolId, out var normalizedPoolId);
        ValidateInvariants(status, handle, errorCode, hasValidPoolId, normalizedPoolId, nameof(poolId));

        Status = status;
        PoolId = hasValidPoolId ? normalizedPoolId : RedactedPoolId;
        Handle = handle;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        Reason = reason;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether a lease was returned.</summary>
    public bool Succeeded => Status == PoolCommandStatus.Returned;

    /// <summary>Gets the return status.</summary>
    public PoolCommandStatus Status { get; }

    /// <summary>Gets the normalized pool id or a redacted placeholder for invalid input.</summary>
    public string PoolId { get; }

    /// <summary>Gets the lease handle when available.</summary>
    public PoolHandle? Handle { get; }

    /// <summary>Gets the owner id when available.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets why the lease was returned.</summary>
    public PoolReturnReason Reason { get; }

    /// <summary>Gets the stable diagnostic code when return failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a returned result.</summary>
    public static PoolReturnResult Returned(PoolHandle handle, string? ownerId, PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.Returned, handle.PoolId, handle, ownerId, reason, errorCode: null, "Pooled item returned.");
    }

    /// <summary>Creates an invalid-lease result.</summary>
    public static PoolReturnResult InvalidLease(PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.InvalidLease, "pool.invalid.lease", handle: null, ownerId: null, reason, "gf.pool.lease.invalid", "Pool lease or handle is invalid.");
    }

    /// <summary>Creates a fallback-unavailable result.</summary>
    public static PoolReturnResult FallbackUnavailable(PoolHandle handle, string? ownerId, PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.FallbackUnavailable, handle.PoolId, handle, ownerId, reason, "gf.pool.service.unavailable", "No concrete object-pool implementation is registered.");
    }

    /// <summary>Creates a pool-not-found result.</summary>
    public static PoolReturnResult PoolNotFound(PoolHandle handle, string? ownerId, PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.PoolNotFound, handle.PoolId, handle, ownerId, reason, "gf.pool.not_found", "Object pool is not registered.");
    }

    /// <summary>Creates a disposed-pool return result.</summary>
    public static PoolReturnResult Disposed(PoolHandle handle, string? ownerId, PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.Disposed, handle.PoolId, handle, ownerId, reason, "gf.pool.disposed", "Object pool is disposed.");
    }

    /// <summary>Creates a lifecycle-hook-failed return result.</summary>
    public static PoolReturnResult HookFailed(PoolHandle handle, string? ownerId, PoolReturnReason reason)
    {
        return new PoolReturnResult(PoolCommandStatus.HookFailed, handle.PoolId, handle, ownerId, reason, "gf.pool.hook.failed", "Pooled item return hook failed and the item was retired.");
    }

    /// <summary>Creates a scene-node lifecycle-failed return result.</summary>
    public static PoolReturnResult LifecycleFailed(PoolHandle handle, string? ownerId, PoolReturnReason reason, string? errorCode = null, string? message = null)
    {
        return new PoolReturnResult(
            PoolCommandStatus.HookFailed,
            handle.PoolId,
            handle,
            ownerId,
            reason,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.pool.scene.lifecycle_failed" : errorCode,
            string.IsNullOrWhiteSpace(message) ? "Scene-node pool lifecycle operation failed and the item was retired." : message);
    }

    private static void ValidateInvariants(
        PoolCommandStatus status,
        PoolHandle? handle,
        string? errorCode,
        bool hasValidPoolId,
        string normalizedPoolId,
        string poolIdParameterName)
    {
        if (status == PoolCommandStatus.Returned)
        {
            if (!hasValidPoolId)
            {
                throw new ArgumentException("Successful pool return results require a valid pool id.", poolIdParameterName);
            }

            if (handle is not { IsValid: true })
            {
                throw new ArgumentException("Successful pool return results must include a valid handle.", nameof(handle));
            }

            if (!string.Equals(normalizedPoolId, handle.Value.PoolId, StringComparison.Ordinal))
            {
                throw new ArgumentException("Successful pool return result pool id must match the returned handle pool id.", nameof(handle));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful pool return results cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed pool return results must include a stable error code.", nameof(errorCode));
        }
    }
}
