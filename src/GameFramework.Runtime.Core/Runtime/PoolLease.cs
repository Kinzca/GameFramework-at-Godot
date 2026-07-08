namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain typed lease for a rented pooled item.
/// </summary>
public sealed record PoolLease<T> where T : class
{
    /// <summary>Creates a pool lease.</summary>
    public PoolLease(
        PoolHandle handle,
        T instance,
        string? ownerId,
        bool isTransientUnpooled)
    {
        if (!handle.IsValid)
        {
            throw new ArgumentException("Pool lease requires a valid handle.", nameof(handle));
        }

        ArgumentNullException.ThrowIfNull(instance);
        if (!string.IsNullOrWhiteSpace(ownerId) &&
            !PoolRentOptions.TryNormalizeOwner(ownerId, out ownerId))
        {
            throw new ArgumentException("Pool owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.", nameof(ownerId));
        }

        Handle = handle;
        Instance = instance;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        IsTransientUnpooled = isTransientUnpooled;
    }

    /// <summary>Gets the plain pool handle.</summary>
    public PoolHandle Handle { get; }

    /// <summary>Gets the rented instance.</summary>
    public T Instance { get; }

    /// <summary>Gets the normalized owner id, when supplied.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets whether this lease is outside pool storage and should not be returned to available items.</summary>
    public bool IsTransientUnpooled { get; }
}
