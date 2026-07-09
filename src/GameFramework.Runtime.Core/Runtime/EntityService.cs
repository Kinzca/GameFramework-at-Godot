using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned entity lifecycle service.
/// </summary>
public sealed class EntityService : IEntityService, IDiagnosticReporter
{
    /// <summary>Stable diagnostic code for missing entity handles.</summary>
    public const string EntityNotFoundCode = "gf.entity.handle.not_found";

    /// <summary>Stable diagnostic code for stale entity handles.</summary>
    public const string StaleHandleCode = "gf.entity.handle.stale";

    /// <summary>Stable diagnostic code for invalid entity lifecycle states.</summary>
    public const string InvalidStateCode = "gf.entity.state.invalid";

    /// <summary>Stable diagnostic code for rejected resource bindings.</summary>
    public const string ResourceRejectedCode = "gf.entity.resource.rejected";

    /// <summary>Stable diagnostic code for runtime adapter failures.</summary>
    public const string AdapterFailedCode = "gf.entity.adapter.failed";

    private readonly object _sync = new();
    private readonly Dictionary<string, EntityRecord> _records = new(StringComparer.Ordinal);
    private readonly Dictionary<string, EntityRecord> _active = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Queue<EntityRecord>> _recycledByKey = new(StringComparer.Ordinal);
    private readonly bool _adapterExplicitlyConfigured;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private IResourceService? _resourceService;
    private IEntityRuntimeAdapter _runtimeAdapter;
    private bool _ready;
    private bool _reporterRegistered;
    private int _nextEntitySequence;
    private EntityCommandStatus? _lastSpawnStatus;
    private EntityCommandStatus? _lastReleaseStatus;
    private EntityCommandStatus? _lastBindStatus;
    private string? _lastErrorCode;

    /// <summary>Creates an entity service that resolves its runtime adapter from the service registry when available.</summary>
    public EntityService()
        : this(null)
    {
    }

