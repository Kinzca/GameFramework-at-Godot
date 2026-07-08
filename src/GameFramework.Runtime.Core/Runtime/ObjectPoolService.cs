namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Runtime object-pool implementation for reusable reference-type instances and resource-keyed scene-node descriptors.
/// </summary>
public sealed class ObjectPoolService : IObjectPoolService
{
    private readonly Dictionary<string, ManagedPool> _pools = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SceneNodePool> _sceneNodePools = new(StringComparer.Ordinal);
    private readonly ISceneNodePoolLifecycleAdapter _sceneNodeLifecycleAdapter;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private ITimerService? _timerService;
    private IResourceService? _resourceService;
    private bool _isShutdown;

    /// <summary>Creates an object-pool service.</summary>
    public ObjectPoolService(ISceneNodePoolLifecycleAdapter? sceneNodeLifecycleAdapter = null)
    {
        _sceneNodeLifecycleAdapter = sceneNodeLifecycleAdapter ?? FallbackSceneNodePoolLifecycleAdapter.Instance;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-POOL";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus), typeof(ITimerService), typeof(IResourceService)];

    /// <inheritdoc />
    public PoolFallbackStatus FallbackStatus => PoolFallbackStatus.ConcretePoolService;

    /// <inheritdoc />
    public IReadOnlyList<PoolSnapshot> Snapshots => GetAllSnapshots();

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus) ? eventBus : null;
        _timerService = context.Services.TryGet<ITimerService>(out var timerService) ? timerService : null;
        _resourceService = context.Services.TryGet<IResourceService>(out var resourceService) ? resourceService : null;
        _isShutdown = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var pool in _pools.Values)
        {
            pool.Dispose(new PoolDisposeOptions());
            CancelPoolTimers(pool.Descriptor.PoolId, "shutdown");
        }

        foreach (var pool in _sceneNodePools.Values)
        {
            pool.Dispose(new PoolDisposeOptions());
            CancelPoolTimers(pool.Descriptor.PoolId, "shutdown");
        }

        _isShutdown = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public PoolCommandResult RegisterPool(ObjectPoolDescriptor descriptor)
    {
        if (descriptor is null)
        {
            var invalid = PoolCommandResult.InvalidDescriptor(string.Empty, "Pool descriptor is required.");
            EmitCommandDiagnostic(invalid, "Object pool descriptor rejected");
            return invalid;
        }

        if (_isShutdown)
        {
            var invalid = PoolCommandResult.InvalidDescriptor(descriptor.PoolId, "Object-pool service is shut down.");
            EmitCommandDiagnostic(invalid, "Object pool descriptor rejected");
            return invalid;
        }

        if (_pools.ContainsKey(descriptor.PoolId) || _sceneNodePools.ContainsKey(descriptor.PoolId))
        {
            var duplicate = PoolCommandResult.AlreadyRegistered(descriptor.PoolId);
            EmitCommandDiagnostic(duplicate, "Object pool descriptor rejected");
            return duplicate;
        }

        if (descriptor.Kind == PoolObjectKind.SceneNode)
        {
            var sceneValidation = SceneNodePool.ValidateDescriptor(descriptor, _resourceService, _sceneNodeLifecycleAdapter);
            if (sceneValidation is not null)
            {
                var invalid = PoolCommandResult.InvalidDescriptor(descriptor.PoolId, sceneValidation);
                EmitCommandDiagnostic(invalid, "Object pool descriptor rejected");
                return invalid;
            }

            var scenePool = new SceneNodePool(this, descriptor, _resourceService!, _sceneNodeLifecycleAdapter);
            _sceneNodePools.Add(descriptor.PoolId, scenePool);
            var sceneResult = PoolCommandResult.Registered(descriptor.PoolId);
            Publish(new PoolRegisteredEvent(
                descriptor.PoolId,
                descriptor.Kind,
                descriptor.InitialCapacity,
                descriptor.MaxCapacity,
                descriptor.OverflowPolicy,
                descriptor.ResetPolicy,
                "gf.pool.registered"));
            return sceneResult;
        }

        var managedValidation = ManagedPool.ValidateDescriptor(descriptor);
        if (managedValidation is not null)
        {
            var invalid = PoolCommandResult.InvalidDescriptor(descriptor.PoolId, managedValidation);
            EmitCommandDiagnostic(invalid, "Object pool descriptor rejected");
            return invalid;
        }

        var pool = new ManagedPool(this, descriptor);
        _pools.Add(descriptor.PoolId, pool);
        var result = PoolCommandResult.Registered(descriptor.PoolId);
        Publish(new PoolRegisteredEvent(
            descriptor.PoolId,
            descriptor.Kind,
            descriptor.InitialCapacity,
            descriptor.MaxCapacity,
            descriptor.OverflowPolicy,
            descriptor.ResetPolicy,
            "gf.pool.registered"));
        return result;
    }

    /// <inheritdoc />
    public async Task<PoolCommandResult> PrewarmAsync(
        string poolId,
        int count,
        PoolWarmupOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelledPoolId = PoolId.TryNormalize(poolId, out var normalizedCancelledPoolId)
                ? normalizedCancelledPoolId
                : "pool.cancelled";
            var cancelled = PoolCommandResult.Cancelled(cancelledPoolId);
            EmitCommandDiagnostic(cancelled, "Object pool prewarm cancelled");
            return cancelled;
        }

        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalid = PoolCommandResult.InvalidPoolId(poolId);
            EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
            return invalid;
        }

        if (count < 0)
        {
            var invalid = PoolCommandResult.InvalidCount(normalizedPoolId, "Prewarm count cannot be negative.");
            EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
            return invalid;
        }

        _ = options ?? new PoolWarmupOptions();
        if (_sceneNodePools.TryGetValue(normalizedPoolId, out var scenePool))
        {
            Publish(new PoolPrewarmStartedEvent(
                normalizedPoolId,
                count,
                scenePool.CreateSnapshot().AvailableCount,
                scenePool.CreateSnapshot().Capacity,
                "gf.pool.prewarm.started"));
            var sceneResult = await scenePool.PrewarmAsync(count, cancellationToken);
            var sceneSnapshot = scenePool.CreateSnapshot();
            Publish(new PoolPrewarmCompletedEvent(
                normalizedPoolId,
                sceneResult.Status,
                count,
                sceneResult.AffectedCount,
                sceneSnapshot.AvailableCount,
                sceneSnapshot.Capacity,
                sceneResult.ErrorCode,
                "gf.pool.prewarm.completed"));
            if (!sceneResult.Succeeded)
            {
                EmitCommandDiagnostic(sceneResult, "Object pool prewarm failed");
            }

            return sceneResult;
        }

        if (!_pools.TryGetValue(normalizedPoolId, out var pool))
        {
            var missing = PoolCommandResult.PoolNotFound(normalizedPoolId);
            EmitCommandDiagnostic(missing, "Object pool prewarm rejected");
            return missing;
        }

        Publish(new PoolPrewarmStartedEvent(
            normalizedPoolId,
            count,
            pool.CreateSnapshot().AvailableCount,
            pool.CreateSnapshot().Capacity,
            "gf.pool.prewarm.started"));
        var result = pool.Prewarm(count);
        var snapshot = pool.CreateSnapshot();
        Publish(new PoolPrewarmCompletedEvent(
            normalizedPoolId,
            result.Status,
            count,
            result.AffectedCount,
            snapshot.AvailableCount,
            snapshot.Capacity,
            result.ErrorCode,
            "gf.pool.prewarm.completed"));
        if (!result.Succeeded)
        {
            EmitCommandDiagnostic(result, "Object pool prewarm failed");
        }

        return result;
    }

    /// <inheritdoc />
    public PoolRentResult<T> Rent<T>(
        string poolId,
        PoolRentOptions? options = null)
        where T : class
    {
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalid = PoolRentResult<T>.InvalidPoolId(poolId);
            EmitRentDiagnostic(invalid, null, "Object pool rent rejected");
            return invalid;
        }

        if (!_pools.TryGetValue(normalizedPoolId, out var pool))
        {
            if (_sceneNodePools.TryGetValue(normalizedPoolId, out var scenePool))
            {
                return scenePool.Rent<T>(options ?? new PoolRentOptions());
            }

            var missing = PoolRentResult<T>.PoolNotFound(normalizedPoolId);
            EmitRentDiagnostic(missing, null, "Object pool rent rejected");
            return missing;
        }

        return pool.Rent<T>(options ?? new PoolRentOptions());
    }

    /// <inheritdoc />
    public PoolReturnResult Return<T>(
        PoolLease<T> lease,
        PoolReturnOptions? options = null)
        where T : class
    {
        var effectiveOptions = options ?? new PoolReturnOptions();
        if (lease is null || !lease.Handle.IsValid)
        {
            var invalid = PoolReturnResult.InvalidLease(effectiveOptions.Reason);
            EmitReturnDiagnostic(invalid, "Object pool return rejected");
            return invalid;
        }

        if (!_pools.TryGetValue(lease.Handle.PoolId, out var pool))
        {
            if (_sceneNodePools.TryGetValue(lease.Handle.PoolId, out var scenePool))
            {
                return scenePool.Return(lease, effectiveOptions);
            }

            var missing = PoolReturnResult.PoolNotFound(lease.Handle, lease.OwnerId, effectiveOptions.Reason);
            EmitReturnDiagnostic(missing, "Object pool return rejected");
            return missing;
        }

        return pool.Return(lease, effectiveOptions);
    }

    /// <inheritdoc />
    public PoolCommandResult ReturnOwner(
        string ownerId,
        PoolReturnOptions? options = null)
    {
        if (!PoolRentOptions.TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            var invalidOwner = PoolCommandResult.InvalidOwner(ownerId);
            EmitOwnerDiagnostic(invalidOwner, "Object pool owner cleanup rejected", ownerId);
            return invalidOwner;
        }

        var affected = 0;
        var effectiveOptions = options ?? new PoolReturnOptions(PoolReturnReason.OwnerCleanup);
        foreach (var pool in _pools.Values)
        {
            affected += pool.ReturnOwner(normalizedOwnerId, effectiveOptions);
        }

        foreach (var pool in _sceneNodePools.Values)
        {
            affected += pool.ReturnOwner(normalizedOwnerId, effectiveOptions);
        }

        CancelOwnerTimers(normalizedOwnerId, "owner_cleanup");
        return new PoolCommandResult(PoolCommandStatus.OwnerReturned, "pool.owner.cleanup", affected, errorCode: null, "Owner leases returned.");
    }

    /// <inheritdoc />
    public bool TryGetSnapshot(string poolId, out PoolSnapshot snapshot)
    {
        snapshot = null!;
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            return false;
        }

        if (_pools.TryGetValue(normalizedPoolId, out var pool))
        {
            snapshot = pool.CreateSnapshot();
            return true;
        }

        if (_sceneNodePools.TryGetValue(normalizedPoolId, out var scenePool))
        {
            snapshot = scenePool.CreateSnapshot();
            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<PoolSnapshot> GetAllSnapshots()
    {
        return _pools.Values
            .Select(pool => pool.CreateSnapshot())
            .Concat(_sceneNodePools.Values.Select(pool => pool.CreateSnapshot()))
            .OrderBy(snapshot => snapshot.PoolId, StringComparer.Ordinal)
            .ToArray();
    }

    /// <inheritdoc />
    public PoolCommandResult Trim(
        string poolId,
        PoolTrimOptions? options = null)
    {
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            return PoolCommandResult.InvalidPoolId(poolId);
        }

        if (!_pools.TryGetValue(normalizedPoolId, out var pool))
        {
            if (_sceneNodePools.TryGetValue(normalizedPoolId, out var scenePool))
            {
                var sceneResult = scenePool.Trim(options ?? new PoolTrimOptions());
                if (!sceneResult.Succeeded)
                {
                    EmitCommandDiagnostic(sceneResult, "Object pool trim failed");
                }

                return sceneResult;
            }

            var missing = PoolCommandResult.PoolNotFound(normalizedPoolId);
            EmitCommandDiagnostic(missing, "Object pool trim rejected");
            return missing;
        }

        var result = pool.Trim(options ?? new PoolTrimOptions());
        if (!result.Succeeded)
        {
            EmitCommandDiagnostic(result, "Object pool trim failed");
        }

        return result;
    }

    /// <inheritdoc />
    public PoolCommandResult DisposePool(
        string poolId,
        PoolDisposeOptions? options = null)
    {
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            return PoolCommandResult.InvalidPoolId(poolId);
        }

        if (!_pools.TryGetValue(normalizedPoolId, out var pool))
        {
            if (_sceneNodePools.TryGetValue(normalizedPoolId, out var scenePool))
            {
                var sceneResult = scenePool.Dispose(options ?? new PoolDisposeOptions());
                CancelPoolTimers(normalizedPoolId, "dispose_pool");
                return sceneResult;
            }

            var missing = PoolCommandResult.PoolNotFound(normalizedPoolId);
            EmitCommandDiagnostic(missing, "Object pool dispose rejected");
            return missing;
        }

        var result = pool.Dispose(options ?? new PoolDisposeOptions());
        CancelPoolTimers(normalizedPoolId, "dispose_pool");
        return result;
    }

    private void Publish<TEvent>(TEvent evt) where TEvent : notnull
    {
        _eventBus?.Publish(evt);
    }

    private void PublishRentFailure<T>(
        PoolRentResult<T> result,
        PoolSnapshot snapshot,
        string? ownerId)
        where T : class
    {
        Publish(new PoolRentFailedEvent(
            result.PoolId,
            result.Status,
            result.RequestedType.FullName ?? result.RequestedType.Name,
            ownerId,
            result.ErrorCode,
            result.Message,
            snapshot.RentMisses));
    }

    private void PublishItemReturned(PoolReturnResult result, PoolSnapshot snapshot)
    {
        if (result.Handle is null)
        {
            return;
        }

        Publish(new PoolItemReturnedEvent(
            result.PoolId,
            result.Handle.Value,
            result.OwnerId,
            result.Reason,
            result.Status,
            snapshot.RentedCount,
            snapshot.AvailableCount,
            snapshot.OwnerCount,
            "gf.pool.item.returned"));
    }

    private void PublishLeakDetected(
        string poolId,
        int rentedCount,
        int ownerCount,
        int ownerlessCount,
        PoolReturnReason reason)
    {
        Publish(new PoolLeakDetectedEvent(
            poolId,
            rentedCount,
            ownerCount,
            ownerlessCount,
            reason,
            "gf.pool.leak.detected"));
    }

    private void EmitCommandDiagnostic(PoolCommandResult result, string title)
    {
        EmitPoolDiagnostic(
            result.ErrorCode ?? CommandDiagnosticCode(result.Status),
            title,
            result.Message,
            result.Succeeded ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["affected_count"] = result.AffectedCount.ToString(),
                ["pool_id"] = result.PoolId,
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private static string CommandDiagnosticCode(PoolCommandStatus status)
    {
        return status switch
        {
            PoolCommandStatus.Registered => "gf.pool.registered",
            PoolCommandStatus.Warmed => "gf.pool.prewarm.completed",
            PoolCommandStatus.OwnerReturned => "gf.pool.owner.returned",
            PoolCommandStatus.Trimmed => "gf.pool.trimmed",
            PoolCommandStatus.Disposed => "gf.pool.disposed",
            PoolCommandStatus.NoOp => "gf.pool.noop",
            PoolCommandStatus.ResourceLoadFailed => "gf.pool.scene.resource_load_failed",
            _ => "gf.pool.command"
        };
    }

    private void EmitOwnerDiagnostic(PoolCommandResult result, string title, string? rejectedOwnerId)
    {
        EmitPoolDiagnostic(
            result.ErrorCode ?? "gf.pool.owner",
            title,
            result.Message,
            result.Succeeded ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["affected_count"] = result.AffectedCount.ToString(),
                ["owner_id"] = PoolRentOptions.TryNormalizeOwner(rejectedOwnerId, out var ownerId) ? ownerId : "",
                ["pool_id"] = result.PoolId,
                ["rejected_owner_id"] = string.IsNullOrWhiteSpace(rejectedOwnerId) ? "" : rejectedOwnerId.Trim(),
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitRentDiagnostic<T>(
        PoolRentResult<T> result,
        PoolSnapshot? snapshot,
        string title,
        string? ownerId = null)
        where T : class
    {
        EmitPoolDiagnostic(
            result.ErrorCode ?? "gf.pool.rent",
            title,
            result.Message,
            result.Succeeded ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["available_count"] = (snapshot?.AvailableCount ?? 0).ToString(),
                ["owner_id"] = ownerId ?? result.Lease?.OwnerId ?? "",
                ["pool_id"] = result.PoolId,
                ["rent_misses"] = (snapshot?.RentMisses ?? 0).ToString(),
                ["requested_type"] = result.RequestedType.FullName ?? result.RequestedType.Name,
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitReturnDiagnostic(PoolReturnResult result, string title)
    {
        EmitPoolDiagnostic(
            result.ErrorCode ?? "gf.pool.return",
            title,
            result.Message,
            result.Status is PoolCommandStatus.Returned ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["handle"] = result.Handle?.ToString() ?? "",
                ["owner_id"] = result.OwnerId ?? "",
                ["pool_id"] = result.PoolId,
                ["reason"] = result.Reason.ToString(),
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitPoolDiagnostic(
        string code,
        string title,
        string message,
        FrameworkDiagnosticSeverity severity,
        IReadOnlyDictionary<string, string> context)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context: context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect object-pool lifecycle",
                    "Inspect owner ids, lease handles, capacity policy, reset hooks, and cleanup order for the affected object pool.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0014-object-pool-lifecycle-policy.md")
            ],
            relatedAdrIds: ["ADR-0014", "ADR-0005", "ADR-0007", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-016", "TR-systems-index-005", "TR-systems-index-006", "TR-systems-index-007", "TR-systems-index-017", "TR-game-concept-002"]);
    }

    private void CancelOwnerTimers(string ownerId, string operation)
    {
        if (_timerService is null)
        {
            return;
        }

        var result = _timerService.CancelOwner(ownerId);
        if (result.Status is TimerCommandStatus.InvalidOwner)
        {
            EmitPoolDiagnostic(
                result.ErrorCode ?? "gf.timer.owner.invalid",
                "Object-pool timer owner cleanup rejected",
                result.Message,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["operation"] = operation,
                    ["owner_id"] = ownerId,
                    ["service"] = ServiceName,
                    ["timer_status"] = result.Status.ToString()
                });
        }
    }

    private void CancelPoolTimers(string poolId, string operation)
    {
        CancelOwnerTimers(poolId, operation);
    }

    private sealed class FallbackSceneNodePoolLifecycleAdapter : ISceneNodePoolLifecycleAdapter
    {
        public static readonly FallbackSceneNodePoolLifecycleAdapter Instance = new();

        private FallbackSceneNodePoolLifecycleAdapter()
        {
        }

        public string AdapterName => "gf.pool.scene-node.unavailable";

        public bool SupportsRequestReady => false;

        public bool IsLifecycleThread => true;

        public SceneNodePoolInstantiateResult Instantiate(SceneNodePoolInstantiateRequest request)
        {
            _ = request;
            return SceneNodePoolInstantiateResult.Failed(
                "gf.pool.scene.adapter.unavailable",
                "No scene-node lifecycle adapter is available.");
        }

        public SceneNodePoolLifecycleResult StoreInactive(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return Unavailable();
        }

        public SceneNodePoolLifecycleResult Activate(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return Unavailable();
        }

        public SceneNodePoolLifecycleResult Deactivate(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return Unavailable();
        }

        public SceneNodePoolLifecycleResult RequestReady(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return Unavailable();
        }

        public SceneNodePoolLifecycleResult Dispose(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return Unavailable();
        }

        public bool IsInstanceValid(object instance)
        {
            _ = instance;
            return true;
        }

        public bool IsQueuedForDeletion(object instance)
        {
            _ = instance;
            return false;
        }

        private static SceneNodePoolLifecycleResult Unavailable()
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.adapter.unavailable",
                "No scene-node lifecycle adapter is available.");
        }
    }

    private sealed class SceneNodePool
    {
        private static readonly string SceneResourceExpectedType = string.Concat("Packed", "Scene");
        private readonly ObjectPoolService _service;
        private readonly IResourceService _resourceService;
        private readonly ISceneNodePoolLifecycleAdapter _lifecycleAdapter;
        private readonly Dictionary<long, SceneNodeEntry> _entries = new();
        private readonly Dictionary<string, int> _ownerLeaseCounts = new(StringComparer.Ordinal);
        private readonly Stack<long> _availableIds = new();
        private object? _loadedResource;
        private bool _resourceLoaded;
        private bool _resourceReleased;
        private long _nextItemId;
        private long _totalCreated;
        private long _totalRetired;
        private long _rentMisses;
        private long _invalidReturns;
        private int _capacity;
        private int _rentedCount;
        private int _highWaterMark;

        public SceneNodePool(
            ObjectPoolService service,
            ObjectPoolDescriptor descriptor,
            IResourceService resourceService,
            ISceneNodePoolLifecycleAdapter lifecycleAdapter)
        {
            _service = service;
            Descriptor = descriptor;
            _resourceService = resourceService;
            _lifecycleAdapter = lifecycleAdapter;
            State = PoolState.Registered;
        }

        public ObjectPoolDescriptor Descriptor { get; }

        public PoolState State { get; private set; }

        public static string? ValidateDescriptor(
            ObjectPoolDescriptor descriptor,
            IResourceService? resourceService,
            ISceneNodePoolLifecycleAdapter lifecycleAdapter)
        {
            if (descriptor.Kind != PoolObjectKind.SceneNode)
            {
                return "Scene-node pool descriptors must use the scene-node object kind.";
            }

            if (descriptor.ResourceKey is null)
            {
                return "Scene-node pool descriptors must reference a stable resource key.";
            }

            if (descriptor.ParentPolicy == PoolParentPolicy.NotApplicable)
            {
                return "Scene-node pool descriptors must declare a supported parent policy.";
            }

            if (descriptor.RequiredForCoreBoot)
            {
                return "Scene-node pools cannot become Core boot requirements; keep scene resources in Project Default or optional runtime paths.";
            }

            if (descriptor.ResetPolicy == PoolResetPolicy.RequireResetOnReturn &&
                !typeof(IPooledObject).IsAssignableFrom(descriptor.ItemType))
            {
                return "Scene-node pool item type must implement IPooledObject when reset is required.";
            }

            if (descriptor.ReadyPolicy == PoolReadyPolicy.RequestReadyBeforeRent &&
                !lifecycleAdapter.SupportsRequestReady)
            {
                return "Scene-node pool descriptor requested ready re-entry but the lifecycle adapter does not support it.";
            }

            if (resourceService is null)
            {
                return "Scene-node pool descriptors require GF-RESOURCE to be initialized.";
            }

            var resolved = resourceService.Resolve(descriptor.ResourceKey);
            if (!resolved.Succeeded)
            {
                return "Scene-node pool resource key could not be resolved: " + (resolved.ErrorCode ?? resolved.Status.ToString());
            }

            if (resolved.Category != ResourceCatalogCategory.Scene ||
                !string.Equals(resolved.ExpectedType, SceneResourceExpectedType, StringComparison.Ordinal))
            {
                return "Scene-node pool resource key must resolve to a scene catalog entry.";
            }

            if (resolved.CachePolicy == ResourceCachePolicy.Permanent)
            {
                return "Scene-node pool resources cannot use the Permanent cache policy because pool disposal must release the acquired resource reference.";
            }

            return null;
        }

        public async Task<PoolCommandResult> PrewarmAsync(int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (State == PoolState.Disposed)
            {
                var disposed = PoolCommandResult.Disposed(Descriptor.PoolId, affectedCount: 0);
                _service.EmitCommandDiagnostic(disposed, "Object pool prewarm rejected");
                return disposed;
            }

            if (count > Descriptor.MaxCapacity)
            {
                var invalid = PoolCommandResult.InvalidCount(Descriptor.PoolId, "Prewarm count cannot exceed maximum capacity.");
                _service.EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
                return invalid;
            }

            var requiredCreates = Math.Max(0, count - AvailableCount);
            if (requiredCreates == 0)
            {
                State = PoolState.Ready;
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Scene-node pool already has the requested available count.");
            }

            if (Capacity + requiredCreates > Descriptor.MaxCapacity)
            {
                var invalid = PoolCommandResult.InvalidCount(Descriptor.PoolId, "Prewarm count would exceed maximum capacity while items are rented.");
                _service.EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
                return invalid;
            }

            State = PoolState.Warming;
            try
            {
                var loadFailure = await EnsureResourceLoadedAsync(cancellationToken);
                if (loadFailure is not null)
                {
                    State = PoolState.Failed;
                    return loadFailure;
                }

                if (!TryEnsureLifecycleThread(out var threadErrorCode, out var threadMessage))
                {
                    State = PoolState.Failed;
                    return PoolCommandResult.ResourceLoadFailed(
                        Descriptor.PoolId,
                        threadMessage,
                        threadErrorCode);
                }

                for (var index = 0; index < requiredCreates; index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!TryCreateEntry(isTransient: false, out var entry, out var failureCode, out var failureMessage))
                    {
                        State = PoolState.Failed;
                        return PoolCommandResult.ResourceLoadFailed(
                            Descriptor.PoolId,
                            failureMessage,
                            failureCode);
                    }

                    MarkAvailable(entry);
                }

                State = PoolState.Ready;
                return PoolCommandResult.Warmed(Descriptor.PoolId, requiredCreates);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                State = PoolState.Registered;
                return PoolCommandResult.Cancelled(Descriptor.PoolId);
            }
            catch (Exception ex)
            {
                State = PoolState.Failed;
                return PoolCommandResult.ResourceLoadFailed(
                    Descriptor.PoolId,
                    "Scene-node pool resource load failed: " + ex.GetType().Name);
            }
        }

        public PoolRentResult<T> Rent<T>(PoolRentOptions options) where T : class
        {
            if (State == PoolState.Disposed)
            {
                var disposed = PoolRentResult<T>.Disposed(Descriptor.PoolId);
                _service.PublishRentFailure(disposed, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(disposed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                return disposed;
            }

            if (!typeof(T).IsAssignableFrom(Descriptor.ItemType))
            {
                var mismatch = PoolRentResult<T>.TypeMismatch(Descriptor.PoolId);
                _service.PublishRentFailure(mismatch, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(mismatch, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                return mismatch;
            }

            if (!TryEnsureLifecycleThread(out var threadErrorCode, out var threadMessage))
            {
                var failed = PoolRentResult<T>.ResourceLoadFailed(
                    Descriptor.PoolId,
                    threadErrorCode,
                    threadMessage);
                _service.PublishRentFailure(failed, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(failed, CreateSnapshot(), "Object pool rent lifecycle thread rejected", options.OwnerId);
                return failed;
            }

            while (_availableIds.Count > 0)
            {
                var entry = _entries[_availableIds.Pop()];
                if (IsUnsafeForReuse(entry))
                {
                    Retire(entry, new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation), entry.OwnerId, PoolReturnReason.Error, "invalid_before_rent");
                    continue;
                }

                return RentEntry<T>(entry, options);
            }

            _rentMisses++;
            if (Descriptor.OverflowPolicy == PoolOverflowPolicy.ExpandUntilMax &&
                options.AllowExpansion &&
                Capacity < Descriptor.MaxCapacity)
            {
                if (!EnsureResourceLoaded(out var loadCode, out var loadMessage))
                {
                    var loadFailed = PoolRentResult<T>.ResourceLoadFailed(Descriptor.PoolId, loadCode, loadMessage);
                    _service.PublishRentFailure(loadFailed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(loadFailed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                    return loadFailed;
                }

                if (!TryCreateEntry(isTransient: false, out var created, out var failureCode, out var failureMessage))
                {
                    var createFailed = PoolRentResult<T>.ResourceLoadFailed(Descriptor.PoolId, failureCode, failureMessage);
                    _service.PublishRentFailure(createFailed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(createFailed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                    return createFailed;
                }

                return RentEntry<T>(created, options);
            }

            if (Descriptor.OverflowPolicy == PoolOverflowPolicy.RentTransientUnpooled)
            {
                if (!EnsureResourceLoaded(out var loadCode, out var loadMessage))
                {
                    var loadFailed = PoolRentResult<T>.ResourceLoadFailed(Descriptor.PoolId, loadCode, loadMessage);
                    _service.PublishRentFailure(loadFailed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(loadFailed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                    return loadFailed;
                }

                if (!TryCreateEntry(isTransient: true, out var transient, out var failureCode, out var failureMessage))
                {
                    var createFailed = PoolRentResult<T>.ResourceLoadFailed(Descriptor.PoolId, failureCode, failureMessage);
                    _service.PublishRentFailure(createFailed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(createFailed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                    return createFailed;
                }

                return RentEntry<T>(transient, options);
            }

            var exhausted = PoolRentResult<T>.CapacityExhausted(Descriptor.PoolId);
            var snapshot = CreateSnapshot();
            _service.PublishRentFailure(exhausted, snapshot, options.OwnerId);
            _service.EmitRentDiagnostic(exhausted, snapshot, "Object pool rent rejected", options.OwnerId);
            return exhausted;
        }

        public PoolReturnResult Return<T>(PoolLease<T> lease, PoolReturnOptions options) where T : class
        {
            if (State == PoolState.Disposed)
            {
                var disposed = PoolReturnResult.Disposed(lease.Handle, lease.OwnerId, options.Reason);
                _service.EmitReturnDiagnostic(disposed, "Object pool return rejected");
                return disposed;
            }

            if (!_entries.TryGetValue(lease.Handle.ItemId, out var entry) ||
                entry.State is not (PooledItemState.Rented or PooledItemState.TransientUnpooled) ||
                entry.Generation != lease.Handle.Generation ||
                !ReferenceEquals(entry.Instance, lease.Instance))
            {
                _invalidReturns++;
                var invalid = PoolReturnResult.InvalidLease(options.Reason);
                _service.EmitReturnDiagnostic(invalid, "Object pool return rejected");
                return invalid;
            }

            if (!TryEnsureLifecycleThread(out var threadErrorCode, out var threadMessage))
            {
                var failed = PoolReturnResult.LifecycleFailed(
                    lease.Handle,
                    lease.OwnerId,
                    options.Reason,
                    threadErrorCode,
                    threadMessage);
                _service.EmitReturnDiagnostic(failed, "Object pool return lifecycle thread rejected");
                return failed;
            }

            RemoveActiveLease(entry);
            if (IsUnsafeForReuse(entry))
            {
                _invalidReturns++;
                Retire(entry, lease.Handle, lease.OwnerId, options.Reason, "invalid_returned_instance");
                var failed = PoolReturnResult.LifecycleFailed(
                    lease.Handle,
                    lease.OwnerId,
                    options.Reason,
                    "gf.pool.scene.node_invalid",
                    "Returned scene-node instance is invalid or already queued for disposal.");
                _service.EmitReturnDiagnostic(failed, "Object pool return rejected");
                return failed;
            }

            entry.State = PooledItemState.Returning;
            var resetSucceeded = TryResetForReturn(entry, lease.Handle, lease.OwnerId, options, out var resetHookFailed);
            if (!resetSucceeded || entry.IsTransient)
            {
                var retireReason = resetHookFailed
                    ? "return_hook_failed"
                    : entry.IsTransient
                        ? "transient_return"
                        : "reset_failed";
                Retire(entry, lease.Handle, lease.OwnerId, options.Reason, retireReason);
                if (resetHookFailed)
                {
                    var failed = PoolReturnResult.HookFailed(lease.Handle, lease.OwnerId, options.Reason);
                    _service.EmitReturnDiagnostic(failed, "Object pool return hook failed");
                    return failed;
                }

                var retiredReturn = PoolReturnResult.Returned(lease.Handle, lease.OwnerId, options.Reason);
                _service.PublishItemReturned(retiredReturn, CreateSnapshot());
                return retiredReturn;
            }

            var deactivate = _lifecycleAdapter.Deactivate(CreateLifecycleRequest(entry, lease.Handle, lease.OwnerId, options.Reason, "deactivate", parentHint: null));
            if (!deactivate.Succeeded)
            {
                Retire(entry, lease.Handle, lease.OwnerId, options.Reason, "deactivate_failed");
                var failed = PoolReturnResult.LifecycleFailed(lease.Handle, lease.OwnerId, options.Reason, deactivate.ErrorCode, deactivate.Message);
                _service.EmitReturnDiagnostic(failed, "Object pool return lifecycle failed");
                return failed;
            }

            entry.Generation++;
            MarkAvailable(entry);
            var returned = PoolReturnResult.Returned(lease.Handle, lease.OwnerId, options.Reason);
            _service.PublishItemReturned(returned, CreateSnapshot());
            return returned;
        }

        public int ReturnOwner(string ownerId, PoolReturnOptions options)
        {
            var matching = _entries.Values
                .Where(entry => entry.State is PooledItemState.Rented or PooledItemState.TransientUnpooled && entry.OwnerId == ownerId)
                .Select(entry => entry.ItemId)
                .ToArray();

            foreach (var itemId in matching)
            {
                var entry = _entries[itemId];
                var lease = new PoolLease<object>(
                    new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation),
                    entry.Instance,
                    entry.OwnerId,
                    entry.IsTransient);
                _ = Return(lease, options);
            }

            return matching.Length;
        }

        public PoolCommandResult Trim(PoolTrimOptions options)
        {
            if (State == PoolState.Disposed)
            {
                return PoolCommandResult.Disposed(Descriptor.PoolId, affectedCount: 0);
            }

            if (!TryEnsureLifecycleThread(out var threadErrorCode, out var threadMessage))
            {
                var failed = PoolCommandResult.ResourceLoadFailed(
                    Descriptor.PoolId,
                    threadMessage,
                    threadErrorCode);
                _service.EmitCommandDiagnostic(failed, "Object pool trim lifecycle thread rejected");
                return failed;
            }

            var target = options.TargetAvailableCount ?? 0;
            var disposableCount = Math.Min(Math.Max(0, AvailableCount - target), options.MaxDisposePerFrame);
            if (disposableCount == 0)
            {
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Scene-node pool trim had no available items to remove.");
            }

            State = PoolState.Trimming;
            for (var index = 0; index < disposableCount; index++)
            {
                var entry = _entries[_availableIds.Pop()];
                Retire(entry, new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation), ownerId: null, PoolReturnReason.Completed, "trim");
            }

            State = PoolState.Ready;
            var result = PoolCommandResult.Trimmed(Descriptor.PoolId, disposableCount);
            _service.EmitCommandDiagnostic(result, "Object pool trimmed");
            return result;
        }

        public PoolCommandResult Dispose(PoolDisposeOptions options)
        {
            if (State == PoolState.Disposed)
            {
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Object pool was already disposed.");
            }

            if (!TryEnsureLifecycleThread(out var threadErrorCode, out var threadMessage))
            {
                var failed = PoolCommandResult.ResourceLoadFailed(
                    Descriptor.PoolId,
                    threadMessage,
                    threadErrorCode);
                _service.EmitCommandDiagnostic(failed, "Object pool dispose lifecycle thread rejected");
                return failed;
            }

            State = PoolState.Disposing;
            var leakCount = RentedCount;
            var ownerCount = OwnerCount;
            var ownerlessCount = OwnerlessRentedCount;
            if (leakCount > 0)
            {
                _service.PublishLeakDetected(Descriptor.PoolId, leakCount, ownerCount, ownerlessCount, options.Reason);
                _service.EmitPoolDiagnostic(
                    "gf.pool.leak.detected",
                    "Object pool disposed with active scene-node leases",
                    "Object pool was disposed while scene-node leases were still rented; owner cleanup should return those leases before disposal.",
                    FrameworkDiagnosticSeverity.Warning,
                    new Dictionary<string, string>
                    {
                        ["owner_count"] = ownerCount.ToString(),
                        ["ownerless_count"] = ownerlessCount.ToString(),
                        ["pool_id"] = Descriptor.PoolId,
                        ["reason"] = options.Reason.ToString(),
                        ["rented_count"] = leakCount.ToString(),
                        ["service"] = _service.ServiceName
                    });
            }

            var affected = _entries.Count;
            foreach (var entry in _entries.Values.ToArray())
            {
                Retire(entry, new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation), entry.OwnerId, options.Reason, "dispose_pool");
            }

            _entries.Clear();
            _availableIds.Clear();
            _ownerLeaseCounts.Clear();
            _capacity = 0;
            _rentedCount = 0;
            if (_resourceLoaded && !_resourceReleased)
            {
                var release = _resourceService.Release(Descriptor.ResourceKey!);
                if (!release.Succeeded)
                {
                    _service.EmitPoolDiagnostic(
                        release.ErrorCode ?? "gf.pool.scene.resource_release",
                        "Scene-node pool resource release reported a problem",
                        release.Message,
                        FrameworkDiagnosticSeverity.Warning,
                        new Dictionary<string, string>
                        {
                            ["pool_id"] = Descriptor.PoolId,
                            ["resource_key"] = Descriptor.ResourceKey!,
                            ["resource_release_status"] = release.Status.ToString(),
                            ["service"] = _service.ServiceName
                        });
                }

                _resourceReleased = true;
            }

            _loadedResource = null;
            State = PoolState.Disposed;
            var result = PoolCommandResult.Disposed(Descriptor.PoolId, affected);
            _service.Publish(new PoolDisposedEvent(
                Descriptor.PoolId,
                result.Status,
                result.AffectedCount,
                RetiredCount: affected,
                RentedLeakCount: 0,
                "gf.pool.disposed"));
            _service.EmitCommandDiagnostic(result, "Object pool disposed");
            return result;
        }

        public PoolSnapshot CreateSnapshot()
        {
            return new PoolSnapshot(
                Descriptor.PoolId,
                Descriptor.Kind,
                State,
                AvailableCount,
                RentedCount,
                Capacity,
                Descriptor.MaxCapacity,
                _highWaterMark,
                _totalCreated,
                _totalRetired,
                _rentMisses,
                _invalidReturns,
                OwnerCount,
                OwnerlessRentedCount);
        }

        private int AvailableCount => _availableIds.Count;

        private int RentedCount => _rentedCount;

        private int Capacity => _capacity;

        private int OwnerCount => _ownerLeaseCounts.Count;

        private int OwnerlessRentedCount => _entries.Values.Count(entry =>
            entry.State is PooledItemState.Rented or PooledItemState.TransientUnpooled &&
            entry.OwnerId is null);

        private async Task<PoolCommandResult?> EnsureResourceLoadedAsync(CancellationToken cancellationToken)
        {
            if (_resourceLoaded)
            {
                return null;
            }

            var resolved = _resourceService.Resolve(Descriptor.ResourceKey!);
            if (!resolved.Succeeded)
            {
                return PoolCommandResult.ResourceLoadFailed(
                    Descriptor.PoolId,
                    "Scene-node pool resource could not be resolved: " + (resolved.ErrorCode ?? resolved.Status.ToString()),
                    resolved.ErrorCode);
            }

            _loadedResource = await _resourceService
                .LoadAsync<object>(
                    Descriptor.ResourceKey!,
                    new ResourceLoadOptions(resolved.LoadMode, resolved.CachePolicy),
                    cancellationToken);
            _resourceLoaded = true;
            _resourceReleased = false;
            return null;
        }

        private bool EnsureResourceLoaded(out string? errorCode, out string message)
        {
            errorCode = null;
            message = string.Empty;
            if (_resourceLoaded)
            {
                return true;
            }

            try
            {
                var resolved = _resourceService.Resolve(Descriptor.ResourceKey!);
                if (!resolved.Succeeded)
                {
                    errorCode = resolved.ErrorCode ?? "gf.pool.scene.resource_resolve_failed";
                    message = "Scene-node pool resource could not be resolved: " + errorCode;
                    return false;
                }

                _loadedResource = _resourceService.Load<object>(
                    Descriptor.ResourceKey!,
                    new ResourceLoadOptions(resolved.LoadMode, resolved.CachePolicy));
                _resourceLoaded = true;
                _resourceReleased = false;
                return true;
            }
            catch (Exception ex)
            {
                errorCode = "gf.pool.scene.resource_load_failed";
                message = "Scene-node pool resource load failed: " + ex.GetType().Name;
                return false;
            }
        }

        private bool TryCreateEntry(
            bool isTransient,
            out SceneNodeEntry entry,
            out string errorCode,
            out string message)
        {
            entry = null!;
            errorCode = string.Empty;
            message = string.Empty;
            if (_loadedResource is null)
            {
                errorCode = "gf.pool.scene.resource_missing";
                message = "Scene-node pool resource is not loaded.";
                return false;
            }

            if (!TryEnsureLifecycleThread(out errorCode, out message))
            {
                return false;
            }

            var create = _lifecycleAdapter.Instantiate(new SceneNodePoolInstantiateRequest(
                Descriptor.PoolId,
                Descriptor.ResourceKey!,
                _loadedResource,
                Descriptor.ItemType,
                Descriptor.ReadyPolicy));
            if (!create.Succeeded || create.Instance is null)
            {
                errorCode = create.ErrorCode ?? "gf.pool.scene.instantiate_failed";
                message = create.Message;
                return false;
            }

            var itemId = ++_nextItemId;
            var handle = new PoolHandle(Descriptor.PoolId, itemId, generation: 1);
            if (!Descriptor.ItemType.IsInstanceOfType(create.Instance))
            {
                DisposeAdapterInstance(create.Instance, handle, ownerId: null, PoolReturnReason.Error, "wrong_root_type");
                errorCode = "gf.pool.scene.root_type_mismatch";
                message = "Scene-node pool instantiated an incompatible root type.";
                return false;
            }

            var request = new SceneNodePoolLifecycleRequest(
                Descriptor.PoolId,
                handle,
                create.Instance,
                ownerId: null,
                parentHint: null,
                Descriptor.ParentPolicy,
                isTransient,
                PoolReturnReason.Completed,
                "store_inactive");
            var inactive = _lifecycleAdapter.StoreInactive(request);
            if (!inactive.Succeeded)
            {
                DisposeAdapterInstance(create.Instance, handle, ownerId: null, PoolReturnReason.Error, "store_inactive_failed");
                errorCode = inactive.ErrorCode ?? "gf.pool.scene.store_inactive_failed";
                message = inactive.Message;
                return false;
            }

            entry = new SceneNodeEntry(itemId, create.Instance, isTransient);
            _entries.Add(entry.ItemId, entry);
            if (!isTransient)
            {
                _capacity++;
            }

            _totalCreated++;
            return true;
        }

        private PoolRentResult<T> RentEntry<T>(SceneNodeEntry entry, PoolRentOptions options) where T : class
        {
            var handle = new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation);
            if (Descriptor.ReadyPolicy == PoolReadyPolicy.RequestReadyBeforeRent)
            {
                var ready = _lifecycleAdapter.RequestReady(CreateLifecycleRequest(entry, handle, options.OwnerId, PoolReturnReason.Completed, "request_ready", options.ParentHint));
                if (!ready.Succeeded)
                {
                    Retire(entry, handle, options.OwnerId, PoolReturnReason.Error, "request_ready_failed");
                    var failed = PoolRentResult<T>.HookFailed(Descriptor.PoolId);
                    _service.PublishRentFailure(failed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(failed, CreateSnapshot(), "Object pool ready lifecycle failed", options.OwnerId);
                    return failed;
                }
            }

            var activate = _lifecycleAdapter.Activate(CreateLifecycleRequest(entry, handle, options.OwnerId, PoolReturnReason.Completed, "activate", options.ParentHint));
            if (!activate.Succeeded)
            {
                Retire(entry, handle, options.OwnerId, PoolReturnReason.Error, "activate_failed");
                var failed = PoolRentResult<T>.ResourceLoadFailed(Descriptor.PoolId, activate.ErrorCode, activate.Message);
                _service.PublishRentFailure(failed, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(failed, CreateSnapshot(), "Object pool rent lifecycle failed", options.OwnerId);
                return failed;
            }

            entry.State = entry.IsTransient ? PooledItemState.TransientUnpooled : PooledItemState.Rented;
            entry.OwnerId = options.OwnerId;
            if (entry.Instance is IPooledObject pooledObject)
            {
                try
                {
                    pooledObject.OnRent(new PoolRentContext(Descriptor.PoolId, handle, options.OwnerId, entry.IsTransient, options.Reason));
                }
                catch
                {
                    Retire(entry, handle, options.OwnerId, PoolReturnReason.Error, "rent_hook_failed");
                    var failed = PoolRentResult<T>.HookFailed(Descriptor.PoolId);
                    _service.PublishRentFailure(failed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(failed, CreateSnapshot(), "Object pool rent hook failed", options.OwnerId);
                    return failed;
                }
            }

            _rentedCount++;
            IncrementOwner(options.OwnerId);
            var lease = new PoolLease<T>(handle, (T)entry.Instance, options.OwnerId, entry.IsTransient);
            _highWaterMark = Math.Max(_highWaterMark, _rentedCount);
            State = PoolState.Ready;
            var result = PoolRentResult<T>.Rented(Descriptor.PoolId, lease);
            var snapshot = CreateSnapshot();
            _service.Publish(new PoolItemRentedEvent(
                Descriptor.PoolId,
                handle,
                options.OwnerId,
                entry.IsTransient,
                snapshot.RentedCount,
                snapshot.AvailableCount,
                snapshot.OwnerCount,
                "gf.pool.item.rented"));
            return result;
        }

        private bool TryResetForReturn(
            SceneNodeEntry entry,
            PoolHandle handle,
            string? ownerId,
            PoolReturnOptions options,
            out bool hookFailed)
        {
            hookFailed = false;
            if (Descriptor.ResetPolicy == PoolResetPolicy.None)
            {
                return true;
            }

            if (entry.Instance is not IPooledObject pooledObject)
            {
                return Descriptor.ResetPolicy != PoolResetPolicy.RequireResetOnReturn;
            }

            try
            {
                return pooledObject.TryResetOnReturn(new PoolReturnContext(Descriptor.PoolId, handle, ownerId, options.Reason, entry.IsTransient));
            }
            catch
            {
                hookFailed = true;
                return false;
            }
        }

        private SceneNodePoolLifecycleRequest CreateLifecycleRequest(
            SceneNodeEntry entry,
            PoolHandle handle,
            string? ownerId,
            PoolReturnReason reason,
            string operation,
            string? parentHint)
        {
            return new SceneNodePoolLifecycleRequest(
                Descriptor.PoolId,
                handle,
                entry.Instance,
                ownerId,
                parentHint,
                Descriptor.ParentPolicy,
                entry.IsTransient,
                reason,
                operation);
        }

        private void MarkAvailable(SceneNodeEntry entry)
        {
            entry.OwnerId = null;
            entry.State = PooledItemState.Available;
            _availableIds.Push(entry.ItemId);
        }

        private void Retire(
            SceneNodeEntry entry,
            PoolHandle? handle,
            string? ownerId,
            PoolReturnReason reason,
            string retireReason)
        {
            if (!entry.IsTransient && entry.State is not (PooledItemState.Retired or PooledItemState.Disposed))
            {
                _capacity--;
            }

            entry.State = PooledItemState.Retired;
            _entries.Remove(entry.ItemId);
            _totalRetired++;
            DisposeAdapterInstance(entry.Instance, handle, ownerId, reason, retireReason);
            _service.Publish(new PoolItemRetiredEvent(
                Descriptor.PoolId,
                handle,
                ownerId,
                reason,
                retireReason,
                entry.IsTransient,
                _totalRetired,
                "gf.pool.item.retired"));
            _service.EmitPoolDiagnostic(
                "gf.pool.item.retired",
                "Pooled scene-node item retired",
                "A pooled scene-node item was retired and safely disposed instead of returning to the available stack.",
                FrameworkDiagnosticSeverity.Info,
                new Dictionary<string, string>
                {
                    ["handle"] = handle?.ToString() ?? "",
                    ["owner_id"] = ownerId ?? "",
                    ["pool_id"] = Descriptor.PoolId,
                    ["reason"] = reason.ToString(),
                    ["retire_reason"] = retireReason,
                    ["service"] = _service.ServiceName,
                    ["total_retired"] = _totalRetired.ToString()
                });
        }

        private bool DisposeAdapterInstance(
            object instance,
            PoolHandle? handle,
            string? ownerId,
            PoolReturnReason reason,
            string operation)
        {
            var disposalHandle = handle ?? new PoolHandle(Descriptor.PoolId, itemId: 1, generation: 1);
            var result = _lifecycleAdapter.Dispose(new SceneNodePoolLifecycleRequest(
                Descriptor.PoolId,
                disposalHandle,
                instance,
                ownerId,
                parentHint: null,
                Descriptor.ParentPolicy,
                isTransientUnpooled: false,
                reason,
                operation));
            if (result.Succeeded)
            {
                return true;
            }

            _service.EmitPoolDiagnostic(
                result.ErrorCode ?? "gf.pool.scene.dispose_failed",
                "Scene-node pool disposal reported a problem",
                result.Message,
                FrameworkDiagnosticSeverity.Warning,
                new Dictionary<string, string>
                {
                    ["handle"] = disposalHandle.ToString(),
                    ["operation"] = operation,
                    ["owner_id"] = ownerId ?? "",
                    ["pool_id"] = Descriptor.PoolId,
                    ["service"] = _service.ServiceName
                });
            return false;
        }

        private bool TryEnsureLifecycleThread(out string errorCode, out string message)
        {
            errorCode = string.Empty;
            message = string.Empty;
            if (_lifecycleAdapter.IsLifecycleThread)
            {
                return true;
            }

            errorCode = "gf.pool.scene.lifecycle_thread_required";
            message = "Scene-node pool lifecycle operation must run on the adapter-approved lifecycle thread.";
            return false;
        }

        private bool IsUnsafeForReuse(SceneNodeEntry entry)
        {
            try
            {
                return !_lifecycleAdapter.IsInstanceValid(entry.Instance) ||
                       _lifecycleAdapter.IsQueuedForDeletion(entry.Instance);
            }
            catch
            {
                return true;
            }
        }

        private void RemoveActiveLease(SceneNodeEntry entry)
        {
            if (_rentedCount > 0)
            {
                _rentedCount--;
            }

            DecrementOwner(entry.OwnerId);
        }

        private void IncrementOwner(string? ownerId)
        {
            if (ownerId is null)
            {
                return;
            }

            _ownerLeaseCounts.TryGetValue(ownerId, out var count);
            _ownerLeaseCounts[ownerId] = count + 1;
        }

        private void DecrementOwner(string? ownerId)
        {
            if (ownerId is null || !_ownerLeaseCounts.TryGetValue(ownerId, out var count))
            {
                return;
            }

            if (count <= 1)
            {
                _ownerLeaseCounts.Remove(ownerId);
                return;
            }

            _ownerLeaseCounts[ownerId] = count - 1;
        }
    }

    private sealed class SceneNodeEntry
    {
        public SceneNodeEntry(long itemId, object instance, bool isTransient)
        {
            ItemId = itemId;
            Instance = instance;
            IsTransient = isTransient;
        }

        public long ItemId { get; }

        public object Instance { get; }

        public bool IsTransient { get; }

        public int Generation { get; set; } = 1;

        public string? OwnerId { get; set; }

        public PooledItemState State { get; set; } = PooledItemState.Created;
    }

    private sealed class ManagedPool
    {
        private readonly ObjectPoolService _service;
        private readonly Dictionary<long, PooledEntry> _entries = new();
        private readonly Dictionary<string, int> _ownerLeaseCounts = new(StringComparer.Ordinal);
        private readonly Stack<long> _availableIds = new();
        private long _nextItemId;
        private long _totalCreated;
        private long _totalRetired;
        private long _rentMisses;
        private long _invalidReturns;
        private int _capacity;
        private int _rentedCount;
        private int _highWaterMark;

        public ManagedPool(ObjectPoolService service, ObjectPoolDescriptor descriptor)
        {
            _service = service;
            Descriptor = descriptor;
            State = PoolState.Registered;
        }

        public ObjectPoolDescriptor Descriptor { get; }

        public PoolState State { get; private set; }

        public static string? ValidateDescriptor(ObjectPoolDescriptor descriptor)
        {
            if (descriptor.Kind != PoolObjectKind.ManagedObject)
            {
                return "Story 002 object pools only accept managed-object descriptors.";
            }

            if (descriptor.ItemType.IsAbstract || descriptor.ItemType.IsInterface)
            {
                return "Managed object pool item type must be concrete.";
            }

            if (descriptor.ItemType.GetConstructor(Type.EmptyTypes) is null)
            {
                return "Managed object pool item type must expose a public parameterless constructor.";
            }

            if (descriptor.ResetPolicy == PoolResetPolicy.RequireResetOnReturn &&
                !typeof(IPooledObject).IsAssignableFrom(descriptor.ItemType))
            {
                return "Managed object pool item type must implement IPooledObject when reset is required.";
            }

            return null;
        }

        public PoolCommandResult Prewarm(int count)
        {
            if (State == PoolState.Disposed)
            {
                var disposed = PoolCommandResult.Disposed(Descriptor.PoolId, affectedCount: 0);
                _service.EmitCommandDiagnostic(disposed, "Object pool prewarm rejected");
                return disposed;
            }

            if (count > Descriptor.MaxCapacity)
            {
                var invalid = PoolCommandResult.InvalidCount(Descriptor.PoolId, "Prewarm count cannot exceed maximum capacity.");
                _service.EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
                return invalid;
            }

            var requiredCreates = Math.Max(0, count - AvailableCount);
            if (requiredCreates == 0)
            {
                State = PoolState.Ready;
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Object pool already has the requested available count.");
            }

            if (Capacity + requiredCreates > Descriptor.MaxCapacity)
            {
                var invalid = PoolCommandResult.InvalidCount(Descriptor.PoolId, "Prewarm count would exceed maximum capacity while items are rented.");
                _service.EmitCommandDiagnostic(invalid, "Object pool prewarm rejected");
                return invalid;
            }

            State = PoolState.Warming;
            for (var index = 0; index < requiredCreates; index++)
            {
                var entry = CreateEntry(isTransient: false);
                MarkAvailable(entry);
            }

            State = PoolState.Ready;
            return PoolCommandResult.Warmed(Descriptor.PoolId, requiredCreates);
        }

        public PoolRentResult<T> Rent<T>(PoolRentOptions options) where T : class
        {
            if (State == PoolState.Disposed)
            {
                var disposed = PoolRentResult<T>.Disposed(Descriptor.PoolId);
                _service.PublishRentFailure(disposed, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(disposed, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                return disposed;
            }

            if (!typeof(T).IsAssignableFrom(Descriptor.ItemType))
            {
                var mismatch = PoolRentResult<T>.TypeMismatch(Descriptor.PoolId);
                _service.PublishRentFailure(mismatch, CreateSnapshot(), options.OwnerId);
                _service.EmitRentDiagnostic(mismatch, CreateSnapshot(), "Object pool rent rejected", options.OwnerId);
                return mismatch;
            }

            if (_availableIds.Count > 0)
            {
                var entry = _entries[_availableIds.Pop()];
                return RentEntry<T>(entry, options);
            }

            _rentMisses++;
            if (Descriptor.OverflowPolicy == PoolOverflowPolicy.ExpandUntilMax &&
                options.AllowExpansion &&
                Capacity < Descriptor.MaxCapacity)
            {
                return RentEntry<T>(CreateEntry(isTransient: false), options);
            }

            if (Descriptor.OverflowPolicy == PoolOverflowPolicy.RentTransientUnpooled)
            {
                return RentEntry<T>(CreateEntry(isTransient: true), options);
            }

            var exhausted = PoolRentResult<T>.CapacityExhausted(Descriptor.PoolId);
            var snapshot = CreateSnapshot();
            _service.PublishRentFailure(exhausted, snapshot, options.OwnerId);
            _service.EmitRentDiagnostic(exhausted, snapshot, "Object pool rent rejected", options.OwnerId);
            return exhausted;
        }

        public PoolReturnResult Return<T>(PoolLease<T> lease, PoolReturnOptions options) where T : class
        {
            if (State == PoolState.Disposed)
            {
                var disposed = PoolReturnResult.Disposed(lease.Handle, lease.OwnerId, options.Reason);
                _service.EmitReturnDiagnostic(disposed, "Object pool return rejected");
                return disposed;
            }

            if (!_entries.TryGetValue(lease.Handle.ItemId, out var entry) ||
                entry.State is not (PooledItemState.Rented or PooledItemState.TransientUnpooled) ||
                entry.Generation != lease.Handle.Generation ||
                !ReferenceEquals(entry.Instance, lease.Instance))
            {
                _invalidReturns++;
                var invalid = PoolReturnResult.InvalidLease(options.Reason);
                _service.EmitReturnDiagnostic(invalid, "Object pool return rejected");
                return invalid;
            }

            RemoveActiveLease(entry);
            entry.State = PooledItemState.Returning;
            var resetSucceeded = TryResetForReturn(entry, lease.Handle, lease.OwnerId, options, out var resetHookFailed);
            if (!resetSucceeded || entry.IsTransient)
            {
                var retireReason = resetHookFailed
                    ? "return_hook_failed"
                    : entry.IsTransient
                        ? "transient_return"
                        : "reset_failed";
                Retire(entry, lease.Handle, lease.OwnerId, options.Reason, retireReason);
                if (resetHookFailed)
                {
                    var failed = PoolReturnResult.HookFailed(lease.Handle, lease.OwnerId, options.Reason);
                    _service.EmitReturnDiagnostic(failed, "Object pool return hook failed");
                    return failed;
                }

                if (!resetSucceeded)
                {
                    _service.EmitPoolDiagnostic(
                        "gf.pool.return.reset_failed",
                        "Pooled item reset failed",
                        "Pooled item reset returned false and the item was retired.",
                        FrameworkDiagnosticSeverity.Warning,
                        new Dictionary<string, string>
                        {
                            ["handle"] = lease.Handle.ToString(),
                            ["owner_id"] = lease.OwnerId ?? "",
                            ["pool_id"] = Descriptor.PoolId,
                            ["reason"] = options.Reason.ToString(),
                            ["service"] = _service.ServiceName,
                            ["status"] = PoolCommandStatus.Returned.ToString()
                        });
                }

                var retiredReturn = PoolReturnResult.Returned(lease.Handle, lease.OwnerId, options.Reason);
                _service.PublishItemReturned(retiredReturn, CreateSnapshot());
                return retiredReturn;
            }

            entry.Generation++;
            MarkAvailable(entry);
            var returned = PoolReturnResult.Returned(lease.Handle, lease.OwnerId, options.Reason);
            _service.PublishItemReturned(returned, CreateSnapshot());
            return returned;
        }

        public int ReturnOwner(string ownerId, PoolReturnOptions options)
        {
            var matching = _entries.Values
                .Where(entry => entry.State is PooledItemState.Rented or PooledItemState.TransientUnpooled && entry.OwnerId == ownerId)
                .Select(entry => entry.ItemId)
                .ToArray();

            foreach (var itemId in matching)
            {
                var entry = _entries[itemId];
                var lease = new PoolLease<object>(
                    new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation),
                    entry.Instance,
                    entry.OwnerId,
                    entry.IsTransient);
                _ = Return(lease, options);
            }

            return matching.Length;
        }

        public PoolCommandResult Trim(PoolTrimOptions options)
        {
            if (State == PoolState.Disposed)
            {
                return PoolCommandResult.Disposed(Descriptor.PoolId, affectedCount: 0);
            }

            var target = options.TargetAvailableCount ?? 0;
            var disposableCount = Math.Min(Math.Max(0, AvailableCount - target), options.MaxDisposePerFrame);
            if (disposableCount == 0)
            {
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Object pool trim had no available items to remove.");
            }

            State = PoolState.Trimming;
            for (var index = 0; index < disposableCount; index++)
            {
                var entry = _entries[_availableIds.Pop()];
                var handle = new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation);
                Retire(entry, handle, ownerId: null, PoolReturnReason.Completed, "trim");
            }

            State = PoolState.Ready;
            var result = PoolCommandResult.Trimmed(Descriptor.PoolId, disposableCount);
            _service.EmitCommandDiagnostic(result, "Object pool trimmed");
            return result;
        }

        public PoolCommandResult Dispose(PoolDisposeOptions options)
        {
            if (State == PoolState.Disposed)
            {
                return PoolCommandResult.NoOp(Descriptor.PoolId, "Object pool was already disposed.");
            }

            State = PoolState.Disposing;
            var leakCount = RentedCount;
            var ownerCount = OwnerCount;
            var ownerlessCount = OwnerlessRentedCount;
            if (leakCount > 0)
            {
                _service.PublishLeakDetected(Descriptor.PoolId, leakCount, ownerCount, ownerlessCount, options.Reason);
                _service.EmitPoolDiagnostic(
                    "gf.pool.leak.detected",
                    "Object pool disposed with active leases",
                    "Object pool was disposed while leases were still rented; owner cleanup should return those leases before disposal.",
                    FrameworkDiagnosticSeverity.Warning,
                    new Dictionary<string, string>
                    {
                        ["owner_count"] = ownerCount.ToString(),
                        ["ownerless_count"] = ownerlessCount.ToString(),
                        ["pool_id"] = Descriptor.PoolId,
                        ["reason"] = options.Reason.ToString(),
                        ["rented_count"] = leakCount.ToString(),
                        ["service"] = _service.ServiceName
                    });
            }

            var affected = _entries.Count;
            foreach (var entry in _entries.Values.ToArray())
            {
                entry.State = PooledItemState.Disposed;
                DisposeInstance(entry.Instance);
            }

            _entries.Clear();
            _availableIds.Clear();
            _ownerLeaseCounts.Clear();
            _capacity = 0;
            _rentedCount = 0;
            State = PoolState.Disposed;
            var result = PoolCommandResult.Disposed(Descriptor.PoolId, affected);
            _service.Publish(new PoolDisposedEvent(
                Descriptor.PoolId,
                result.Status,
                result.AffectedCount,
                RetiredCount: 0,
                RentedLeakCount: leakCount,
                "gf.pool.disposed"));
            _service.EmitCommandDiagnostic(result, "Object pool disposed");
            return result;
        }

        public PoolSnapshot CreateSnapshot()
        {
            return new PoolSnapshot(
                Descriptor.PoolId,
                Descriptor.Kind,
                State,
                AvailableCount,
                RentedCount,
                Capacity,
                Descriptor.MaxCapacity,
                _highWaterMark,
                _totalCreated,
                _totalRetired,
                _rentMisses,
                _invalidReturns,
                OwnerCount,
                OwnerlessRentedCount);
        }

        private int AvailableCount => _availableIds.Count;

        private int RentedCount => _rentedCount;

        private int Capacity => _capacity;

        private int OwnerCount => _ownerLeaseCounts.Count;

        private int OwnerlessRentedCount => _entries.Values.Count(entry =>
            entry.State is PooledItemState.Rented or PooledItemState.TransientUnpooled &&
            entry.OwnerId is null);

        private PoolRentResult<T> RentEntry<T>(PooledEntry entry, PoolRentOptions options) where T : class
        {
            entry.State = entry.IsTransient ? PooledItemState.TransientUnpooled : PooledItemState.Rented;
            entry.OwnerId = options.OwnerId;
            var handle = new PoolHandle(Descriptor.PoolId, entry.ItemId, entry.Generation);
            if (entry.Instance is IPooledObject pooledObject)
            {
                try
                {
                    pooledObject.OnRent(new PoolRentContext(Descriptor.PoolId, handle, options.OwnerId, entry.IsTransient, options.Reason));
                }
                catch
                {
                    Retire(entry, handle, options.OwnerId, PoolReturnReason.Error, "rent_hook_failed");
                    var failed = PoolRentResult<T>.HookFailed(Descriptor.PoolId);
                    _service.PublishRentFailure(failed, CreateSnapshot(), options.OwnerId);
                    _service.EmitRentDiagnostic(failed, CreateSnapshot(), "Object pool rent hook failed", options.OwnerId);
                    return failed;
                }
            }

            _rentedCount++;
            IncrementOwner(options.OwnerId);
            var lease = new PoolLease<T>(handle, (T)entry.Instance, options.OwnerId, entry.IsTransient);
            _highWaterMark = Math.Max(_highWaterMark, _rentedCount);
            State = PoolState.Ready;
            var result = PoolRentResult<T>.Rented(Descriptor.PoolId, lease);
            var snapshot = CreateSnapshot();
            _service.Publish(new PoolItemRentedEvent(
                Descriptor.PoolId,
                handle,
                options.OwnerId,
                entry.IsTransient,
                snapshot.RentedCount,
                snapshot.AvailableCount,
                snapshot.OwnerCount,
                "gf.pool.item.rented"));
            if (options.OwnerId is null)
            {
                _service.EmitPoolDiagnostic(
                    "gf.pool.owner.missing",
                    "Pooled item rented without owner",
                    "A pooled item was rented without an owner id; owner-scoped cleanup cannot return it automatically.",
                    FrameworkDiagnosticSeverity.Warning,
                    new Dictionary<string, string>
                    {
                        ["handle"] = handle.ToString(),
                        ["pool_id"] = Descriptor.PoolId,
                        ["service"] = _service.ServiceName,
                        ["status"] = result.Status.ToString()
                    });
            }

            if (entry.IsTransient)
            {
                _service.EmitPoolDiagnostic(
                    "gf.pool.rent.transient",
                    "Transient pooled item rented",
                    "Object pool capacity was full and a transient unpooled item was rented according to overflow policy.",
                    FrameworkDiagnosticSeverity.Info,
                    new Dictionary<string, string>
                    {
                        ["handle"] = handle.ToString(),
                        ["owner_id"] = options.OwnerId ?? "",
                        ["pool_id"] = Descriptor.PoolId,
                        ["service"] = _service.ServiceName,
                        ["status"] = result.Status.ToString()
                    });
            }

            return result;
        }

        private bool TryResetForReturn(
            PooledEntry entry,
            PoolHandle handle,
            string? ownerId,
            PoolReturnOptions options,
            out bool hookFailed)
        {
            hookFailed = false;
            if (Descriptor.ResetPolicy == PoolResetPolicy.None)
            {
                return true;
            }

            if (entry.Instance is not IPooledObject pooledObject)
            {
                return Descriptor.ResetPolicy != PoolResetPolicy.RequireResetOnReturn;
            }

            try
            {
                return pooledObject.TryResetOnReturn(new PoolReturnContext(Descriptor.PoolId, handle, ownerId, options.Reason, entry.IsTransient));
            }
            catch
            {
                hookFailed = true;
                return false;
            }
        }

        private PooledEntry CreateEntry(bool isTransient)
        {
            var instance = Activator.CreateInstance(Descriptor.ItemType)
                ?? throw new InvalidOperationException("Managed object pool factory returned null.");
            var entry = new PooledEntry(++_nextItemId, instance, isTransient);
            _entries.Add(entry.ItemId, entry);
            if (!isTransient)
            {
                _capacity++;
            }

            _totalCreated++;
            return entry;
        }

        private void MarkAvailable(PooledEntry entry)
        {
            entry.OwnerId = null;
            entry.State = PooledItemState.Available;
            _availableIds.Push(entry.ItemId);
        }

        private void Retire(
            PooledEntry entry,
            PoolHandle? handle,
            string? ownerId,
            PoolReturnReason reason,
            string retireReason)
        {
            if (!entry.IsTransient && entry.State is not (PooledItemState.Retired or PooledItemState.Disposed))
            {
                _capacity--;
            }

            entry.State = PooledItemState.Retired;
            _entries.Remove(entry.ItemId);
            _totalRetired++;
            DisposeInstance(entry.Instance);
            _service.Publish(new PoolItemRetiredEvent(
                Descriptor.PoolId,
                handle,
                ownerId,
                reason,
                retireReason,
                entry.IsTransient,
                _totalRetired,
                "gf.pool.item.retired"));
            _service.EmitPoolDiagnostic(
                "gf.pool.item.retired",
                "Pooled item retired",
                "A pooled item was retired and disposed instead of returning to the available stack.",
                FrameworkDiagnosticSeverity.Info,
                new Dictionary<string, string>
                {
                    ["handle"] = handle?.ToString() ?? "",
                    ["owner_id"] = ownerId ?? "",
                    ["pool_id"] = Descriptor.PoolId,
                    ["reason"] = reason.ToString(),
                    ["retire_reason"] = retireReason,
                    ["service"] = _service.ServiceName,
                    ["total_retired"] = _totalRetired.ToString()
                });
        }

        private void RemoveActiveLease(PooledEntry entry)
        {
            _rentedCount--;
            DecrementOwner(entry.OwnerId);
        }

        private void IncrementOwner(string? ownerId)
        {
            if (ownerId is null)
            {
                return;
            }

            _ownerLeaseCounts.TryGetValue(ownerId, out var count);
            _ownerLeaseCounts[ownerId] = count + 1;
        }

        private void DecrementOwner(string? ownerId)
        {
            if (ownerId is null || !_ownerLeaseCounts.TryGetValue(ownerId, out var count))
            {
                return;
            }

            if (count <= 1)
            {
                _ownerLeaseCounts.Remove(ownerId);
                return;
            }

            _ownerLeaseCounts[ownerId] = count - 1;
        }

        private static void DisposeInstance(object instance)
        {
            if (instance is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    private sealed class PooledEntry
    {
        public PooledEntry(long itemId, object instance, bool isTransient)
        {
            ItemId = itemId;
            Instance = instance;
            IsTransient = isTransient;
        }

        public long ItemId { get; }

        public object Instance { get; }

        public bool IsTransient { get; }

        public int Generation { get; set; } = 1;

        public string? OwnerId { get; set; }

        public PooledItemState State { get; set; } = PooledItemState.Created;
    }
}
