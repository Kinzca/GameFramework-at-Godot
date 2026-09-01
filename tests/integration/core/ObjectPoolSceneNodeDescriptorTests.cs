using GameFrameworkAtGodot.Core;

internal static class ObjectPoolSceneNodeDescriptorTests
{
    private const string SceneResourceKey = "scene.pool.projectile";
    private const string PermanentSceneResourceKey = "scene.pool.permanent";
    private const string WrongTypeResourceKey = "resource.pool.not_scene";
    private const string PoolId = "pool.scene.projectile";

    public static void SceneNodeDescriptorsRejectRawPathsAndInvalidResourceBoundaries()
    {
        TestAssert.Throws<ArgumentException>(() => new ObjectPoolDescriptor(
            "pool.scene.raw_path",
            PoolObjectKind.SceneNode,
            typeof(TestSceneNode),
            resourceKey: "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.AdapterControlled,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.ProjectDefault));

        var harness = CreateHarness();
        var valid = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, SceneResourceKey));
        var duplicate = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, SceneResourceKey));
        var missingKey = harness.Pools.RegisterPool(CreateSceneDescriptor("pool.scene.missing_key", resourceKey: null));
        var unknownKey = harness.Pools.RegisterPool(CreateSceneDescriptor("pool.scene.unknown_key", "scene.pool.unknown"));
        var wrongType = harness.Pools.RegisterPool(CreateSceneDescriptor("pool.scene.wrong_type", WrongTypeResourceKey));
        var permanentCache = harness.Pools.RegisterPool(CreateSceneDescriptor("pool.scene.permanent_cache", PermanentSceneResourceKey));
        var unsupportedParent = harness.Pools.RegisterPool(CreateSceneDescriptor(
            "pool.scene.unsupported_parent",
            SceneResourceKey,
            parentPolicy: PoolParentPolicy.NotApplicable));
        var coreRequired = harness.Pools.RegisterPool(CreateSceneDescriptor(
            "pool.scene.core_required",
            SceneResourceKey,
            requiredForCoreBoot: true,
            category: FrameworkPackageCategory.Core));

        TestAssert.Equal(PoolCommandStatus.Registered, valid.Status);
        TestAssert.Equal(PoolCommandStatus.AlreadyRegistered, duplicate.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, missingKey.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, unknownKey.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, wrongType.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, permanentCache.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, unsupportedParent.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, coreRequired.Status);
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Registered scene-node pool should expose a plain snapshot.");
        TestAssert.Equal(PoolObjectKind.SceneNode, snapshot.Kind);
        TestAssert.Equal(PoolState.Registered, snapshot.State);
        TestAssert.Equal(2, snapshot.MaxCapacity);
    }

    public static void SceneNodePrewarmLoadsThroughResourceServiceAndKeepsPublicResultsPlain()
    {
        var adapter = new RecordingResourceLoadAdapter();
        var harness = CreateHarness(adapter: adapter);
        var register = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, SceneResourceKey));
        var prewarm = harness.Pools.PrewarmAsync(PoolId, 2).GetAwaiter().GetResult();
        var prewarmAgain = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();
        var rent = harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot"));

        TestAssert.Equal(PoolCommandStatus.Registered, register.Status);
        TestAssert.Equal(PoolCommandStatus.Warmed, prewarm.Status);
        TestAssert.Equal(2, prewarm.AffectedCount);
        TestAssert.Equal(PoolCommandStatus.NoOp, prewarmAgain.Status);
        TestAssert.Equal(1, adapter.Requests.Count);
        TestAssert.Equal(SceneResourceKey, adapter.Requests[0].ResourceKey);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, adapter.Requests[0].ExpectedType);
        TestAssert.Equal(ResourceCatalogCategory.Scene, adapter.Requests[0].Category);
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Prewarmed scene-node pool should expose a plain snapshot.");
        TestAssert.Equal(PoolState.Ready, snapshot.State);
        TestAssert.Equal(1, snapshot.AvailableCount);
        TestAssert.Equal(1, snapshot.RentedCount);
        TestAssert.Equal(2, snapshot.Capacity);
        TestAssert.Equal(2, snapshot.TotalCreated);
        TestAssert.Equal(PoolCommandStatus.Rented, rent.Status);
        TestAssert.Equal("procedure.boot", rent.Lease?.OwnerId);
        TestAssert.True(harness.Diagnostics.Recent().All(record => !record.Context.Values.Any(value => value.Contains("res://", StringComparison.Ordinal))),
            "Object-pool diagnostics should not leak catalog paths.");
    }

    public static void SceneNodeDisposeReleasesFrameworkOwnedResourceReference()
    {
        var adapter = new RecordingResourceLoadAdapter();
        var harness = CreateHarness(adapter: adapter);
        _ = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, SceneResourceKey));
        _ = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();

        var cachedBeforeDispose = harness.Resources!.InspectCache<object>(SceneResourceKey);
        var dispose = harness.Pools.DisposePool(PoolId);
        var disposeAgain = harness.Pools.DisposePool(PoolId);
        var cachedAfterDispose = harness.Resources!.InspectCache<object>(SceneResourceKey);

        TestAssert.Equal(ResourceCacheLookupStatus.Hit, cachedBeforeDispose.Status);
        TestAssert.Equal(PoolCommandStatus.Disposed, dispose.Status);
        TestAssert.Equal(1, dispose.AffectedCount);
        TestAssert.Equal(PoolCommandStatus.NoOp, disposeAgain.Status);
        TestAssert.Equal(ResourceCacheLookupStatus.Released, cachedAfterDispose.Status);
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Disposed scene-node pool should keep a stable snapshot.");
        TestAssert.Equal(PoolState.Disposed, snapshot.State);
        TestAssert.Equal(1, snapshot.TotalRetired);
        TestAssert.Equal(1, adapter.Requests.Count);
    }

    public static void SceneNodePoolBoundaryIsAbsentSafeForMissingDefaultOrOptionalAssets()
    {
        var withoutResource = CreateHarness(includeResourceService: false);
        var noResourceService = withoutResource.Pools.RegisterPool(CreateSceneDescriptor(PoolId, SceneResourceKey));

        var missingDefaultCatalog = new ResourceCatalog([]);
        var missingDefault = CreateHarness(catalog: missingDefaultCatalog);
        var missingDefaultResult = missingDefault.Pools.RegisterPool(CreateSceneDescriptor(
            "pool.scene.projectdefault_missing",
            "scene.projectdefault.missing",
            category: FrameworkPackageCategory.ProjectDefault));
        var blockingDiagnostics = missingDefault.Diagnostics.Recent().Where(record => record.BlocksBoot).ToArray();

        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, noResourceService.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, missingDefaultResult.Status);
        TestAssert.True(!blockingDiagnostics.Any(), "Missing optional Project Default scene pool assets must not block Core boot.");
        TestAssert.True(missingDefault.Pools.GetAllSnapshots().All(snapshot => snapshot.Kind != PoolObjectKind.SceneNode),
            "Invalid scene-node descriptors should not leave partial pool snapshots.");
    }

    private static ObjectPoolHarness CreateHarness(
        ResourceCatalog? catalog = null,
        RecordingResourceLoadAdapter? adapter = null,
        RecordingSceneNodeLifecycleAdapter? sceneAdapter = null,
        bool includeResourceService = true)
    {
        var diagnostics = new DiagnosticsService(
            DiagnosticsService.DefaultCapacity,
            () => DateTimeOffset.UnixEpoch);
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var eventBus = new EventBus();
        var pools = new ObjectPoolService(sceneAdapter ?? new RecordingSceneNodeLifecycleAdapter());
        ResourceService? resources = null;

        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));

        if (includeResourceService)
        {
            resources = new ResourceService(catalog ?? CreateDefaultCatalog(), adapter ?? new RecordingResourceLoadAdapter());
            registry.Register<IResourceService>(
                resources,
                new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));
        }

        registry.Register<IObjectPoolService>(
            pools,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new ObjectPoolHarness(diagnostics, resources, pools);
    }

    private static ResourceCatalog CreateDefaultCatalog()
    {
        return new ResourceCatalog(
        [
            ResourceCatalogEntry.Scene(
                SceneResourceKey,
                "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                ResourceLoadMode.DeferredSynchronous,
                ResourceCachePolicy.SceneTransition,
                ResourceCatalogSource.EditorAuthored,
                diagnosticName: "projectile scene pool",
                displayName: "Projectile Scene Pool"),
            ResourceCatalogEntry.Scene(
                PermanentSceneResourceKey,
                "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                ResourceLoadMode.DeferredSynchronous,
                ResourceCachePolicy.Permanent,
                ResourceCatalogSource.EditorAuthored,
                diagnosticName: "permanent scene pool",
                displayName: "Permanent Scene Pool"),
            new ResourceCatalogEntry(
                WrongTypeResourceKey,
                ResourceCatalogCategory.Generic,
                "res://assets/default/not_scene.tres",
                ResourceCatalogEntry.ResourceExpectedType,
                ResourceLoadMode.DeferredSynchronous,
                ResourceCachePolicy.SceneTransition,
                ResourceCatalogSource.EditorAuthored)
        ]);
    }

    private static ObjectPoolDescriptor CreateSceneDescriptor(
        string poolId,
        string? resourceKey,
        int maxCapacity = 2,
        PoolParentPolicy parentPolicy = PoolParentPolicy.AdapterControlled,
        bool requiredForCoreBoot = false,
        FrameworkPackageCategory category = FrameworkPackageCategory.ProjectDefault)
    {
        return new ObjectPoolDescriptor(
            poolId,
            PoolObjectKind.SceneNode,
            typeof(TestSceneNode),
            resourceKey,
            initialCapacity: 0,
            maxCapacity,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            parentPolicy,
            requiredForCoreBoot,
            category);
    }

    private sealed record ObjectPoolHarness(
        DiagnosticsService Diagnostics,
        ResourceService? Resources,
        ObjectPoolService Pools);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly object _resource = new LoadedSceneResource("scene-pool-test-resource");

        public string AdapterName => "test.object-pool.scene-node";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(_resource));
        }
    }

    private sealed record LoadedSceneResource(string Id);

    private sealed class TestSceneNode
    {
        public string Parent { get; set; } = string.Empty;

        public bool IsValid { get; set; } = true;

        public bool IsQueued { get; set; }

        public int DisposeCount { get; set; }
    }

    private sealed class RecordingSceneNodeLifecycleAdapter : ISceneNodePoolLifecycleAdapter
    {
        public string AdapterName => "test.object-pool.scene-node.lifecycle";

        public bool SupportsRequestReady => true;

        public bool IsLifecycleThread => true;

        public SceneNodePoolInstantiateResult Instantiate(SceneNodePoolInstantiateRequest request)
        {
            _ = request;
            return SceneNodePoolInstantiateResult.Created(new TestSceneNode());
        }

        public SceneNodePoolLifecycleResult StoreInactive(SceneNodePoolLifecycleRequest request)
        {
            ((TestSceneNode)request.Instance).Parent = "framework.pool.inactive";
            return SceneNodePoolLifecycleResult.Ok("stored inactive");
        }

        public SceneNodePoolLifecycleResult Activate(SceneNodePoolLifecycleRequest request)
        {
            ((TestSceneNode)request.Instance).Parent = request.ParentHint ?? "framework.pool.active";
            return SceneNodePoolLifecycleResult.Ok("activated");
        }

        public SceneNodePoolLifecycleResult Deactivate(SceneNodePoolLifecycleRequest request)
        {
            ((TestSceneNode)request.Instance).Parent = "framework.pool.inactive";
            return SceneNodePoolLifecycleResult.Ok("deactivated");
        }

        public SceneNodePoolLifecycleResult RequestReady(SceneNodePoolLifecycleRequest request)
        {
            _ = request;
            return SceneNodePoolLifecycleResult.Ok("ready requested");
        }

        public SceneNodePoolLifecycleResult Dispose(SceneNodePoolLifecycleRequest request)
        {
            var node = (TestSceneNode)request.Instance;
            node.DisposeCount++;
            node.IsValid = false;
            node.IsQueued = true;
            return SceneNodePoolLifecycleResult.Ok("disposed");
        }

        public bool IsInstanceValid(object instance)
        {
            return ((TestSceneNode)instance).IsValid;
        }

        public bool IsQueuedForDeletion(object instance)
        {
            return ((TestSceneNode)instance).IsQueued;
        }
    }
}