    /// <summary>Creates an entity service with an explicit runtime adapter.</summary>
    public EntityService(IEntityRuntimeAdapter? runtimeAdapter)
    {
        _runtimeAdapter = runtimeAdapter ?? new InMemoryEntityRuntimeAdapter();
        _adapterExplicitlyConfigured = runtimeAdapter is not null;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-ENTITY";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IResourceService), typeof(ISceneService), typeof(IObjectPoolService), typeof(IEntityRuntimeAdapter)];

    /// <inheritdoc />
    public string ReporterId => "gf.entity.health";

    /// <inheritdoc />
    public string SystemId => "GF-ENTITY";

    /// <inheritdoc />
    public IReadOnlyList<EntitySnapshot> Snapshots
    {
        get
        {
            lock (_sync)
            {
                return _records.Values
                    .OrderBy(record => record.EntityId, StringComparer.Ordinal)
                    .Select(record => record.ToSnapshot())
                    .ToArray();
            }
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.Get<IEventBus>();
        if (context.Services.TryGet<IResourceService>(out var resourceService))
        {
            _resourceService = resourceService;
        }

        if (!_adapterExplicitlyConfigured &&
            context.Services.TryGet<IEntityRuntimeAdapter>(out var runtimeAdapter))
        {
            _runtimeAdapter = runtimeAdapter;
        }

        RegisterReporter(context.Diagnostics);
        lock (_sync)
        {
            _ready = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _records.Clear();
            _active.Clear();
            _recycledByKey.Clear();
            _ready = false;
            _lastSpawnStatus = null;
            _lastReleaseStatus = null;
            _lastBindStatus = null;
            _lastErrorCode = null;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public EntityHealthSnapshot GetHealthSnapshot()
    {
        lock (_sync)
        {
            return new EntityHealthSnapshot(
                _ready,
                _records.Values.Count(record => record.State == EntityLifecycleState.Active),
                _records.Values.Count(record => record.State == EntityLifecycleState.Recycled),
                _records.Values.Count(record => record.State == EntityLifecycleState.Destroyed),
                _records.Values.Count(record => record.State == EntityLifecycleState.Active && record.Kind == EntityKind.Actor),
                _records.Values
                    .Where(record => record.State == EntityLifecycleState.Active && record.SceneKey is not null)
                    .Select(record => record.SceneKey)
                    .Distinct(StringComparer.Ordinal)
                    .Count(),
                _records.Values.Count(record => record.State == EntityLifecycleState.Active && record.ResourceKey is not null),
                _lastSpawnStatus,
                _lastReleaseStatus,
                _lastBindStatus,
                _lastErrorCode);
        }
    }

    /// <inheritdoc />
    public async Task<EntitySpawnResult> SpawnAsync(
        EntitySpawnRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();

        var validation = ValidateSpawnRequest(request);
        if (validation.Diagnostic is not null)
        {
            Report(validation.Diagnostic);
            CaptureSpawn(validation.Status, validation.Diagnostic.Code);
            return new EntitySpawnResult(
                validation.Status,
                validation.Diagnostic.Message,
                validation.Diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                Reused: false,
                Diagnostics: [validation.Diagnostic]);
        }

        var resource = await ValidateResourceBindingAsync(
                validation.ResourceKey,
                loadResource: false,
                cancellationToken)
            .ConfigureAwait(false);
        if (resource.Diagnostic is not null)
        {
            Report(resource.Diagnostic);
            CaptureSpawn(EntityCommandStatus.ResourceRejected, resource.Diagnostic.Code);
            return new EntitySpawnResult(
                EntityCommandStatus.ResourceRejected,
                resource.Diagnostic.Message,
                resource.Diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                Reused: false,
                Diagnostics: [resource.Diagnostic]);
        }

        var prepared = PrepareSpawnRecord(request, validation);
        EntityRuntimeAdapterResult adapterResult;
        try
        {
            adapterResult = await _runtimeAdapter
                .CreateAsync(
                    new EntityRuntimeCreateRequest(prepared.AdapterSnapshot, request, resource.LoadedResource),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            adapterResult = EntityRuntimeAdapterResult.Failure(
                $"Entity runtime adapter threw during create: {ex.GetType().Name}.",
                AdapterFailedCode);
        }

        if (!adapterResult.Succeeded)
        {
            if (prepared.Reused)
            {
                RequeuePreparedRecord(prepared.Record);
            }

            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                adapterResult.ErrorCode ?? AdapterFailedCode,
                "Entity runtime adapter create failed",
                adapterResult.Message,
                ("entity_key", validation.EntityKey),
                ("adapter", _runtimeAdapter.AdapterName));
            Report(diagnostic);
            CaptureSpawn(EntityCommandStatus.AdapterFailed, diagnostic.Code);
            return new EntitySpawnResult(
                EntityCommandStatus.AdapterFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                prepared.Reused,
                [diagnostic]);
        }

        var snapshot = CommitSpawn(prepared, adapterResult.RuntimeInstanceId);
        CaptureSpawn(EntityCommandStatus.Succeeded, null);
        _eventBus?.Publish(new EntitySpawnedEvent(snapshot, prepared.Reused));

        return new EntitySpawnResult(
            EntityCommandStatus.Succeeded,
            prepared.Reused ? "Entity reused from recycled state." : "Entity spawned.",
            null,
            Stopwatch.GetElapsedTime(started),
            snapshot,
            prepared.Reused);
    }

    /// <inheritdoc />
    public async Task<EntityReleaseResult> ReleaseAsync(
        EntityHandle handle,
        EntityReleaseOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var effectiveOptions = options ?? new EntityReleaseOptions();

        var resolution = ResolveActive(handle);
        if (resolution.Diagnostic is not null || resolution.Record is null)
        {
            var diagnostic = resolution.Diagnostic!;
            Report(diagnostic);
            CaptureRelease(resolution.Status, diagnostic.Code);
            return new EntityReleaseResult(
                resolution.Status,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                effectiveOptions.Mode,
                [diagnostic]);
        }

        var activeSnapshot = resolution.Record.ToSnapshot();
        EntityRuntimeAdapterResult adapterResult;
        try
        {
            var adapterRequest = new EntityRuntimeReleaseRequest(activeSnapshot, effectiveOptions);
            adapterResult = effectiveOptions.Mode == EntityReleaseMode.Recycle
                ? await _runtimeAdapter.RecycleAsync(adapterRequest, cancellationToken).ConfigureAwait(false)
                : await _runtimeAdapter.DestroyAsync(adapterRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            adapterResult = EntityRuntimeAdapterResult.Failure(
                $"Entity runtime adapter threw during release: {ex.GetType().Name}.",
                AdapterFailedCode);
        }

        if (!adapterResult.Succeeded)
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                adapterResult.ErrorCode ?? AdapterFailedCode,
                "Entity runtime adapter release failed",
                adapterResult.Message,
                ("entity_id", handle.EntityId),
                ("release_mode", effectiveOptions.Mode.ToString()),
                ("adapter", _runtimeAdapter.AdapterName));
            Report(diagnostic);
            CaptureRelease(EntityCommandStatus.AdapterFailed, diagnostic.Code);
            return new EntityReleaseResult(
                EntityCommandStatus.AdapterFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                effectiveOptions.Mode,
                [diagnostic]);
        }

        var released = CommitRelease(resolution.Record, effectiveOptions);
        CaptureRelease(EntityCommandStatus.Succeeded, null);
        _eventBus?.Publish(new EntityReleasedEvent(
            released.Handle,
            effectiveOptions.Mode,
            released.State,
            effectiveOptions.Reason));

        if (effectiveOptions.Mode == EntityReleaseMode.Recycle)
        {
            _eventBus?.Publish(new EntityRecycledEvent(released, effectiveOptions.Reason));
        }
        else
        {
            _eventBus?.Publish(new EntityDestroyedEvent(released, effectiveOptions.Reason));
        }

        return new EntityReleaseResult(
            EntityCommandStatus.Succeeded,
            effectiveOptions.Mode == EntityReleaseMode.Recycle ? "Entity recycled." : "Entity destroyed.",
            null,
            Stopwatch.GetElapsedTime(started),
            released,
            effectiveOptions.Mode);
    }

    /// <inheritdoc />
    public async Task<EntityResourceBindResult> BindResourceAsync(
        EntityHandle handle,
        string resourceKey,
        EntityResourceBindOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var effectiveOptions = options ?? new EntityResourceBindOptions();

        var resolution = ResolveActive(handle);
        if (resolution.Diagnostic is not null || resolution.Record is null)
        {
            var diagnostic = resolution.Diagnostic!;
            Report(diagnostic);
            CaptureBind(resolution.Status, diagnostic.Code);
            return new EntityResourceBindResult(
                resolution.Status,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                ResourceKey: null,
                LoadedResource: false,
                Diagnostics: [diagnostic]);
        }

        if (!EntityValidation.TryNormalizeResourceKey(resourceKey, out var normalizedResourceKey) ||
            normalizedResourceKey is null)
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                EntityValidation.InvalidResourceKeyCode,
                "Entity resource key rejected",
                "Entity resource key must be a stable lowercase resource id.",
                ("resource_key", EntityValidation.Safe(resourceKey)));
            Report(diagnostic);
            CaptureBind(EntityCommandStatus.InvalidRequest, diagnostic.Code);
            return new EntityResourceBindResult(
                EntityCommandStatus.InvalidRequest,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                ResourceKey: null,
                LoadedResource: false,
                Diagnostics: [diagnostic]);
        }

        var resource = await ValidateResourceBindingAsync(
                normalizedResourceKey,
                effectiveOptions.ValidateResource || effectiveOptions.LoadResource,
                effectiveOptions.LoadResource,
                cancellationToken)
            .ConfigureAwait(false);
        if (resource.Diagnostic is not null)
        {
            Report(resource.Diagnostic);
            CaptureBind(EntityCommandStatus.ResourceRejected, resource.Diagnostic.Code);
            return new EntityResourceBindResult(
                EntityCommandStatus.ResourceRejected,
                resource.Diagnostic.Message,
                resource.Diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                normalizedResourceKey,
                effectiveOptions.LoadResource,
                [resource.Diagnostic]);
        }

        EntityRuntimeAdapterResult adapterResult;
        try
        {
            adapterResult = await _runtimeAdapter
                .BindResourceAsync(
                    new EntityRuntimeResourceBindRequest(
                        resolution.Record.ToSnapshot(),
                        normalizedResourceKey,
                        effectiveOptions,
                        resource.LoadedResource),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            adapterResult = EntityRuntimeAdapterResult.Failure(
                $"Entity runtime adapter threw during resource bind: {ex.GetType().Name}.",
                AdapterFailedCode);
        }

        if (!adapterResult.Succeeded)
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                adapterResult.ErrorCode ?? AdapterFailedCode,
                "Entity runtime adapter resource bind failed",
                adapterResult.Message,
                ("entity_id", handle.EntityId),
                ("resource_key", normalizedResourceKey),
                ("adapter", _runtimeAdapter.AdapterName));
            Report(diagnostic);
            CaptureBind(EntityCommandStatus.AdapterFailed, diagnostic.Code);
            return new EntityResourceBindResult(
                EntityCommandStatus.AdapterFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Entity: null,
                normalizedResourceKey,
                effectiveOptions.LoadResource,
                [diagnostic]);
        }

        var updated = CommitResourceBinding(resolution.Record, normalizedResourceKey, adapterResult.RuntimeInstanceId);
        CaptureBind(EntityCommandStatus.Succeeded, null);
        _eventBus?.Publish(new EntityResourceBoundEvent(
            updated.Handle,
            normalizedResourceKey,
            effectiveOptions.LoadResource,
            updated.RuntimeInstanceId));

        return new EntityResourceBindResult(
            EntityCommandStatus.Succeeded,
            "Entity resource binding updated.",
            null,
            Stopwatch.GetElapsedTime(started),
            updated,
            normalizedResourceKey,
            effectiveOptions.LoadResource);
    }

