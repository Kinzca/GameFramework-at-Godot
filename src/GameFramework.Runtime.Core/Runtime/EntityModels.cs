namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Coarse entity category used by Core diagnostics and actor filtering.
/// </summary>
public enum EntityKind
{
    /// <summary>Generic framework entity.</summary>
    Entity = 0,

    /// <summary>Runtime actor controlled by gameplay or presentation code.</summary>
    Actor = 1,

    /// <summary>Scene-owned object that is not necessarily a gameplay actor.</summary>
    SceneObject = 2,

    /// <summary>Transient visual or audio effect entity.</summary>
    Effect = 3,

    /// <summary>Framework or project-specific entity category.</summary>
    Other = 4
}

/// <summary>
/// Lifecycle state tracked for a framework entity.
/// </summary>
public enum EntityLifecycleState
{
    /// <summary>The entity is active and can be queried by handle.</summary>
    Active = 0,

    /// <summary>The entity is inactive but may be reused by a future spawn request.</summary>
    Recycled = 1,

    /// <summary>The entity has been permanently destroyed.</summary>
    Destroyed = 2
}

/// <summary>
/// Release behavior requested by a caller.
/// </summary>
public enum EntityReleaseMode
{
    /// <summary>Destroy the entity and do not make it reusable.</summary>
    Destroy = 0,

    /// <summary>Recycle the entity for a compatible future spawn request.</summary>
    Recycle = 1
}

/// <summary>
/// Status returned by entity commands.
/// </summary>
public enum EntityCommandStatus
{
    /// <summary>The command completed successfully.</summary>
    Succeeded = 0,

    /// <summary>The command request was malformed.</summary>
    InvalidRequest = 1,

    /// <summary>No current entity matched the provided handle or id.</summary>
    NotFound = 2,

    /// <summary>The handle generation no longer matches the entity generation.</summary>
    StaleHandle = 3,

    /// <summary>The command is not valid for the entity's current lifecycle state.</summary>
    InvalidState = 4,

    /// <summary>The requested resource binding was rejected by GF-RESOURCE.</summary>
    ResourceRejected = 5,

    /// <summary>The runtime adapter failed to create, release, recycle, or rebind the entity.</summary>
    AdapterFailed = 6
}

/// <summary>
/// Stable entity handle with generation-based stale-handle detection.
/// </summary>
public sealed record EntityHandle
{
    /// <summary>Creates an entity handle.</summary>
    public EntityHandle(string entityId, int generation)
    {
        EntityId = EntityValidation.NormalizeEntityIdOrThrow(entityId);
        if (generation < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(generation), generation, "Entity generation must be positive.");
        }

        Generation = generation;
    }

    /// <summary>Gets the stable entity id.</summary>
    public string EntityId { get; }

    /// <summary>Gets the current handle generation.</summary>
    public int Generation { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"{EntityId}@{Generation}";
    }
}

