namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain descriptor used to register a framework object pool.
/// </summary>
public sealed record ObjectPoolDescriptor
{
    /// <summary>Creates an object-pool descriptor.</summary>
    public ObjectPoolDescriptor(
        string poolId,
        PoolObjectKind kind,
        Type itemType,
        string? resourceKey,
        int initialCapacity,
        int maxCapacity,
        PoolOverflowPolicy overflowPolicy,
        PoolResetPolicy resetPolicy,
        PoolParentPolicy parentPolicy,
        bool requiredForCoreBoot,
        FrameworkPackageCategory category,
        PoolReadyPolicy readyPolicy = PoolReadyPolicy.UsePoolHooks)
    {
        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Pool object kind must be defined.");
        }

        ArgumentNullException.ThrowIfNull(itemType);
        if (itemType.IsValueType)
        {
            throw new ArgumentException("Pool item type must be a reference type compatible with IObjectPoolService rent/return contracts.", nameof(itemType));
        }

        if (initialCapacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialCapacity), initialCapacity, "Initial capacity cannot be negative.");
        }

        if (maxCapacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCapacity), maxCapacity, "Maximum capacity cannot be negative.");
        }

        if (maxCapacity < initialCapacity)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCapacity), maxCapacity, "Maximum capacity cannot be lower than initial capacity.");
        }

        if (!Enum.IsDefined(overflowPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(overflowPolicy), overflowPolicy, "Pool overflow policy must be defined.");
        }

        if (!Enum.IsDefined(resetPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(resetPolicy), resetPolicy, "Pool reset policy must be defined.");
        }

        if (!Enum.IsDefined(parentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(parentPolicy), parentPolicy, "Pool parent policy must be defined.");
        }

        if (!Enum.IsDefined(readyPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(readyPolicy), readyPolicy, "Pool ready policy must be defined.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category), category, "Framework package category must be defined.");
        }

        if (!string.IsNullOrWhiteSpace(resourceKey) &&
            !GameFrameworkAtGodot.Core.ResourceKey.TryNormalize(resourceKey, out resourceKey))
        {
            throw new ArgumentException("Pool resource keys must use the framework resource-key convention.", nameof(resourceKey));
        }

        Kind = kind;
        ItemType = itemType;
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? null : resourceKey;
        InitialCapacity = initialCapacity;
        MaxCapacity = maxCapacity;
        OverflowPolicy = overflowPolicy;
        ResetPolicy = resetPolicy;
        ParentPolicy = parentPolicy;
        RequiredForCoreBoot = requiredForCoreBoot;
        Category = category;
        ReadyPolicy = readyPolicy;
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the kind of objects managed by the pool.</summary>
    public PoolObjectKind Kind { get; }

    /// <summary>Gets the expected item type.</summary>
    public Type ItemType { get; }

    /// <summary>Gets the optional resource key used by adapter-backed pools.</summary>
    public string? ResourceKey { get; }

    /// <summary>Gets the requested initial capacity.</summary>
    public int InitialCapacity { get; }

    /// <summary>Gets the requested maximum capacity.</summary>
    public int MaxCapacity { get; }

    /// <summary>Gets the overflow behavior.</summary>
    public PoolOverflowPolicy OverflowPolicy { get; }

    /// <summary>Gets the reset behavior.</summary>
    public PoolResetPolicy ResetPolicy { get; }

    /// <summary>Gets the adapter parent policy.</summary>
    public PoolParentPolicy ParentPolicy { get; }

    /// <summary>Gets whether this descriptor is required before Core boot succeeds.</summary>
    public bool RequiredForCoreBoot { get; }

    /// <summary>Gets the framework package category that owns the descriptor.</summary>
    public FrameworkPackageCategory Category { get; }

    /// <summary>Gets the ready re-entry policy for adapter-backed pools.</summary>
    public PoolReadyPolicy ReadyPolicy { get; }
}