    /// <inheritdoc />
    public bool TryGet(EntityHandle handle, out EntitySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(handle);
        lock (_sync)
        {
            if (_records.TryGetValue(handle.EntityId, out var record) &&
                record.Generation == handle.Generation)
            {
                snapshot = record.ToSnapshot();
                return true;
            }
        }

        snapshot = null!;
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<EntitySnapshot> GetSceneEntities(string sceneKey)
    {
        if (!EntityValidation.TryNormalizeSceneKey(sceneKey, out var normalizedSceneKey) ||
            normalizedSceneKey is null)
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                EntityValidation.InvalidSceneKeyCode,
                "Entity scene query rejected",
                "Scene key must follow the shared lowercase scene-key convention.",
                ("scene_key", EntityValidation.Safe(sceneKey)));
            Report(diagnostic);
            return [];
        }

        lock (_sync)
        {
            return _active.Values
                .Where(record => string.Equals(record.SceneKey, normalizedSceneKey, StringComparison.Ordinal))
                .OrderBy(record => record.EntityId, StringComparer.Ordinal)
                .Select(record => record.ToSnapshot())
                .ToArray();
        }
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
                "gf.entity.health.not_initialized",
                "Entity service is not initialized.",
                context.CapturedAtUtc));
        }

        if (snapshot.LastSpawnStatus is EntityCommandStatus.AdapterFailed or EntityCommandStatus.ResourceRejected ||
            snapshot.LastReleaseStatus == EntityCommandStatus.AdapterFailed ||
            snapshot.LastBindStatus is EntityCommandStatus.AdapterFailed or EntityCommandStatus.ResourceRejected)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.entity.health.last_operation_failed",
                "The last entity operation failed at the resource or runtime adapter boundary.",
                context.CapturedAtUtc));
        }

        var status = !snapshot.Ready
            ? HealthStatus.Unknown
            : diagnostics.Count == 0 ? HealthStatus.Healthy : HealthStatus.Degraded;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"ready={snapshot.Ready}, active={snapshot.ActiveCount}, recycled={snapshot.RecycledCount}, actors={snapshot.ActiveActorCount}, scenes={snapshot.SceneCount}, last_error={snapshot.LastErrorCode ?? "none"}",
            diagnostics);
    }

    private SpawnValidation ValidateSpawnRequest(EntitySpawnRequest request)
    {
        if (!EntityValidation.TryNormalizeEntityKey(request.EntityKey, out var entityKey))
        {
            return SpawnValidation.Failed(
                EntityCommandStatus.InvalidRequest,
                Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    EntityValidation.InvalidEntityKeyCode,
                    "Entity key rejected",
                    "Entity key must be a stable lowercase id.",
                    ("entity_key", EntityValidation.Safe(request.EntityKey))));
        }

        if (!EntityValidation.TryNormalizeSceneKey(request.SceneKey, out var sceneKey))
        {
            return SpawnValidation.Failed(
                EntityCommandStatus.InvalidRequest,
                Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    EntityValidation.InvalidSceneKeyCode,
                    "Entity scene ownership rejected",
                    "Scene ownership key must follow the shared lowercase scene-key convention.",
                    ("scene_key", EntityValidation.Safe(request.SceneKey))));
        }

        if (!EntityValidation.TryNormalizeOwnerId(request.OwnerId, out var ownerId))
        {
            return SpawnValidation.Failed(
                EntityCommandStatus.InvalidRequest,
                Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    EntityValidation.InvalidOwnerIdCode,
                    "Entity owner id rejected",
                    "Entity owner id must be a stable lowercase id.",
                    ("owner_id", EntityValidation.Safe(request.OwnerId))));
        }

        if (!EntityValidation.TryNormalizeResourceKey(request.ResourceKey, out var resourceKey))
        {
            return SpawnValidation.Failed(
                EntityCommandStatus.InvalidRequest,
                Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    EntityValidation.InvalidResourceKeyCode,
                    "Entity resource key rejected",
                    "Entity resource key must be a stable lowercase resource id.",
                    ("resource_key", EntityValidation.Safe(request.ResourceKey))));
        }

        string? parentEntityId = null;
        if (request.Parent is not null)
        {
            var parent = ResolveAny(request.Parent);
            if (parent.Diagnostic is not null || parent.Record is null)
            {
                return SpawnValidation.Failed(parent.Status, parent.Diagnostic!);
            }

            if (parent.Record.State != EntityLifecycleState.Active)
            {
                return SpawnValidation.Failed(
                    EntityCommandStatus.InvalidState,
                    Diagnostic(
                        FrameworkDiagnosticSeverity.Warning,
                        InvalidStateCode,
                        "Entity parent is not active",
                        "Spawn parent handles must point to an active entity.",
                        ("parent_entity_id", request.Parent.EntityId),
                        ("parent_state", parent.Record.State.ToString())));
            }

            parentEntityId = parent.Record.EntityId;
        }

        return SpawnValidation.Success(entityKey, sceneKey, ownerId, parentEntityId, resourceKey);
    }

    private PreparedSpawn PrepareSpawnRecord(
        EntitySpawnRequest request,
        SpawnValidation validation)
    {
        EntityRecord? reused = null;
        lock (_sync)
        {
            if (request.AllowRecycled &&
                _recycledByKey.TryGetValue(validation.EntityKey, out var recycled))
            {
                while (recycled.Count > 0)
                {
                    var candidate = recycled.Dequeue();
                    if (candidate.State == EntityLifecycleState.Recycled)
                    {
                        reused = candidate;
                        break;
                    }
                }
            }
        }

        var now = DateTimeOffset.UtcNow;
        if (reused is not null)
        {
            var activation = new SpawnActivation(
                request.Kind,
                validation.SceneKey,
                validation.OwnerId,
                validation.ParentEntityId,
                validation.ResourceKey,
                request.Metadata,
                now);
            return new PreparedSpawn(
                reused,
                Reused: true,
                reused.ToActivatedSnapshot(activation),
                activation);
        }

        var record = EntityRecord.Create(
            NextEntityId(),
            validation.EntityKey,
            request.Kind,
            validation.SceneKey,
            validation.OwnerId,
            validation.ParentEntityId,
            validation.ResourceKey,
            request.Metadata,
            now);
        return new PreparedSpawn(record, Reused: false, record.ToSnapshot(), Activation: null);
    }

    private string NextEntityId()
    {
        lock (_sync)
        {
            _nextEntitySequence++;
            return $"entity.{_nextEntitySequence:000000}";
        }
    }

    private EntitySnapshot CommitSpawn(PreparedSpawn prepared, string? runtimeInstanceId)
    {
        lock (_sync)
        {
            var record = prepared.Record;
            if (prepared.Activation is not null)
            {
                record.Activate(prepared.Activation);
            }

            record.SetRuntimeInstance(runtimeInstanceId, DateTimeOffset.UtcNow);
            _records[record.EntityId] = record;
            _active[record.EntityId] = record;
            return record.ToSnapshot();
        }
    }

    private void RequeuePreparedRecord(EntityRecord record)
    {
        lock (_sync)
        {
            if (record.State != EntityLifecycleState.Recycled)
            {
                record.Release(EntityReleaseMode.Recycle, DateTimeOffset.UtcNow);
            }

            EnqueueRecycled(record);
        }
    }

    private EntitySnapshot CommitRelease(
        EntityRecord record,
        EntityReleaseOptions options)
    {
        lock (_sync)
        {
            record.Release(options.Mode, DateTimeOffset.UtcNow);
            _active.Remove(record.EntityId);
            if (options.Mode == EntityReleaseMode.Recycle)
            {
                EnqueueRecycled(record);
            }

            return record.ToSnapshot();
        }
    }

    private EntitySnapshot CommitResourceBinding(
        EntityRecord record,
        string resourceKey,
        string? runtimeInstanceId)
    {
        lock (_sync)
        {
            record.BindResource(resourceKey, runtimeInstanceId, DateTimeOffset.UtcNow);
            return record.ToSnapshot();
        }
    }

    private void EnqueueRecycled(EntityRecord record)
    {
        if (!_recycledByKey.TryGetValue(record.EntityKey, out var queue))
        {
            queue = new Queue<EntityRecord>();
            _recycledByKey.Add(record.EntityKey, queue);
        }

        queue.Enqueue(record);
    }

    private HandleResolution ResolveActive(EntityHandle handle)
    {
        var resolution = ResolveAny(handle);
        if (resolution.Diagnostic is not null || resolution.Record is null)
        {
            return resolution;
        }

        if (resolution.Record.State != EntityLifecycleState.Active ||
            !_active.ContainsKey(resolution.Record.EntityId))
        {
            return HandleResolution.Failed(
                EntityCommandStatus.InvalidState,
                Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    InvalidStateCode,
                    "Entity handle is not active",
                    "The command requires an active entity handle.",
                    ("entity_id", handle.EntityId),
                    ("state", resolution.Record.State.ToString())));
        }

        return resolution;
    }

    private HandleResolution ResolveAny(EntityHandle handle)
    {
        lock (_sync)
        {
            if (!_records.TryGetValue(handle.EntityId, out var record))
            {
                return HandleResolution.Failed(
                    EntityCommandStatus.NotFound,
                    Diagnostic(
                        FrameworkDiagnosticSeverity.Warning,
                        EntityNotFoundCode,
                        "Entity handle was not found",
                        "No entity record exists for the requested handle.",
                        ("entity_id", handle.EntityId)));
            }

            if (record.Generation != handle.Generation)
            {
                return HandleResolution.Failed(
                    EntityCommandStatus.StaleHandle,
                    Diagnostic(
                        FrameworkDiagnosticSeverity.Warning,
                        StaleHandleCode,
                        "Entity handle generation is stale",
                        "The entity record was recycled and the old handle generation is no longer valid.",
                        ("entity_id", handle.EntityId),
                        ("requested_generation", handle.Generation.ToString()),
                        ("current_generation", record.Generation.ToString())));
            }

            return HandleResolution.Success(record);
        }
    }

    private async Task<ResourceValidation> ValidateResourceBindingAsync(
        string? resourceKey,
        bool loadResource,
        CancellationToken cancellationToken)
    {
        return await ValidateResourceBindingAsync(resourceKey, validateResource: true, loadResource, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<ResourceValidation> ValidateResourceBindingAsync(
        string? resourceKey,
        bool validateResource,
        bool loadResource,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (resourceKey is null)
        {
            return ResourceValidation.Success(null, null);
        }

        if (!validateResource || _resourceService is null)
        {
            return ResourceValidation.Success(resourceKey, null);
        }

        ResourceResolveResult resolution;
        try
        {
            resolution = _resourceService.Resolve(resourceKey);
        }
        catch (Exception ex)
        {
            return ResourceValidation.Failed(Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                ResourceRejectedCode,
                "Entity resource resolution threw",
                $"GF-RESOURCE threw while resolving an entity resource: {ex.GetType().Name}.",
                ("resource_key", resourceKey),
                ("exception_type", ex.GetType().Name)));
        }

        if (!resolution.Succeeded)
        {
            return ResourceValidation.Failed(Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                resolution.ErrorCode ?? ResourceRejectedCode,
                "Entity resource binding rejected",
                resolution.Message,
                ("resource_key", resourceKey),
                ("resource_status", resolution.Status.ToString())));
        }

        if (!loadResource)
        {
            return ResourceValidation.Success(resourceKey, null);
        }

        try
        {
            var loaded = await _resourceService
                .LoadAsync<object>(resourceKey, null, cancellationToken)
                .ConfigureAwait(false);
            return ResourceValidation.Success(
                resourceKey,
                new EntityLoadedResourceInfo(resourceKey, loaded?.GetType().Name ?? "Unknown"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ResourceValidation.Failed(Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                ResourceRejectedCode,
                "Entity resource load failed",
                $"GF-RESOURCE failed to load an entity resource: {ex.GetType().Name}.",
                ("resource_key", resourceKey),
                ("exception_type", ex.GetType().Name)));
        }
    }

    private void CaptureSpawn(EntityCommandStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastSpawnStatus = status;
            _lastErrorCode = errorCode;
        }
    }

    private void CaptureRelease(EntityCommandStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastReleaseStatus = status;
            _lastErrorCode = errorCode;
        }
    }

    private void CaptureBind(EntityCommandStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastBindStatus = status;
            _lastErrorCode = errorCode;
        }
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
            "GF-ENTITY",
            title,
            message,
            EntityActions(),
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            ["ADR-0005", "ADR-0007", "ADR-0014", "ADR-0016", "ADR-0021"],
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
            "GF-ENTITY",
            "Entity health diagnostic",
            message,
            EntityActions(),
            new Dictionary<string, string>(StringComparer.Ordinal),
            ["ADR-0021", "ADR-0016"],
            ["TR-systems-index-017", "TR-game-concept-008"],
            capturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> EntityActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect entity service",
                "Verify entity keys, handle generations, scene ownership, resource keys, and the configured entity runtime adapter.",
                command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                documentPath: "ccgs-data/project-docs/architecture/adr-0021-entity-actor-runtime-boundary.md")
        ];
    }

    private sealed record PreparedSpawn(
        EntityRecord Record,
        bool Reused,
        EntitySnapshot AdapterSnapshot,
        SpawnActivation? Activation);

    private sealed record SpawnActivation(
        EntityKind Kind,
        string? SceneKey,
        string? OwnerId,
        string? ParentEntityId,
        string? ResourceKey,
        IReadOnlyDictionary<string, string>? Metadata,
        DateTimeOffset ActivatedAtUtc);

    private sealed record SpawnValidation(
        EntityCommandStatus Status,
        string EntityKey,
        string? SceneKey,
        string? OwnerId,
        string? ParentEntityId,
        string? ResourceKey,
        FrameworkDiagnosticRecord? Diagnostic)
    {
        public static SpawnValidation Success(
            string entityKey,
            string? sceneKey,
            string? ownerId,
            string? parentEntityId,
            string? resourceKey)
        {
            return new SpawnValidation(
                EntityCommandStatus.Succeeded,
                entityKey,
                sceneKey,
                ownerId,
                parentEntityId,
                resourceKey,
                Diagnostic: null);
        }

        public static SpawnValidation Failed(
            EntityCommandStatus status,
            FrameworkDiagnosticRecord diagnostic)
        {
            return new SpawnValidation(
                status,
                string.Empty,
                null,
                null,
                null,
                null,
                diagnostic);
        }
    }

    private sealed record HandleResolution(
        EntityCommandStatus Status,
        EntityRecord? Record,
        FrameworkDiagnosticRecord? Diagnostic)
    {
        public static HandleResolution Success(EntityRecord record)
        {
            return new HandleResolution(EntityCommandStatus.Succeeded, record, Diagnostic: null);
        }

        public static HandleResolution Failed(
            EntityCommandStatus status,
            FrameworkDiagnosticRecord diagnostic)
        {
            return new HandleResolution(status, Record: null, diagnostic);
        }
    }

    private sealed record ResourceValidation(
        string? ResourceKey,
        EntityLoadedResourceInfo? LoadedResource,
        FrameworkDiagnosticRecord? Diagnostic)
    {
        public static ResourceValidation Success(string? resourceKey, EntityLoadedResourceInfo? loadedResource)
        {
            return new ResourceValidation(resourceKey, loadedResource, Diagnostic: null);
        }

        public static ResourceValidation Failed(FrameworkDiagnosticRecord diagnostic)
        {
            return new ResourceValidation(ResourceKey: null, LoadedResource: null, diagnostic);
        }
    }

    private sealed class EntityRecord
    {
        private EntityRecord(
            string entityId,
            int generation,
            string entityKey,
            EntityKind kind,
            string? sceneKey,
            string? ownerId,
            string? parentEntityId,
            string? resourceKey,
            IReadOnlyDictionary<string, string>? metadata,
            DateTimeOffset now)
        {
            EntityId = entityId;
            Generation = generation;
            EntityKey = entityKey;
            Kind = kind;
            SceneKey = sceneKey;
            OwnerId = ownerId;
            ParentEntityId = parentEntityId;
            ResourceKey = resourceKey;
            Metadata = EntityValidation.NormalizeMetadata(metadata);
            State = EntityLifecycleState.Active;
            CreatedAtUtc = now.ToUniversalTime();
            UpdatedAtUtc = CreatedAtUtc;
        }

        public string EntityId { get; }

        public int Generation { get; private set; }

        public string EntityKey { get; }

        public EntityKind Kind { get; private set; }

        public EntityLifecycleState State { get; private set; }

        public string? SceneKey { get; private set; }

        public string? OwnerId { get; private set; }

        public string? ParentEntityId { get; private set; }

        public string? ResourceKey { get; private set; }

        public string? RuntimeInstanceId { get; private set; }

        public DateTimeOffset CreatedAtUtc { get; private set; }

        public DateTimeOffset UpdatedAtUtc { get; private set; }

        public int RecycleCount { get; private set; }

        public IReadOnlyDictionary<string, string> Metadata { get; private set; }

        public static EntityRecord Create(
            string entityId,
            string entityKey,
            EntityKind kind,
            string? sceneKey,
            string? ownerId,
            string? parentEntityId,
            string? resourceKey,
            IReadOnlyDictionary<string, string>? metadata,
            DateTimeOffset now)
        {
            return new EntityRecord(
                entityId,
                generation: 1,
                entityKey,
                kind,
                sceneKey,
                ownerId,
                parentEntityId,
                resourceKey,
                metadata,
                now);
        }

        public void Activate(SpawnActivation activation)
        {
            Generation++;
            Kind = activation.Kind;
            SceneKey = activation.SceneKey;
            OwnerId = activation.OwnerId;
            ParentEntityId = activation.ParentEntityId;
            ResourceKey = activation.ResourceKey;
            RuntimeInstanceId = null;
            Metadata = EntityValidation.NormalizeMetadata(activation.Metadata);
            State = EntityLifecycleState.Active;
            CreatedAtUtc = activation.ActivatedAtUtc.ToUniversalTime();
            UpdatedAtUtc = CreatedAtUtc;
        }

        public EntitySnapshot ToActivatedSnapshot(SpawnActivation activation)
        {
            var activatedAt = activation.ActivatedAtUtc.ToUniversalTime();
            return new EntitySnapshot(
                new EntityHandle(EntityId, Generation + 1),
                EntityKey,
                activation.Kind,
                EntityLifecycleState.Active,
                activation.SceneKey,
                activation.OwnerId,
                activation.ParentEntityId,
                activation.ResourceKey,
                runtimeInstanceId: null,
                activatedAt,
                activatedAt,
                RecycleCount,
                activation.Metadata);
        }

        public void SetRuntimeInstance(string? runtimeInstanceId, DateTimeOffset now)
        {
            RuntimeInstanceId = string.IsNullOrWhiteSpace(runtimeInstanceId)
                ? RuntimeInstanceId
                : runtimeInstanceId.Trim();
            UpdatedAtUtc = now.ToUniversalTime();
        }

        public void Release(EntityReleaseMode mode, DateTimeOffset now)
        {
            State = mode == EntityReleaseMode.Recycle
                ? EntityLifecycleState.Recycled
                : EntityLifecycleState.Destroyed;
            if (mode == EntityReleaseMode.Recycle)
            {
                RecycleCount++;
            }

            UpdatedAtUtc = now.ToUniversalTime();
        }

        public void BindResource(string resourceKey, string? runtimeInstanceId, DateTimeOffset now)
        {
            ResourceKey = resourceKey;
            RuntimeInstanceId = string.IsNullOrWhiteSpace(runtimeInstanceId)
                ? RuntimeInstanceId
                : runtimeInstanceId.Trim();
            UpdatedAtUtc = now.ToUniversalTime();
        }

        public EntitySnapshot ToSnapshot()
        {
            return new EntitySnapshot(
                new EntityHandle(EntityId, Generation),
                EntityKey,
                Kind,
                State,
                SceneKey,
                OwnerId,
                ParentEntityId,
                ResourceKey,
                RuntimeInstanceId,
                CreatedAtUtc,
                UpdatedAtUtc,
                RecycleCount,
                Metadata);
        }
    }
}