/// <summary>
/// Entity spawn request accepted by <see cref="IEntityService"/>.
/// </summary>
public sealed record EntitySpawnRequest(
    string EntityKey,
    EntityKind Kind = EntityKind.Entity,
    string? SceneKey = null,
    string? OwnerId = null,
    EntityHandle? Parent = null,
    string? ResourceKey = null,
    bool AllowRecycled = true,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>
/// Entity release options.
/// </summary>
public sealed record EntityReleaseOptions(
    EntityReleaseMode Mode = EntityReleaseMode.Destroy,
    string Reason = "requested");

/// <summary>
/// Resource binding options for an active entity.
/// </summary>
public sealed record EntityResourceBindOptions(
    bool ValidateResource = true,
    bool LoadResource = false);

/// <summary>
/// Plain snapshot for one framework-managed entity.
/// </summary>
public sealed record EntitySnapshot
{
    /// <summary>Creates an entity snapshot.</summary>
    public EntitySnapshot(
        EntityHandle handle,
        string entityKey,
        EntityKind kind,
        EntityLifecycleState state,
        string? sceneKey,
        string? ownerId,
        string? parentEntityId,
        string? resourceKey,
        string? runtimeInstanceId,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        int recycleCount,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Handle = handle ?? throw new ArgumentNullException(nameof(handle));
        EntityKey = EntityValidation.NormalizeEntityKeyOrThrow(entityKey);
        Kind = kind;
        State = state;
        SceneKey = sceneKey;
        OwnerId = ownerId;
        ParentEntityId = parentEntityId;
        ResourceKey = resourceKey;
        RuntimeInstanceId = string.IsNullOrWhiteSpace(runtimeInstanceId) ? null : runtimeInstanceId.Trim();
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
        RecycleCount = recycleCount;
        Metadata = EntityValidation.NormalizeMetadata(metadata);
    }

    /// <summary>Gets the entity handle.</summary>
    public EntityHandle Handle { get; }

    /// <summary>Gets the stable entity key.</summary>
    public string EntityKey { get; }

    /// <summary>Gets the entity category.</summary>
    public EntityKind Kind { get; }

    /// <summary>Gets the lifecycle state.</summary>
    public EntityLifecycleState State { get; }

    /// <summary>Gets the owning scene key, when known.</summary>
    public string? SceneKey { get; }

    /// <summary>Gets the caller-provided owner id, when known.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets the parent entity id, when known.</summary>
    public string? ParentEntityId { get; }

    /// <summary>Gets the bound resource key, when present.</summary>
    public string? ResourceKey { get; }

    /// <summary>Gets an adapter-owned runtime instance id, never a raw Godot object.</summary>
    public string? RuntimeInstanceId { get; }

    /// <summary>Gets the creation timestamp.</summary>
    public DateTimeOffset CreatedAtUtc { get; }

    /// <summary>Gets the last lifecycle update timestamp.</summary>
    public DateTimeOffset UpdatedAtUtc { get; }

    /// <summary>Gets how many times this entity record has been recycled.</summary>
    public int RecycleCount { get; }

    /// <summary>Gets plain caller metadata.</summary>
    public IReadOnlyDictionary<string, string> Metadata { get; }
}

/// <summary>
/// Health snapshot for entity debug and diagnostics.
/// </summary>
public sealed record EntityHealthSnapshot(
    bool Ready,
    int ActiveCount,
    int RecycledCount,
    int DestroyedCount,
    int ActiveActorCount,
    int SceneCount,
    int ResourceBindingCount,
    EntityCommandStatus? LastSpawnStatus,
    EntityCommandStatus? LastReleaseStatus,
    EntityCommandStatus? LastBindStatus,
    string? LastErrorCode);

/// <summary>
/// Result returned by an entity spawn request.
/// </summary>
public sealed record EntitySpawnResult(
    EntityCommandStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Duration,
    EntitySnapshot? Entity,
    bool Reused,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
{
    /// <summary>Gets whether the spawn succeeded.</summary>
    public bool Succeeded => Status == EntityCommandStatus.Succeeded;

    /// <summary>Gets diagnostics associated with the result.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; init; } =
        Diagnostics ?? Array.Empty<FrameworkDiagnosticRecord>();
}

/// <summary>
/// Result returned by entity release, destroy, or recycle commands.
/// </summary>
public sealed record EntityReleaseResult(
    EntityCommandStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Duration,
    EntitySnapshot? Entity,
    EntityReleaseMode Mode,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
{
    /// <summary>Gets whether the command succeeded.</summary>
    public bool Succeeded => Status == EntityCommandStatus.Succeeded;

    /// <summary>Gets diagnostics associated with the result.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; init; } =
        Diagnostics ?? Array.Empty<FrameworkDiagnosticRecord>();
}

/// <summary>
/// Result returned by entity resource binding.
/// </summary>
public sealed record EntityResourceBindResult(
    EntityCommandStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Duration,
    EntitySnapshot? Entity,
    string? ResourceKey,
    bool LoadedResource,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
{
    /// <summary>Gets whether the command succeeded.</summary>
    public bool Succeeded => Status == EntityCommandStatus.Succeeded;

    /// <summary>Gets diagnostics associated with the result.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; init; } =
        Diagnostics ?? Array.Empty<FrameworkDiagnosticRecord>();
}

/// <summary>
/// Core entity service for creation, release, recycle, scene ownership, and resource binding.
/// </summary>
public interface IEntityService : IFrameworkService
{
    /// <summary>Gets all current entity snapshots, including recycled and destroyed records retained for diagnostics.</summary>
    IReadOnlyList<EntitySnapshot> Snapshots { get; }

    /// <summary>Gets a read-only health snapshot.</summary>
    EntityHealthSnapshot GetHealthSnapshot();

    /// <summary>Creates or reuses an entity record through the runtime adapter boundary.</summary>
    Task<EntitySpawnResult> SpawnAsync(EntitySpawnRequest request, CancellationToken cancellationToken);

    /// <summary>Destroys or recycles an active entity.</summary>
    Task<EntityReleaseResult> ReleaseAsync(
        EntityHandle handle,
        EntityReleaseOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Binds a resource key to an active entity.</summary>
    Task<EntityResourceBindResult> BindResourceAsync(
        EntityHandle handle,
        string resourceKey,
        EntityResourceBindOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Attempts to get an entity snapshot by handle.</summary>
    bool TryGet(EntityHandle handle, out EntitySnapshot snapshot);

    /// <summary>Gets active entities owned by one scene key.</summary>
    IReadOnlyList<EntitySnapshot> GetSceneEntities(string sceneKey);
}

/// <summary>
/// Published when an entity becomes active.
/// </summary>
public sealed record EntitySpawnedEvent(EntitySnapshot Entity, bool Reused);

/// <summary>
/// Published when an entity is released from active state.
/// </summary>
public sealed record EntityReleasedEvent(
    EntityHandle Handle,
    EntityReleaseMode Mode,
    EntityLifecycleState State,
    string Reason);

/// <summary>
/// Published when an entity enters the recycled pool.
/// </summary>
public sealed record EntityRecycledEvent(EntitySnapshot Entity, string Reason);

/// <summary>
/// Published when an entity is permanently destroyed.
/// </summary>
public sealed record EntityDestroyedEvent(EntitySnapshot Entity, string Reason);

/// <summary>
/// Published when an active entity resource binding changes.
/// </summary>
public sealed record EntityResourceBoundEvent(
    EntityHandle Handle,
    string ResourceKey,
    bool LoadedResource,
    string? RuntimeInstanceId);
