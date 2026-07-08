namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Adapter boundary used by resource-keyed scene-node pools to keep engine objects out of Core diagnostics.
/// </summary>
public interface ISceneNodePoolLifecycleAdapter
{
    /// <summary>Gets a stable adapter name for diagnostics.</summary>
    string AdapterName { get; }

    /// <summary>Gets whether this adapter can run request-ready before pooled item re-entry.</summary>
    bool SupportsRequestReady { get; }

    /// <summary>Gets whether the current caller can safely run scene-node lifecycle operations.</summary>
    bool IsLifecycleThread { get; }

    /// <summary>Creates one scene-node instance from a loaded scene resource.</summary>
    SceneNodePoolInstantiateResult Instantiate(SceneNodePoolInstantiateRequest request);

    /// <summary>Moves a reusable instance into inactive storage.</summary>
    SceneNodePoolLifecycleResult StoreInactive(SceneNodePoolLifecycleRequest request);

    /// <summary>Hands a reusable instance to its caller or active parent.</summary>
    SceneNodePoolLifecycleResult Activate(SceneNodePoolLifecycleRequest request);

    /// <summary>Moves a returned reusable instance back to inactive storage.</summary>
    SceneNodePoolLifecycleResult Deactivate(SceneNodePoolLifecycleRequest request);

    /// <summary>Requests ready-style re-entry work when the descriptor opted in.</summary>
    SceneNodePoolLifecycleResult RequestReady(SceneNodePoolLifecycleRequest request);

    /// <summary>Safely disposes an instance that must not be reused.</summary>
    SceneNodePoolLifecycleResult Dispose(SceneNodePoolLifecycleRequest request);

    /// <summary>Returns whether an instance is still valid for reuse.</summary>
    bool IsInstanceValid(object instance);

    /// <summary>Returns whether an instance is already queued for adapter-side disposal.</summary>
    bool IsQueuedForDeletion(object instance);
}

/// <summary>
/// Plain request used when creating one adapter-backed pooled instance.
/// </summary>
public sealed record SceneNodePoolInstantiateRequest
{
    /// <summary>Creates an instantiate request.</summary>
    public SceneNodePoolInstantiateRequest(
        string poolId,
        string resourceKey,
        object loadedResource,
        Type expectedRootType,
        PoolReadyPolicy readyPolicy)
    {
        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        ResourceKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        ArgumentNullException.ThrowIfNull(loadedResource);
        ArgumentNullException.ThrowIfNull(expectedRootType);
        if (expectedRootType.IsValueType)
        {
            throw new ArgumentException("Expected scene-node root type must be a reference type.", nameof(expectedRootType));
        }

        if (!Enum.IsDefined(readyPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(readyPolicy), readyPolicy, "Pool ready policy must be defined.");
        }

        LoadedResource = loadedResource;
        ExpectedRootType = expectedRootType;
        ReadyPolicy = readyPolicy;
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the normalized resource key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the adapter-local loaded scene resource.</summary>
    public object LoadedResource { get; }

    /// <summary>Gets the expected root runtime type.</summary>
    public Type ExpectedRootType { get; }

    /// <summary>Gets the ready policy requested by the descriptor.</summary>
    public PoolReadyPolicy ReadyPolicy { get; }
}

/// <summary>
/// Plain request used for scene-node lifecycle adapter operations.
/// </summary>
public sealed record SceneNodePoolLifecycleRequest
{
    /// <summary>Creates a lifecycle request.</summary>
    public SceneNodePoolLifecycleRequest(
        string poolId,
        PoolHandle handle,
        object instance,
        string? ownerId,
        string? parentHint,
        PoolParentPolicy parentPolicy,
        bool isTransientUnpooled,
        PoolReturnReason reason,
        string operation)
    {
        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!handle.IsValid)
        {
            throw new ArgumentException("Scene-node lifecycle requests require a valid pool handle.", nameof(handle));
        }

        ArgumentNullException.ThrowIfNull(instance);
        if (!string.IsNullOrWhiteSpace(ownerId) &&
            !PoolRentOptions.TryNormalizeOwner(ownerId, out ownerId))
        {
            throw new ArgumentException("Pool owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.", nameof(ownerId));
        }

        if (!Enum.IsDefined(parentPolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(parentPolicy), parentPolicy, "Pool parent policy must be defined.");
        }

        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Pool return reason must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        Handle = handle;
        Instance = instance;
        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        ParentHint = string.IsNullOrWhiteSpace(parentHint) ? null : parentHint.Trim();
        ParentPolicy = parentPolicy;
        IsTransientUnpooled = isTransientUnpooled;
        Reason = reason;
        Operation = operation.Trim();
    }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the plain pool handle.</summary>
    public PoolHandle Handle { get; }

    /// <summary>Gets the adapter-local instance.</summary>
    public object Instance { get; }

    /// <summary>Gets the normalized owner id.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets the adapter-local parent hint.</summary>
    public string? ParentHint { get; }

    /// <summary>Gets the parent policy.</summary>
    public PoolParentPolicy ParentPolicy { get; }

    /// <summary>Gets whether the instance is transient and must be disposed on return.</summary>
    public bool IsTransientUnpooled { get; }

    /// <summary>Gets the return or disposal reason.</summary>
    public PoolReturnReason Reason { get; }

    /// <summary>Gets the stable operation name.</summary>
    public string Operation { get; }
}

/// <summary>
/// Plain result for scene-node lifecycle adapter operations.
/// </summary>
public sealed record SceneNodePoolLifecycleResult
{
    /// <summary>Creates a lifecycle result.</summary>
    public SceneNodePoolLifecycleResult(
        bool succeeded,
        string? errorCode,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (!succeeded && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed scene-node lifecycle results require a stable error code.", nameof(errorCode));
        }

        if (succeeded && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful scene-node lifecycle results cannot include an error code.", nameof(errorCode));
        }

        Succeeded = succeeded;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the lifecycle operation succeeded.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the stable error code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful lifecycle result.</summary>
    public static SceneNodePoolLifecycleResult Ok(string message)
    {
        return new SceneNodePoolLifecycleResult(succeeded: true, errorCode: null, message);
    }

    /// <summary>Creates a failed lifecycle result.</summary>
    public static SceneNodePoolLifecycleResult Failed(string errorCode, string message)
    {
        return new SceneNodePoolLifecycleResult(succeeded: false, errorCode, message);
    }
}

/// <summary>
/// Plain result for scene-node instantiation.
/// </summary>
public sealed record SceneNodePoolInstantiateResult
{
    /// <summary>Creates an instantiation result.</summary>
    public SceneNodePoolInstantiateResult(
        object? instance,
        string? errorCode,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (instance is null && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed scene-node instantiation results require a stable error code.", nameof(errorCode));
        }

        if (instance is not null && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful scene-node instantiation results cannot include an error code.", nameof(errorCode));
        }

        Instance = instance;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the created adapter-local instance when successful.</summary>
    public object? Instance { get; }

    /// <summary>Gets the stable error code when instantiation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable message.</summary>
    public string Message { get; }

    /// <summary>Gets whether instantiation succeeded.</summary>
    public bool Succeeded => Instance is not null;

    /// <summary>Creates a successful instantiation result.</summary>
    public static SceneNodePoolInstantiateResult Created(object instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return new SceneNodePoolInstantiateResult(instance, errorCode: null, "Scene-node instance created.");
    }

    /// <summary>Creates a failed instantiation result.</summary>
    public static SceneNodePoolInstantiateResult Failed(string errorCode, string message)
    {
        return new SceneNodePoolInstantiateResult(instance: null, errorCode, message);
    }
}
