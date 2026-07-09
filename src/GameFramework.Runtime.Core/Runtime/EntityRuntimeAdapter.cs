namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Replaceable runtime adapter boundary for concrete entity instances.
/// </summary>
public interface IEntityRuntimeAdapter
{
    /// <summary>Gets a stable adapter name for diagnostics.</summary>
    string AdapterName { get; }

    /// <summary>Creates a runtime instance for a Core entity snapshot.</summary>
    Task<EntityRuntimeAdapterResult> CreateAsync(
        EntityRuntimeCreateRequest request,
        CancellationToken cancellationToken);

    /// <summary>Destroys a runtime instance for an active entity.</summary>
    Task<EntityRuntimeAdapterResult> DestroyAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken);

    /// <summary>Recycles a runtime instance for a future compatible spawn.</summary>
    Task<EntityRuntimeAdapterResult> RecycleAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken);

    /// <summary>Applies a resource binding to an existing runtime instance.</summary>
    Task<EntityRuntimeAdapterResult> BindResourceAsync(
        EntityRuntimeResourceBindRequest request,
        CancellationToken cancellationToken);
}

/// <summary>
/// Plain description of a resource that GF-RESOURCE loaded before adapter handoff.
/// </summary>
public sealed record EntityLoadedResourceInfo
{
    /// <summary>Creates a loaded resource descriptor without carrying the resource object across Core contracts.</summary>
    public EntityLoadedResourceInfo(string resourceKey, string resourceTypeName)
    {
        if (!EntityValidation.TryNormalizeResourceKey(resourceKey, out var normalizedResourceKey) ||
            normalizedResourceKey is null)
        {
            throw new ArgumentException("Loaded resource info requires a stable resource key.", nameof(resourceKey));
        }

        ResourceKey = normalizedResourceKey;
        ResourceTypeName = string.IsNullOrWhiteSpace(resourceTypeName)
            ? "Unknown"
            : resourceTypeName.Trim();
    }

    /// <summary>Gets the loaded resource key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets a diagnostic type label for the loaded resource.</summary>
    public string ResourceTypeName { get; }
}

/// <summary>
/// Runtime adapter create request.
/// </summary>
public sealed record EntityRuntimeCreateRequest(
    EntitySnapshot Entity,
    EntitySpawnRequest SpawnRequest,
    EntityLoadedResourceInfo? LoadedResource = null);

/// <summary>
/// Runtime adapter release request.
/// </summary>
public sealed record EntityRuntimeReleaseRequest(
    EntitySnapshot Entity,
    EntityReleaseOptions Options);

/// <summary>
/// Runtime adapter resource binding request.
/// </summary>
public sealed record EntityRuntimeResourceBindRequest(
    EntitySnapshot Entity,
    string ResourceKey,
    EntityResourceBindOptions Options,
    EntityLoadedResourceInfo? LoadedResource = null);

/// <summary>
/// Plain runtime adapter result.
/// </summary>
public sealed record EntityRuntimeAdapterResult(
    bool Succeeded,
    string Message,
    string? ErrorCode = null,
    string? RuntimeInstanceId = null)
{
    /// <summary>Creates a successful adapter result.</summary>
    public static EntityRuntimeAdapterResult Success(
        string message = "Entity runtime adapter completed.",
        string? runtimeInstanceId = null)
    {
        return new EntityRuntimeAdapterResult(true, message, RuntimeInstanceId: runtimeInstanceId);
    }

    /// <summary>Creates a failed adapter result.</summary>
    public static EntityRuntimeAdapterResult Failure(string message, string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new EntityRuntimeAdapterResult(false, message, errorCode);
    }
}

/// <summary>
/// Default adapter that tracks plain runtime instance ids without creating Godot nodes.
/// </summary>
public sealed class InMemoryEntityRuntimeAdapter : IEntityRuntimeAdapter
{
    /// <inheritdoc />
    public string AdapterName => "in-memory-entity-runtime";

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> CreateAsync(
        EntityRuntimeCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var runtimeId = request.Entity.RuntimeInstanceId ??
            $"entity-runtime.{request.Entity.Handle.EntityId}.{request.Entity.Handle.Generation}";
        return Task.FromResult(EntityRuntimeAdapterResult.Success("Entity runtime instance recorded.", runtimeId));
    }

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> DestroyAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(EntityRuntimeAdapterResult.Success("Entity runtime instance destroyed."));
    }

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> RecycleAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(EntityRuntimeAdapterResult.Success("Entity runtime instance recycled."));
    }

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> BindResourceAsync(
        EntityRuntimeResourceBindRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(EntityRuntimeAdapterResult.Success(
            "Entity runtime resource binding recorded.",
            request.Entity.RuntimeInstanceId));
    }
}
