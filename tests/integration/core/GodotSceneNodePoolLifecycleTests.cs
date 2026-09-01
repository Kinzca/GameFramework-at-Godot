using GameFrameworkAtGodot.Core;

internal static class GodotSceneNodePoolLifecycleTests
{
    private const string SceneResourceKey = "scene.pool.lifecycle";
    private const string PoolId = "pool.scene.lifecycle";
    private const string OtherPoolId = "pool.scene.other";

    public static void SceneNodePrewarmRentReturnUsesInactiveParentAndPoolHooks()
    {
        var adapter = new RecordingSceneNodeLifecycleAdapter();
        var harness = CreateHarness(adapter);
        var register = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, resetPolicy: PoolResetPolicy.TryResetOnReturn));
        var prewarm = harness.Pools.PrewarmAsync(PoolId, 2).GetAwaiter().GetResult();
        var rent = harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot", parentHint: "scene.active.projectiles"));
        var lease = RequireLease(rent);
        var rentedNode = lease.Instance;

        TestAssert.Equal(PoolCommandStatus.Registered, register.Status);
        TestAssert.Equal(PoolCommandStatus.Warmed, prewarm.Status);
        TestAssert.Equal(2, prewarm.AffectedCount);
        TestAssert.Equal(2, adapter.CreatedNodes.Count);
        TestAssert.Equal(2, adapter.StoreInactiveCalls);
        TestAssert.Equal(PoolCommandStatus.Rented, rent.Status);
        TestAssert.Equal("procedure.boot", lease.OwnerId);
        TestAssert.Equal("scene.active.projectiles", rentedNode.Parent);
        TestAssert.Equal(1, rentedNode.RentCount);
        TestAssert.Equal(0, rentedNode.RequestReadyCount);

        var returned = harness.Pools.Return(lease);

        TestAssert.Equal(PoolCommandStatus.Returned, returned.Status);
        TestAssert.Equal("framework.pool.inactive", rentedNode.Parent);
        TestAssert.Equal(1, rentedNode.ReturnResetCount);
        TestAssert.Equal(0, rentedNode.DisposeCount);

        var rerent = harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot", parentHint: "scene.active.projectiles"));
        var rerentLease = RequireLease(rerent);

        TestAssert.Equal(PoolCommandStatus.Rented, rerent.Status);
        TestAssert.True(ReferenceEquals(rentedNode, rerentLease.Instance), "Returned scene-node instances should be reused instead of deleted.");
        TestAssert.Equal(2, rerentLease.Instance.RentCount);
        TestAssert.Equal(2, rerentLease.Handle.Generation);
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Scene-node pool should expose lifecycle snapshot.");
        TestAssert.Equal(PoolObjectKind.SceneNode, snapshot.Kind);
        TestAssert.Equal(PoolState.Ready, snapshot.State);
        TestAssert.Equal(1, snapshot.AvailableCount);
        TestAssert.Equal(1, snapshot.RentedCount);
        TestAssert.Equal(2, snapshot.Capacity);
        TestAssert.Equal(2, snapshot.TotalCreated);
        TestAssert.Equal(0, snapshot.TotalRetired);
        TestAssert.Equal(0, snapshot.InvalidReturns);
    }

    public static void SceneNodeInvalidReturnTrimDisposeAndWrongPoolAreDiagnosed()
    {
        var adapter = new RecordingSceneNodeLifecycleAdapter();
        var harness = CreateHarness(adapter);
        _ = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId, maxCapacity: 3));
        _ = harness.Pools.RegisterPool(CreateSceneDescriptor(OtherPoolId, resourceKey: SceneResourceKey, maxCapacity: 1));
        _ = harness.Pools.PrewarmAsync(PoolId, 2).GetAwaiter().GetResult();

        var invalidLease = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));
        invalidLease.Instance.IsQueued = true;
        var invalidReturn = harness.Pools.Return(invalidLease);
        var reusableLease = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));
        var normalReturn = harness.Pools.Return(reusableLease);
        var doubleReturn = harness.Pools.Return(reusableLease);
        var wrongPoolReturn = harness.Pools.Return(new PoolLease<TestSceneNode>(
            new PoolHandle(OtherPoolId, reusableLease.Handle.ItemId, reusableLease.Handle.Generation),
            reusableLease.Instance,
            reusableLease.OwnerId,
            reusableLease.IsTransientUnpooled));
        var trim = harness.Pools.Trim(PoolId, new PoolTrimOptions(targetAvailableCount: 0));
        var rentedBeforeDispose = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));
        var dispose = harness.Pools.DisposePool(PoolId);
        var lateReturn = harness.Pools.Return(rentedBeforeDispose, new PoolReturnOptions(PoolReturnReason.PoolDisposed));

        TestAssert.Equal(PoolCommandStatus.HookFailed, invalidReturn.Status);
        TestAssert.Equal("gf.pool.scene.node_invalid", invalidReturn.ErrorCode);
        TestAssert.Equal(PoolCommandStatus.Returned, normalReturn.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, doubleReturn.Status);
        TestAssert.Equal(PoolCommandStatus.InvalidLease, wrongPoolReturn.Status);
        TestAssert.Equal(PoolCommandStatus.Trimmed, trim.Status);
        TestAssert.True(trim.AffectedCount >= 1, "Trim should dispose available scene-node instances.");
        TestAssert.Equal(PoolCommandStatus.Disposed, dispose.Status);
        TestAssert.Equal(PoolCommandStatus.Disposed, lateReturn.Status);
        TestAssert.True(adapter.DisposeCalls >= 3, "Invalid return, trim, and dispose should use the safe adapter disposal path.");
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Disposed scene-node pool should keep a stable snapshot.");
        TestAssert.Equal(PoolState.Disposed, snapshot.State);
        TestAssert.Equal(0, snapshot.AvailableCount);
        TestAssert.Equal(0, snapshot.RentedCount);
        TestAssert.Equal(0, snapshot.Capacity);
        TestAssert.True(snapshot.TotalRetired >= 3, "Retired count should include invalid, trimmed, and disposed scene-node instances.");
        TestAssert.True(snapshot.InvalidReturns >= 2, "Double return and wrong-pool return should be counted as invalid returns.");
    }

    public static void SceneNodeRequestReadyPolicyIsExplicitAndAdapterGated()
    {
        var unsupported = CreateHarness(new RecordingSceneNodeLifecycleAdapter(supportsRequestReady: false));
        var rejected = unsupported.Pools.RegisterPool(CreateSceneDescriptor(
            PoolId,
            readyPolicy: PoolReadyPolicy.RequestReadyBeforeRent));

        var adapter = new RecordingSceneNodeLifecycleAdapter(supportsRequestReady: true);
        var harness = CreateHarness(adapter);
        var register = harness.Pools.RegisterPool(CreateSceneDescriptor(
            PoolId,
            readyPolicy: PoolReadyPolicy.RequestReadyBeforeRent));
        _ = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();
        var first = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));
        _ = harness.Pools.Return(first);
        var second = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));

        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, rejected.Status);
        TestAssert.Equal(PoolCommandStatus.Registered, register.Status);
        TestAssert.True(ReferenceEquals(first.Instance, second.Instance), "Request-ready policy should not force instance recreation.");
        TestAssert.Equal(2, first.Instance.RequestReadyCount);
        TestAssert.Equal(2, first.Instance.Child.RequestReadyCount);
        TestAssert.True(adapter.OperationIndex("request_ready") < adapter.OperationIndex("activate"), "RequestReady should run before active re-entry.");
        TestAssert.Equal(2, adapter.RequestReadyCalls);
    }

    public static void SceneNodeRootTypeAndRequiredResetHookFailuresAreContained()
    {
        var missingHook = CreateHarness(new RecordingSceneNodeLifecycleAdapter());
        var resetRejected = missingHook.Pools.RegisterPool(new ObjectPoolDescriptor(
            "pool.scene.missing_reset",
            PoolObjectKind.SceneNode,
            typeof(PlainSceneNode),
            SceneResourceKey,
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.RequireResetOnReturn,
            PoolParentPolicy.KeepInactiveParent,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.ProjectDefault));

        var adapter = new RecordingSceneNodeLifecycleAdapter(createWrongRoot: true);
        var harness = CreateHarness(adapter);
        _ = harness.Pools.RegisterPool(new ObjectPoolDescriptor(
            PoolId,
            PoolObjectKind.SceneNode,
            typeof(OtherSceneNode),
            SceneResourceKey,
            initialCapacity: 0,
            maxCapacity: 1,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.None,
            PoolParentPolicy.KeepInactiveParent,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.ProjectDefault));
        var prewarm = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();
        var rent = harness.Pools.Rent<OtherSceneNode>(PoolId);

        TestAssert.Equal(PoolCommandStatus.InvalidDescriptor, resetRejected.Status);
        TestAssert.Equal(PoolCommandStatus.ResourceLoadFailed, prewarm.Status);
        TestAssert.Equal("gf.pool.scene.root_type_mismatch", prewarm.ErrorCode);
        TestAssert.Equal(PoolCommandStatus.ResourceLoadFailed, rent.Status);
        TestAssert.True(rent.Lease is null, "Failed scene-node instantiation must not expose a lease.");
        TestAssert.True(adapter.DisposeCalls >= 1, "Wrong root instances should be disposed before they can be reused.");
    }

    public static void SceneNodeLifecycleThreadGateBlocksUnsafeAdapterCalls()
    {
        var adapter = new RecordingSceneNodeLifecycleAdapter(isLifecycleThread: false);
        var harness = CreateHarness(adapter);
        _ = harness.Pools.RegisterPool(CreateSceneDescriptor(PoolId));
        var prewarm = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();
        var rent = harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot"));

        TestAssert.Equal(PoolCommandStatus.ResourceLoadFailed, prewarm.Status);
        TestAssert.Equal("gf.pool.scene.lifecycle_thread_required", prewarm.ErrorCode);
        TestAssert.Equal(0, adapter.CreatedNodes.Count);
        TestAssert.Equal(0, adapter.StoreInactiveCalls);
        TestAssert.Equal(PoolCommandStatus.ResourceLoadFailed, rent.Status);
        TestAssert.Equal("gf.pool.scene.lifecycle_thread_required", rent.ErrorCode);
        TestAssert.True(rent.Lease is null, "Lifecycle-thread rejection must not expose a lease.");

        adapter.IsLifecycleThread = true;
        var recoveredPrewarm = harness.Pools.PrewarmAsync(PoolId, 1).GetAwaiter().GetResult();
        var recoveredRent = RequireLease(harness.Pools.Rent<TestSceneNode>(PoolId, new PoolRentOptions("procedure.boot")));
        adapter.IsLifecycleThread = false;
        var rejectedReturn = harness.Pools.Return(recoveredRent);

        TestAssert.Equal(PoolCommandStatus.Warmed, recoveredPrewarm.Status);
        TestAssert.Equal(PoolCommandStatus.HookFailed, rejectedReturn.Status);
        TestAssert.Equal("gf.pool.scene.lifecycle_thread_required", rejectedReturn.ErrorCode);
        TestAssert.Equal("framework.pool.active", recoveredRent.Instance.Parent);
        TestAssert.Equal(0, recoveredRent.Instance.ReturnResetCount);
        TestAssert.True(harness.Pools.TryGetSnapshot(PoolId, out var snapshot), "Thread-rejected return should preserve the active lease for a later safe return.");
        TestAssert.Equal(1, snapshot.RentedCount);
    }

    public static void SceneNodeLifecycleEvidenceDocumentsAutomationAndRuntimeBoundary()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, "ccgs-data", "production", "qa", "evidence", "gf-pool-godot-scene-node-lifecycle.md"));

        TestAssert.True(evidence.Contains("Automated C# adapter lifecycle: PASS", StringComparison.Ordinal), "Evidence should record automated adapter lifecycle pass.");
        TestAssert.True(evidence.Contains("Godot editor/headless runtime scene-node execution: NOT RUN", StringComparison.Ordinal), "Evidence should record exact Godot runtime status.");
        TestAssert.True(evidence.Contains("Story 006", StringComparison.Ordinal), "Evidence should hand off runtime consumer proof to Story 006.");
        TestAssert.True(evidence.Contains("Return() does not delete reusable instances", StringComparison.Ordinal), "Evidence should document non-deleting return semantics.");
    }

    private static ObjectPoolHarness CreateHarness(RecordingSceneNodeLifecycleAdapter adapter)
    {
        var diagnostics = new DiagnosticsService(
            DiagnosticsService.DefaultCapacity,
            () => DateTimeOffset.UnixEpoch);
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var eventBus = new EventBus();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resources = new ResourceService(CreateCatalog(), resourceAdapter);
        var pools = new ObjectPoolService(adapter);

        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));
        registry.Register<IResourceService>(
            resources,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false));
        registry.Register<IObjectPoolService>(
            pools,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new ObjectPoolHarness(diagnostics, resources, pools);
    }

    private static ResourceCatalog CreateCatalog()
    {
        return new ResourceCatalog(
        [
            ResourceCatalogEntry.Scene(
                SceneResourceKey,
                "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                ResourceLoadMode.DeferredSynchronous,
                ResourceCachePolicy.SceneTransition,
                ResourceCatalogSource.EditorAuthored,
                diagnosticName: "scene node lifecycle pool",
                displayName: "Scene Node Lifecycle Pool")
        ]);
    }

    private static ObjectPoolDescriptor CreateSceneDescriptor(
        string poolId,
        string resourceKey = SceneResourceKey,
        int maxCapacity = 2,
        PoolOverflowPolicy overflowPolicy = PoolOverflowPolicy.ExpandUntilMax,
        PoolResetPolicy resetPolicy = PoolResetPolicy.TryResetOnReturn,
        PoolReadyPolicy readyPolicy = PoolReadyPolicy.UsePoolHooks)
    {
        return new ObjectPoolDescriptor(
            poolId,
            PoolObjectKind.SceneNode,
            typeof(TestSceneNode),
            resourceKey,
            initialCapacity: 0,
            maxCapacity,
            overflowPolicy,
            resetPolicy,
            PoolParentPolicy.KeepInactiveParent,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.ProjectDefault,
            readyPolicy);
    }

    private static PoolLease<T> RequireLease<T>(PoolRentResult<T> result) where T : class
    {
        TestAssert.Equal(PoolCommandStatus.Rented, result.Status);
        TestAssert.True(result.Lease is not null, "Rent should return a lease.");
        return result.Lease!;
    }

    private sealed record ObjectPoolHarness(
        DiagnosticsService Diagnostics,
        ResourceService Resources,
        ObjectPoolService Pools);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly object _resource = new LoadedSceneResource("scene-node-lifecycle-resource");

        public string AdapterName => "test.pool.scene-node.resource";

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            _ = request;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(_resource));
        }
    }

    private sealed record LoadedSceneResource(string Id);

    private sealed class RecordingSceneNodeLifecycleAdapter : ISceneNodePoolLifecycleAdapter
    {
        private readonly bool _createWrongRoot;

        public RecordingSceneNodeLifecycleAdapter(
            bool supportsRequestReady = true,
            bool createWrongRoot = false,
            bool isLifecycleThread = true)
        {
            SupportsRequestReady = supportsRequestReady;
            _createWrongRoot = createWrongRoot;
            IsLifecycleThread = isLifecycleThread;
        }

        public string AdapterName => "test.pool.scene-node.lifecycle";

        public bool SupportsRequestReady { get; }

        public bool IsLifecycleThread { get; set; }

        public int StoreInactiveCalls { get; private set; }

        public int RequestReadyCalls { get; private set; }

        public int DisposeCalls { get; private set; }

        public List<TestSceneNode> CreatedNodes { get; } = [];

        public List<string> Operations { get; } = [];

        public SceneNodePoolInstantiateResult Instantiate(SceneNodePoolInstantiateRequest request)
        {
            Operations.Add("instantiate");
            if (_createWrongRoot)
            {
                var wrong = new TestSceneNode("wrong-root");
                CreatedNodes.Add(wrong);
                return SceneNodePoolInstantiateResult.Created(wrong);
            }

            var node = new TestSceneNode(request.PoolId);
            CreatedNodes.Add(node);
            return SceneNodePoolInstantiateResult.Created(node);
        }

        public SceneNodePoolLifecycleResult StoreInactive(SceneNodePoolLifecycleRequest request)
        {
            Operations.Add("store_inactive");
            StoreInactiveCalls++;
            var node = (TestSceneNode)request.Instance;
            node.Parent = "framework.pool.inactive";
            node.IsActive = false;
            return SceneNodePoolLifecycleResult.Ok("stored inactive");
        }

        public SceneNodePoolLifecycleResult Activate(SceneNodePoolLifecycleRequest request)
        {
            Operations.Add("activate");
            var node = (TestSceneNode)request.Instance;
            node.Parent = request.ParentHint ?? "framework.pool.active";
            node.IsActive = true;
            return SceneNodePoolLifecycleResult.Ok("activated");
        }

        public SceneNodePoolLifecycleResult Deactivate(SceneNodePoolLifecycleRequest request)
        {
            Operations.Add("deactivate");
            var node = (TestSceneNode)request.Instance;
            node.Parent = "framework.pool.inactive";
            node.IsActive = false;
            return SceneNodePoolLifecycleResult.Ok("deactivated");
        }

        public SceneNodePoolLifecycleResult RequestReady(SceneNodePoolLifecycleRequest request)
        {
            Operations.Add("request_ready");
            RequestReadyCalls++;
            var node = (TestSceneNode)request.Instance;
            node.RequestReadyCount++;
            node.Child.RequestReadyCount++;
            return SceneNodePoolLifecycleResult.Ok("ready requested");
        }

        public SceneNodePoolLifecycleResult Dispose(SceneNodePoolLifecycleRequest request)
        {
            Operations.Add("dispose");
            DisposeCalls++;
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

        public int OperationIndex(string operation)
        {
            return Operations.IndexOf(operation);
        }
    }

    private sealed class TestSceneNode : IPooledObject
    {
        public TestSceneNode(string id)
        {
            Id = id;
            Child = new PlainSceneNode();
        }

        public string Id { get; }

        public string Parent { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public bool IsValid { get; set; } = true;

        public bool IsQueued { get; set; }

        public int DisposeCount { get; set; }

        public int RentCount { get; private set; }

        public int ReturnResetCount { get; private set; }

        public int RequestReadyCount { get; set; }

        public PlainSceneNode Child { get; }

        public void OnRent(PoolRentContext context)
        {
            _ = context;
            RentCount++;
        }

        public bool TryResetOnReturn(PoolReturnContext context)
        {
            _ = context;
            ReturnResetCount++;
            IsActive = false;
            return true;
        }
    }

    private sealed class PlainSceneNode
    {
        public int RequestReadyCount { get; set; }
    }

    private sealed class OtherSceneNode
    {
    }
}
