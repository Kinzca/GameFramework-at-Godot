using GameFrameworkAtGodot.Core;

internal static class ObjectPoolFallbackBootTests
{
    public static void RootRegistersFallbackObjectPoolServiceAsCoreReplaceableSlot()
    {
        var root = CreateFallbackRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var poolService = root.GetService<IObjectPoolService>();
        var descriptor = Descriptor(root, typeof(IObjectPoolService));
        var rent = poolService.Rent<ObjectPoolServiceContractTests.PooledTestItem>("pool.test.item");
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.pool.service.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(poolService is FallbackObjectPoolService, "Explicit fallback runtime should expose a Core fallback object-pool service when no concrete implementation is registered.");
        TestAssert.Equal(typeof(FallbackObjectPoolService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback object-pool service should be an explicit replaceable pool slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Object-pool fallback stays non-required so missing concrete implementation does not block unrelated Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback object-pool service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback object-pool service should initialize after diagnostics.");
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, rent.Status);
        TestAssert.True(!rent.Succeeded, "Fallback object-pool rent should not claim runtime pool readiness.");
        TestAssert.Equal("GF-POOL", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete object-pool service must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IObjectPoolService)).State);
    }

    public static void ConcreteObjectPoolServiceCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingObjectPoolService("GF-POOL-CONCRETE");
        var root = CreateFallbackRuntime(new ObjectPoolStartupExtension(replacement));

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IObjectPoolService>();
        var descriptor = Descriptor(root, typeof(IObjectPoolService));
        var registration = resolved.RegisterPool(ObjectPoolServiceContractTests.CreateDescriptor());
        var rent = resolved.Rent<ObjectPoolServiceContractTests.PooledTestItem>("pool.test.item", new PoolRentOptions("procedure.boot"));

        TestAssert.True(ReferenceEquals(replacement, resolved), "Concrete object-pool service should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingObjectPoolService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackObjectPoolService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit object-pool slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Concrete object-pool replacement should not become a mandatory Core boot dependency in Story 001.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(PoolCommandStatus.Registered, registration.Status);
        TestAssert.True(rent.Succeeded, "Tracking object-pool service should prove replacement can rent through the contract.");
        TestAssert.True(rent.Lease is not null, "Successful replacement rent should return a lease.");
        TestAssert.Equal("procedure.boot", rent.Lease!.OwnerId);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void ObjectPoolReplacementAfterRuntimeReadyIsRejected()
    {
        var root = CreateFallbackRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<IObjectPoolService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.Core,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IObjectPoolService>(new TrackingObjectPoolService("GF-POOL-LATE"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<IObjectPoolService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackObjectPoolService), Descriptor(root, typeof(IObjectPoolService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IObjectPoolService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteObjectPoolIsMissing()
    {
        var root = CreateFallbackRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var result = root.GetService<IObjectPoolService>().Trim("pool.test.item", new PoolTrimOptions(reason: "core-only smoke"));
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, result.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-POOL"),
            "Fallback object-pool diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(IObjectPoolService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave IObjectPoolService ready even without a concrete object-pool implementation.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static FrameworkRootRuntime CreateFallbackRuntime(params IFrameworkStartupExtension[] startupExtensions)
    {
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: startupExtensions,
            objectPoolService: new FallbackObjectPoolService());
    }

    private sealed class ObjectPoolStartupExtension : IFrameworkStartupExtension
    {
        private readonly IObjectPoolService _service;

        public ObjectPoolStartupExtension(IObjectPoolService service)
        {
            _service = service;
        }

        public string ExtensionId => "core.object_pool.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.Core;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.Core,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            _ = procedureService;
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["gf.pool"],
                "Concrete object-pool service registered for lifecycle tests.");
        }
    }

    private sealed class TrackingObjectPoolService : IObjectPoolService
    {
        private readonly List<PoolSnapshot> _snapshots = [];

        public TrackingObjectPoolService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public PoolFallbackStatus FallbackStatus => PoolFallbackStatus.ConcretePoolService;

        public IReadOnlyList<PoolSnapshot> Snapshots => _snapshots.ToArray();

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _snapshots.Clear();
            return Task.CompletedTask;
        }

        public PoolCommandResult RegisterPool(ObjectPoolDescriptor descriptor)
        {
            ArgumentNullException.ThrowIfNull(descriptor);
            _snapshots.Clear();
            _snapshots.Add(new PoolSnapshot(
                descriptor.PoolId,
                descriptor.Kind,
                PoolState.Ready,
                availableCount: 1,
                rentedCount: 0,
                capacity: 1,
                descriptor.MaxCapacity,
                highWaterMark: 0,
                totalCreated: 1,
                totalRetired: 0,
                rentMisses: 0,
                invalidReturns: 0,
                ownerCount: 0,
                leakCandidateCount: 0));
            return PoolCommandResult.Registered(descriptor.PoolId);
        }

        public Task<PoolCommandResult> PrewarmAsync(
            string poolId,
            int count,
            PoolWarmupOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            return Task.FromResult(new PoolCommandResult(PoolCommandStatus.Warmed, poolId, count, errorCode: null, "Pool warmed."));
        }

        public PoolRentResult<T> Rent<T>(
            string poolId,
            PoolRentOptions? options = null)
            where T : class
        {
            if (typeof(T) != typeof(ObjectPoolServiceContractTests.PooledTestItem))
            {
                return PoolRentResult<T>.TypeMismatch(poolId);
            }

            var effectiveOptions = options ?? new PoolRentOptions();
            var instance = (T)(object)new ObjectPoolServiceContractTests.PooledTestItem();
            var lease = new PoolLease<T>(
                new PoolHandle(poolId, itemId: 1, generation: 1),
                instance,
                effectiveOptions.OwnerId,
                isTransientUnpooled: false);
            return PoolRentResult<T>.Rented(poolId, lease);
        }

        public PoolReturnResult Return<T>(
            PoolLease<T> lease,
            PoolReturnOptions? options = null)
            where T : class
        {
            ArgumentNullException.ThrowIfNull(lease);
            var effectiveOptions = options ?? new PoolReturnOptions();
            return PoolReturnResult.Returned(lease.Handle, lease.OwnerId, effectiveOptions.Reason);
        }

        public PoolCommandResult ReturnOwner(
            string ownerId,
            PoolReturnOptions? options = null)
        {
            _ = options;
            _ = ownerId;
            return new PoolCommandResult(PoolCommandStatus.OwnerReturned, "pool.test.item", affectedCount: 1, errorCode: null, "Owner leases returned.");
        }

        public bool TryGetSnapshot(string poolId, out PoolSnapshot snapshot)
        {
            snapshot = _snapshots.SingleOrDefault(item => item.PoolId == poolId)!;
            return snapshot is not null;
        }

        public IReadOnlyList<PoolSnapshot> GetAllSnapshots()
        {
            return Snapshots;
        }

        public PoolCommandResult Trim(
            string poolId,
            PoolTrimOptions? options = null)
        {
            _ = options;
            return new PoolCommandResult(PoolCommandStatus.Trimmed, poolId, affectedCount: 0, errorCode: null, "Pool trimmed.");
        }

        public PoolCommandResult DisposePool(
            string poolId,
            PoolDisposeOptions? options = null)
        {
            _ = options;
            return new PoolCommandResult(PoolCommandStatus.Disposed, poolId, affectedCount: 0, errorCode: null, "Pool disposed.");
        }
    }
}
