namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain context passed to managed pooled objects when they are returned.
/// </summary>
public sealed record PoolReturnContext
{
    /// <summary>Creates a return hook context.</summary>
    public PoolReturnContext(
        string poolId,
        PoolHandle handle,
        string? ownerId,
        PoolReturnReason reason,
        bool isTransientUnpooled)
    {
        var normalizedPoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!handle.IsValid)
        {
            throw new ArgumentException("Pool return context requires a valid handle.", nameof(handle));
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

        PoolId = normalizedPoolId;
        Handle = handle;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        Reason = reason;
        IsTransientUnpooled = isTransientUnpooled;
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the returned item handle.</summary>
    public PoolHandle Handle { get; }

    /// <summary>Gets the owner id, when supplied.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets why the item is being returned.</summary>
    public PoolReturnReason Reason { get; }

    /// <summary>Gets whether the item was outside pool storage.</summary>
    public bool IsTransientUnpooled { get; }
}
