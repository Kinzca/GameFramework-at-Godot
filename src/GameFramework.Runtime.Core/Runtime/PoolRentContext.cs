namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain context passed to managed pooled objects when they are rented.
/// </summary>
public sealed record PoolRentContext
{
    /// <summary>Creates a rent hook context.</summary>
    public PoolRentContext(
        string poolId,
        PoolHandle handle,
        string? ownerId,
        bool isTransientUnpooled,
        string? reason)
    {
        var normalizedPoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!handle.IsValid)
        {
            throw new ArgumentException("Pool rent context requires a valid handle.", nameof(handle));
        }

        if (!string.IsNullOrWhiteSpace(ownerId) &&
            !PoolRentOptions.TryNormalizeOwner(ownerId, out ownerId))
        {
            throw new ArgumentException("Pool owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.", nameof(ownerId));
        }

        PoolId = normalizedPoolId;
        Handle = handle;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        IsTransientUnpooled = isTransientUnpooled;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the rented item handle.</summary>
    public PoolHandle Handle { get; }

    /// <summary>Gets the owner id, when supplied.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets whether the item is outside pool storage.</summary>
    public bool IsTransientUnpooled { get; }

    /// <summary>Gets the caller-readable rent reason, when supplied.</summary>
    public string? Reason { get; }
}
