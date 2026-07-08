namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for object-pool registration, warmup, owner cleanup, trim, and dispose commands.
/// </summary>
public sealed record PoolCommandResult
{
    private const string RedactedPoolId = "[redacted]";

    /// <summary>Creates a pool command result.</summary>
    public PoolCommandResult(
        PoolCommandStatus status,
        string poolId,
        int affectedCount,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Pool command status must be defined.");
        }

        if (affectedCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(affectedCount), affectedCount, "Affected count cannot be negative.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        var hasValidPoolId = GameFrameworkAtGodot.Core.PoolId.TryNormalize(poolId, out var normalizedPoolId);
        ValidateInvariants(status, errorCode, hasValidPoolId, nameof(poolId));

        Status = status;
        PoolId = hasValidPoolId ? normalizedPoolId : RedactedPoolId;
        AffectedCount = affectedCount;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the command completed successfully.</summary>
    public bool Succeeded => Status is PoolCommandStatus.Registered
        or PoolCommandStatus.Warmed
        or PoolCommandStatus.OwnerReturned
        or PoolCommandStatus.Trimmed
        or PoolCommandStatus.Disposed
        or PoolCommandStatus.NoOp;

    /// <summary>Gets the command status.</summary>
    public PoolCommandStatus Status { get; }

    /// <summary>Gets the normalized pool id or a redacted placeholder for invalid input.</summary>
    public string PoolId { get; }

    /// <summary>Gets the number of items or leases affected by the command.</summary>
    public int AffectedCount { get; }

    /// <summary>Gets the stable diagnostic code when the command failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a registered result.</summary>
    public static PoolCommandResult Registered(string poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.Registered, poolId, affectedCount: 0, errorCode: null, "Object pool descriptor registered.");
    }

    /// <summary>Creates a warmed result.</summary>
    public static PoolCommandResult Warmed(string poolId, int affectedCount)
    {
        return new PoolCommandResult(PoolCommandStatus.Warmed, poolId, affectedCount, errorCode: null, "Object pool warmed.");
    }

    /// <summary>Creates a no-op result.</summary>
    public static PoolCommandResult NoOp(string poolId, string message)
    {
        return new PoolCommandResult(PoolCommandStatus.NoOp, poolId, affectedCount: 0, errorCode: null, message);
    }

    /// <summary>Creates an already-registered result.</summary>
    public static PoolCommandResult AlreadyRegistered(string poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.AlreadyRegistered, poolId, affectedCount: 0, "gf.pool.already_registered", "Object pool descriptor is already registered.");
    }

    /// <summary>Creates an invalid-descriptor result.</summary>
    public static PoolCommandResult InvalidDescriptor(string? poolId, string message)
    {
        return new PoolCommandResult(PoolCommandStatus.InvalidDescriptor, poolId ?? string.Empty, affectedCount: 0, "gf.pool.descriptor.invalid", message);
    }

    /// <summary>Creates an invalid-pool-id result.</summary>
    public static PoolCommandResult InvalidPoolId(string? poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.InvalidPoolId, poolId ?? string.Empty, affectedCount: 0, "gf.pool.id.invalid", "Pool id is empty or malformed.");
    }

    /// <summary>Creates an invalid-count result.</summary>
    public static PoolCommandResult InvalidCount(string poolId, string message)
    {
        return new PoolCommandResult(PoolCommandStatus.InvalidCount, poolId, affectedCount: 0, "gf.pool.count.invalid", message);
    }

    /// <summary>Creates a fallback-unavailable result.</summary>
    public static PoolCommandResult FallbackUnavailable(string poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.FallbackUnavailable, poolId, affectedCount: 0, "gf.pool.service.unavailable", "No concrete object-pool implementation is registered.");
    }

    /// <summary>Creates a pool-not-found result.</summary>
    public static PoolCommandResult PoolNotFound(string poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.PoolNotFound, poolId, affectedCount: 0, "gf.pool.not_found", "Object pool is not registered.");
    }

    /// <summary>Creates a trimmed result.</summary>
    public static PoolCommandResult Trimmed(string poolId, int affectedCount)
    {
        return new PoolCommandResult(PoolCommandStatus.Trimmed, poolId, affectedCount, errorCode: null, "Object pool trimmed.");
    }

    /// <summary>Creates a disposed result.</summary>
    public static PoolCommandResult Disposed(string poolId, int affectedCount)
    {
        return new PoolCommandResult(PoolCommandStatus.Disposed, poolId, affectedCount, errorCode: null, "Object pool disposed.");
    }

    /// <summary>Creates an invalid-owner result.</summary>
    public static PoolCommandResult InvalidOwner(string? ownerId)
    {
        _ = ownerId;
        return new PoolCommandResult(PoolCommandStatus.InvalidOwner, "pool.invalid.owner", affectedCount: 0, "gf.pool.owner.invalid", "Pool owner id is empty or malformed.");
    }

    /// <summary>Creates a cancelled result.</summary>
    public static PoolCommandResult Cancelled(string poolId)
    {
        return new PoolCommandResult(PoolCommandStatus.Cancelled, poolId, affectedCount: 0, "gf.pool.command.cancelled", "Object-pool command was cancelled.");
    }

    /// <summary>Creates a resource-load-failed result.</summary>
    public static PoolCommandResult ResourceLoadFailed(string poolId, string message, string? errorCode = null)
    {
        return new PoolCommandResult(
            PoolCommandStatus.ResourceLoadFailed,
            poolId,
            affectedCount: 0,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.pool.scene.resource_load_failed" : errorCode,
            message);
    }

    private static void ValidateInvariants(
        PoolCommandStatus status,
        string? errorCode,
        bool hasValidPoolId,
        string poolIdParameterName)
    {
        if (status is PoolCommandStatus.Registered
            or PoolCommandStatus.Warmed
            or PoolCommandStatus.OwnerReturned
            or PoolCommandStatus.Trimmed
            or PoolCommandStatus.Disposed
            or PoolCommandStatus.NoOp)
        {
            if (!hasValidPoolId)
            {
                throw new ArgumentException("Successful pool command results require a valid pool id.", poolIdParameterName);
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful pool command results cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed pool command results must include a stable error code.", nameof(errorCode));
        }
    }
}
