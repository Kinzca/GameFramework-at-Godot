using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Actor-oriented facade over <see cref="IEntityService"/>.
/// </summary>
public sealed class ActorService : IActorService, IDiagnosticReporter
{
    /// <summary>Stable diagnostic code for non-actor handles.</summary>
    public const string NotActorCode = "gf.actor.handle.not_actor";

    private readonly bool _entityExplicitlyConfigured;
    private IEntityService? _entityService;
    private IEventBus? _eventBus;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private bool _ready;
    private bool _reporterRegistered;
    private EntityCommandStatus? _lastSpawnStatus;
    private EntityCommandStatus? _lastReleaseStatus;
    private string? _lastErrorCode;

    /// <summary>Creates an actor service that resolves <see cref="IEntityService"/> from the registry.</summary>
    public ActorService()
    {
    }

    /// <summary>Creates an actor service with an explicit entity service.</summary>
    public ActorService(IEntityService entityService)
    {
        _entityService = entityService ?? throw new ArgumentNullException(nameof(entityService));
        _entityExplicitlyConfigured = true;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-ACTOR";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IEntityService), typeof(IDiagnosticsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public string ReporterId => "gf.actor.health";

    /// <inheritdoc />
    public string SystemId => "GF-ACTOR";

    /// <inheritdoc />
    public IReadOnlyList<ActorSnapshot> Actors => EntitySnapshots()
        .Where(snapshot => snapshot.Kind == EntityKind.Actor)
        .Select(ToActorSnapshot)
        .ToArray();

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.Get<IEventBus>();
        if (!_entityExplicitlyConfigured)
        {
            _entityService = context.Services.Get<IEntityService>();
        }

        RegisterReporter(context.Diagnostics);
        _ready = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ready = false;
        _lastSpawnStatus = null;
        _lastReleaseStatus = null;
        _lastErrorCode = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public ActorHealthSnapshot GetHealthSnapshot()
    {
        var actors = Actors;
        return new ActorHealthSnapshot(
            _ready,
            actors.Count(actor => actor.State == EntityLifecycleState.Active),
            actors.Count(actor => actor.State == EntityLifecycleState.Recycled),
            actors.Count(actor => actor.State == EntityLifecycleState.Destroyed),
            _lastSpawnStatus,
            _lastReleaseStatus,
            _lastErrorCode);
    }

    /// <inheritdoc />
    public async Task<ActorSpawnResult> SpawnActorAsync(
        ActorSpawnRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var entityService = RequireEntityService();

        var result = await entityService
            .SpawnAsync(
                new EntitySpawnRequest(
                    request.ActorKey,
                    EntityKind.Actor,
                    request.SceneKey,
                    request.OwnerId,
                    Parent: null,
                    request.ResourceKey,
                    request.AllowRecycled,
                    request.Metadata),
                cancellationToken)
            .ConfigureAwait(false);

        CaptureSpawn(result.Status, result.ErrorCode);
        var actor = result.Entity is null ? null : ToActorSnapshot(result.Entity);
        if (result.Succeeded && actor is not null)
        {
            _eventBus?.Publish(new ActorSpawnedEvent(actor, result.Reused));
        }

        return new ActorSpawnResult(
            result.Status,
            result.Message,
            result.ErrorCode,
            Stopwatch.GetElapsedTime(started),
            actor,
            result.Reused,
            result.Diagnostics);
    }

    /// <inheritdoc />
    public async Task<ActorReleaseResult> ReleaseActorAsync(
        EntityHandle handle,
        EntityReleaseOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var entityService = RequireEntityService();

        if (!TryGetActor(handle, out var actor))
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                NotActorCode,
                "Actor handle rejected",
                "The handle does not point to an actor entity.",
                ("entity_id", handle.EntityId),
                ("generation", handle.Generation.ToString()));
            Report(diagnostic);
            CaptureRelease(EntityCommandStatus.InvalidRequest, diagnostic.Code);
            return new ActorReleaseResult(
                EntityCommandStatus.InvalidRequest,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Actor: null,
                options?.Mode ?? EntityReleaseMode.Destroy,
                [diagnostic]);
        }

        var effectiveOptions = options ?? new EntityReleaseOptions();
        var result = await entityService.ReleaseAsync(handle, effectiveOptions, cancellationToken).ConfigureAwait(false);
        CaptureRelease(result.Status, result.ErrorCode);
        var releasedActor = result.Entity is null ? actor : ToActorSnapshot(result.Entity);
        if (result.Succeeded)
        {
            _eventBus?.Publish(new ActorReleasedEvent(
                handle,
                effectiveOptions.Mode,
                releasedActor.State,
                effectiveOptions.Reason));
        }

