namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Actor spawn request accepted by <see cref="IActorService"/>.
/// </summary>
public sealed record ActorSpawnRequest(
    string ActorKey,
    string? SceneKey = null,
    string? OwnerId = null,
    string? ResourceKey = null,
    bool AllowRecycled = true,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>
/// Plain actor snapshot backed by an entity snapshot.
/// </summary>
public sealed record ActorSnapshot(
    EntityHandle Handle,
    string ActorKey,
    string? SceneKey,
    string? OwnerId,
    string? ResourceKey,
    EntityLifecycleState State,
    string? RuntimeInstanceId);

/// <summary>
/// Health snapshot for actor debug and diagnostics.
/// </summary>
public sealed record ActorHealthSnapshot(
    bool Ready,
    int ActiveActorCount,
    int RecycledActorCount,
    int DestroyedActorCount,
    EntityCommandStatus? LastSpawnStatus,
    EntityCommandStatus? LastReleaseStatus,
    string? LastErrorCode);

/// <summary>
/// Result returned by actor spawn commands.
/// </summary>
public sealed record ActorSpawnResult(
    EntityCommandStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Duration,
    ActorSnapshot? Actor,
    bool Reused,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
{
    /// <summary>Gets whether the command succeeded.</summary>
    public bool Succeeded => Status == EntityCommandStatus.Succeeded;

    /// <summary>Gets diagnostics associated with the result.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; init; } =
        Diagnostics ?? Array.Empty<FrameworkDiagnosticRecord>();
}

/// <summary>
/// Result returned by actor release commands.
/// </summary>
public sealed record ActorReleaseResult(
    EntityCommandStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Duration,
    ActorSnapshot? Actor,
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
/// Actor-oriented facade over the Core entity service.
/// </summary>
public interface IActorService : IFrameworkService
{
    /// <summary>Gets current actor snapshots.</summary>
    IReadOnlyList<ActorSnapshot> Actors { get; }

    /// <summary>Gets a read-only health snapshot.</summary>
    ActorHealthSnapshot GetHealthSnapshot();

    /// <summary>Spawns an actor through <see cref="IEntityService"/>.</summary>
    Task<ActorSpawnResult> SpawnActorAsync(
        ActorSpawnRequest request,
        CancellationToken cancellationToken);

    /// <summary>Destroys or recycles an actor through <see cref="IEntityService"/>.</summary>
    Task<ActorReleaseResult> ReleaseActorAsync(
        EntityHandle handle,
        EntityReleaseOptions? options,
        CancellationToken cancellationToken);

    /// <summary>Attempts to resolve an actor by entity handle.</summary>
    bool TryGetActor(EntityHandle handle, out ActorSnapshot actor);
}

/// <summary>
/// Published when an actor is spawned through the actor facade.
/// </summary>
public sealed record ActorSpawnedEvent(ActorSnapshot Actor, bool Reused);

/// <summary>
/// Published when an actor is released through the actor facade.
/// </summary>
public sealed record ActorReleasedEvent(
    EntityHandle Handle,
    EntityReleaseMode Mode,
    EntityLifecycleState State,
    string Reason);