        return new ActorReleaseResult(
            result.Status,
            result.Message,
            result.ErrorCode,
            Stopwatch.GetElapsedTime(started),
            releasedActor,
            effectiveOptions.Mode,
            result.Diagnostics);
    }

    /// <inheritdoc />
    public bool TryGetActor(EntityHandle handle, out ActorSnapshot actor)
    {
        ArgumentNullException.ThrowIfNull(handle);
        var entityService = RequireEntityService();
        if (entityService.TryGet(handle, out var snapshot) && snapshot.Kind == EntityKind.Actor)
        {
            actor = ToActorSnapshot(snapshot);
            return true;
        }

        actor = null!;
        return false;
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapshot = GetHealthSnapshot();
        var diagnostics = new List<FrameworkDiagnosticRecord>();

        if (!snapshot.Ready)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.actor.health.not_initialized",
                "Actor service is not initialized.",
                context.CapturedAtUtc));
        }

        if (snapshot.LastSpawnStatus is EntityCommandStatus.AdapterFailed or EntityCommandStatus.ResourceRejected ||
            snapshot.LastReleaseStatus == EntityCommandStatus.AdapterFailed)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.actor.health.last_operation_failed",
                "The last actor operation failed through the entity service boundary.",
                context.CapturedAtUtc));
        }

        var status = !snapshot.Ready
            ? HealthStatus.Unknown
            : diagnostics.Count == 0 ? HealthStatus.Healthy : HealthStatus.Degraded;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"ready={snapshot.Ready}, active={snapshot.ActiveActorCount}, recycled={snapshot.RecycledActorCount}, destroyed={snapshot.DestroyedActorCount}, last_error={snapshot.LastErrorCode ?? "none"}",
            diagnostics);
    }

    private IEntityService RequireEntityService()
    {
        return _entityService ?? throw new InvalidOperationException("Actor service requires IEntityService to be initialized.");
    }

    private IReadOnlyList<EntitySnapshot> EntitySnapshots()
    {
        return _entityService?.Snapshots ?? Array.Empty<EntitySnapshot>();
    }

    private static ActorSnapshot ToActorSnapshot(EntitySnapshot entity)
    {
        return new ActorSnapshot(
            entity.Handle,
            entity.EntityKey,
            entity.SceneKey,
            entity.OwnerId,
            entity.ResourceKey,
            entity.State,
            entity.RuntimeInstanceId);
    }

    private void CaptureSpawn(EntityCommandStatus status, string? errorCode)
    {
        _lastSpawnStatus = status;
        _lastErrorCode = errorCode;
    }

    private void CaptureRelease(EntityCommandStatus status, string? errorCode)
    {
        _lastReleaseStatus = status;
        _lastErrorCode = errorCode;
    }

    private void RegisterReporter(IFrameworkDiagnostics diagnostics)
    {
        if (_reporterRegistered || diagnostics is not IDiagnosticsService diagnosticsService)
        {
            return;
        }

        diagnosticsService.RegisterReporter(this);
        _reporterRegistered = true;
    }

    private void Report(FrameworkDiagnosticRecord diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            diagnostic.Title,
            diagnostic.Message,
            diagnostic.BlocksBoot,
            diagnostic.Context,
            diagnostic.Actions,
            diagnostic.RelatedAdrIds,
            diagnostic.RelatedTraceabilityIds,
            diagnostic.Audience);
    }

    private static FrameworkDiagnosticRecord Diagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        params (string Key, string Value)[] context)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-ACTOR",
            title,
            message,
            ActorActions(),
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            ["ADR-0005", "ADR-0021"],
            ["TR-systems-index-017", "TR-game-concept-008"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static FrameworkDiagnosticRecord HealthDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        DateTimeOffset capturedAtUtc)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-ACTOR",
            "Actor health diagnostic",
            message,
            ActorActions(),
            new Dictionary<string, string>(StringComparer.Ordinal),
            ["ADR-0021", "ADR-0016"],
            ["TR-systems-index-017", "TR-game-concept-008"],
            capturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> ActorActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect actor service",
                "Verify actor keys, entity handles, and actor/entity lifecycle alignment.",
                command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                documentPath: "ccgs-data/project-docs/architecture/adr-0021-entity-actor-runtime-boundary.md")
        ];
    }
}
