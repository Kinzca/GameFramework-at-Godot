using GameFrameworkAtGodot.Core;

internal static class ResourceServiceTests
{
    private const string SyncKey = "resource.test.sync";
    private const string NoCacheKey = "resource.test.no_cache";
    private const string SceneTransitionKey = "resource.test.scene_transition";
    private const string PermanentKey = "resource.test.permanent";

    public static void ResourceServiceLoadsCachesAndReleasesOwnedResources()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var adapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("session")));
        var service = CreateService(
            adapter,
            new ResourceCatalogEntry(
                SyncKey,
                ResourceCatalogCategory.Generic,
                "res://assets/test/session_resource.tres",
                expectedType: "FakeResource",
                ResourceLoadMode.Synchronous,
                ResourceCachePolicy.Session));
        Initialize(service, diagnostics);

        var first = service.Load<FakeResource>(SyncKey);
        var second = service.Load<FakeResource>(SyncKey);
        var lookup = service.InspectCache<FakeResource>(SyncKey);
        var cached = service.TryGetCached<FakeResource>(SyncKey, out var cachedResource);
        var released = service.Release(SyncKey);
        var afterRelease = service.InspectCache<FakeResource>(SyncKey);
        var third = service.Load<FakeResource>(SyncKey);

        TestAssert.True(ReferenceEquals(first, second), "Session cache should return the same framework-owned reference on repeated loads.");
        TestAssert.True(cached, "TryGetCached should return a cached typed resource after load.");
        TestAssert.True(ReferenceEquals(first, cachedResource), "TryGetCached should expose the retained framework-owned reference.");
        TestAssert.Equal(ResourceCacheLookupStatus.Hit, lookup.Status);
        TestAssert.Equal(ResourceReleaseStatus.Released, released.Status);
        TestAssert.Equal(ResourceCacheLookupStatus.Released, afterRelease.Status);
        TestAssert.True(!ReferenceEquals(first, third), "Loading after release should call the adapter again.");
        TestAssert.Equal(2, adapter.LoadCount);
    }

    public static void ResourceServiceRejectsSyncLoadWhenCatalogRequiresDeferredBoundary()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var adapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("deferred")));
        var service = CreateService(
            adapter,
            ResourceCatalogEntry.Scene(
                "scene.test.deferred",
                "res://addons/game_framework_project_default/scenes/default/Loading.tscn"));
        Initialize(service, diagnostics);

        TestAssert.Throws<InvalidOperationException>(() => service.Load<object>("scene.test.deferred"));

        var asyncResource = service.LoadAsync<object>("scene.test.deferred", null, CancellationToken.None).GetAwaiter().GetResult();
        var diagnostic = diagnostics.Records.Single(record => record.Code == "gf.resource.load.sync_disallowed");

        TestAssert.True(asyncResource is not null, "Async/deferred load boundary should remain available when sync load is rejected.");
        TestAssert.Equal("GF-RESOURCE", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Runtime sync-load misuse should not block Core boot after initialization.");
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous.ToString(), diagnostic.Context["allowed_load_mode"]);
    }

    public static void ResourceServiceReportsCacheMissNotOwnedAndTypeMismatchAsPlainResults()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var adapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("no-cache")));
        var service = CreateService(
            adapter,
            new ResourceCatalogEntry(
                NoCacheKey,
                ResourceCatalogCategory.Generic,
                "res://assets/test/no_cache_resource.tres",
                expectedType: "FakeResource",
                ResourceLoadMode.Synchronous,
                ResourceCachePolicy.None));
        Initialize(service, diagnostics);

        var beforeLoad = service.InspectCache<FakeResource>(NoCacheKey);
        var loaded = service.Load<FakeResource>(NoCacheKey);
        var afterLoad = service.InspectCache<FakeResource>(NoCacheKey);
        var release = service.Release(NoCacheKey);
        var wrongType = service.InspectCache<string>(NoCacheKey);
        var cached = service.TryGetCached<string>(NoCacheKey, out _);

        TestAssert.True(loaded is not null, "No-cache loads should still return the adapter-owned resource to the caller.");
        TestAssert.Equal(ResourceCacheLookupStatus.Miss, beforeLoad.Status);
        TestAssert.Equal(ResourceCacheLookupStatus.NotOwned, afterLoad.Status);
        TestAssert.Equal(ResourceReleaseStatus.NotCached, release.Status);
        TestAssert.Equal(ResourceCacheLookupStatus.NotOwned, wrongType.Status);
        TestAssert.True(!cached, "TryGetCached should fail when GF-RESOURCE did not retain ownership.");
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Code == "gf.resource.cache.type_mismatch"),
            "Not-owned resources should not be reported as cache type mismatches.");
    }

    public static void ResourceServiceReportsUnknownTypeMismatchAdapterFailureAndException()
    {
        var unknownDiagnostics = new BufferedFrameworkDiagnostics();
        var unknownService = CreateService(
            new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("unused"))),
            DefaultSyncEntry());
        Initialize(unknownService, unknownDiagnostics);

        TestAssert.Throws<InvalidOperationException>(() =>
            unknownService.LoadAsync<FakeResource>("resource.test.missing", null, CancellationToken.None).GetAwaiter().GetResult());
        AssertDiagnostic(unknownDiagnostics, "gf.resource.key.unknown");

        var mismatchDiagnostics = new BufferedFrameworkDiagnostics();
        var mismatchService = CreateService(
            new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("wrong-type"))),
            DefaultSyncEntry());
        Initialize(mismatchService, mismatchDiagnostics);

        TestAssert.Throws<InvalidOperationException>(() => mismatchService.Load<string>(SyncKey));
        AssertDiagnostic(mismatchDiagnostics, "gf.resource.load.type_mismatch");

        var failedDiagnostics = new BufferedFrameworkDiagnostics();
        var failedService = CreateService(
            new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Failed("gf.resource.load.adapter_failed", "Adapter returned a failure result.")),
            DefaultSyncEntry());
        Initialize(failedService, failedDiagnostics);

        TestAssert.Throws<InvalidOperationException>(() =>
            failedService.LoadAsync<FakeResource>(SyncKey, null, CancellationToken.None).GetAwaiter().GetResult());
        AssertDiagnostic(failedDiagnostics, "gf.resource.load.adapter_failed");

        var exceptionDiagnostics = new BufferedFrameworkDiagnostics();
        var throwingService = CreateService(
            new ThrowingResourceLoadAdapter(),
            DefaultSyncEntry());
        Initialize(throwingService, exceptionDiagnostics);

        TestAssert.Throws<InvalidOperationException>(() =>
            throwingService.LoadAsync<FakeResource>(SyncKey, null, CancellationToken.None).GetAwaiter().GetResult());
        AssertDiagnostic(exceptionDiagnostics, "gf.resource.load.adapter_exception");
    }

    public static void ResourceServiceAvoidsAdapterForResolutionAndCacheTypeFailures()
    {
        var unknownDiagnostics = new BufferedFrameworkDiagnostics();
        var unknownAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("unused")));
        var unknownService = CreateService(unknownAdapter, DefaultSyncEntry());
        Initialize(unknownService, unknownDiagnostics);

        TestAssert.Throws<InvalidOperationException>(() =>
            unknownService.LoadAsync<FakeResource>("resource.test.missing", null, CancellationToken.None).GetAwaiter().GetResult());
        TestAssert.Equal(0, unknownAdapter.LoadCount);
        AssertDiagnostic(unknownDiagnostics, "gf.resource.key.unknown");

        var mismatchDiagnostics = new BufferedFrameworkDiagnostics();
        var mismatchAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("cached")));
        var mismatchService = CreateService(mismatchAdapter, DefaultSyncEntry());
        Initialize(mismatchService, mismatchDiagnostics);

        mismatchService.Load<FakeResource>(SyncKey);
        TestAssert.Throws<InvalidOperationException>(() => mismatchService.Load<string>(SyncKey));

        TestAssert.Equal(1, mismatchAdapter.LoadCount);
        AssertDiagnostic(mismatchDiagnostics, "gf.resource.cache.type_mismatch");
    }

    public static void ResourceServiceRespectsCachePolicyReleaseMatrix()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var adapter = new StubResourceLoadAdapter(request => ResourceLoadAdapterResult.Loaded(new FakeResource(request.ResourceKey)));
        var service = CreateService(
            adapter,
            CacheEntry(SceneTransitionKey, ResourceCachePolicy.SceneTransition),
            CacheEntry(PermanentKey, ResourceCachePolicy.Permanent));
        Initialize(service, diagnostics);

        service.Load<FakeResource>(SceneTransitionKey);
        var transitionRelease = service.Release(SceneTransitionKey);
        var transitionSecondRelease = service.Release(SceneTransitionKey);
        service.Load<FakeResource>(PermanentKey);
        var permanentRelease = service.Release(PermanentKey);
        var permanentLookup = service.InspectCache<FakeResource>(PermanentKey);

        TestAssert.Equal(ResourceReleaseStatus.Released, transitionRelease.Status);
        TestAssert.Equal(ResourceReleaseStatus.NotCached, transitionSecondRelease.Status);
        TestAssert.Equal(ResourceReleaseStatus.PermanentRetained, permanentRelease.Status);
        TestAssert.Equal(ResourceCacheLookupStatus.Hit, permanentLookup.Status);
        AssertDiagnostic(diagnostics, "gf.resource.release.not_cached");
    }

    public static void ResourceServicePropagatesCancellationWithoutGenericFailureDiagnostic()
    {
        var preCancelledDiagnostics = new BufferedFrameworkDiagnostics();
        var preCancelledAdapter = new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("unused")));
        var preCancelledService = CreateService(preCancelledAdapter, DefaultSyncEntry());
        Initialize(preCancelledService, preCancelledDiagnostics);
        using var preCancelled = new CancellationTokenSource();
        preCancelled.Cancel();

        TestAssert.Throws<OperationCanceledException>(() =>
            preCancelledService.LoadAsync<FakeResource>(SyncKey, null, preCancelled.Token).GetAwaiter().GetResult());
        TestAssert.Equal(0, preCancelledAdapter.LoadCount);

        var adapterDiagnostics = new BufferedFrameworkDiagnostics();
        using var adapterCancelled = new CancellationTokenSource();
        var cancellingAdapter = new StubResourceLoadAdapter(_ =>
        {
            adapterCancelled.Cancel();
            adapterCancelled.Token.ThrowIfCancellationRequested();
            return ResourceLoadAdapterResult.Loaded(new FakeResource("unreachable"));
        });
        var adapterService = CreateService(cancellingAdapter, DefaultSyncEntry());
        Initialize(adapterService, adapterDiagnostics);

        TestAssert.Throws<OperationCanceledException>(() =>
            adapterService.LoadAsync<FakeResource>(SyncKey, null, adapterCancelled.Token).GetAwaiter().GetResult());
        TestAssert.Equal(1, cancellingAdapter.LoadCount);
        AssertNoGenericFailureDiagnostics(preCancelledDiagnostics);
        AssertNoGenericFailureDiagnostics(adapterDiagnostics);
    }

    public static void ResourceServiceReportsReleaseFailuresDiagnostically()
    {
        var unknownDiagnostics = new BufferedFrameworkDiagnostics();
        var unknownService = CreateService(
            new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("unused"))),
            DefaultSyncEntry());
        Initialize(unknownService, unknownDiagnostics);

        var unknownRelease = unknownService.Release("resource.test.missing");

        TestAssert.Equal(ResourceReleaseStatus.UnknownKey, unknownRelease.Status);
        AssertDiagnostic(unknownDiagnostics, "gf.resource.key.unknown");

        var notCachedDiagnostics = new BufferedFrameworkDiagnostics();
        var notCachedService = CreateService(
            new StubResourceLoadAdapter(_ => ResourceLoadAdapterResult.Loaded(new FakeResource("unused"))),
            DefaultSyncEntry());
        Initialize(notCachedService, notCachedDiagnostics);

        var notCachedRelease = notCachedService.Release(SyncKey);

        TestAssert.Equal(ResourceReleaseStatus.NotCached, notCachedRelease.Status);
        var diagnostic = AssertDiagnostic(notCachedDiagnostics, "gf.resource.release.not_cached");
        TestAssert.Equal(ResourceReleaseStatus.NotCached.ToString(), diagnostic.Context["cache_state"]);
    }

    private static ResourceService CreateService(
        IResourceLoadAdapter adapter,
        params ResourceCatalogEntry[] entries)
    {
        return new ResourceService(new ResourceCatalog(entries), adapter);
    }

    private static ResourceCatalogEntry DefaultSyncEntry()
    {
        return CacheEntry(SyncKey, ResourceCachePolicy.Session);
    }

    private static ResourceCatalogEntry CacheEntry(string resourceKey, ResourceCachePolicy cachePolicy)
    {
        return new ResourceCatalogEntry(
            resourceKey,
            ResourceCatalogCategory.Generic,
            "res://assets/test/" + resourceKey.Replace(".", "_", StringComparison.Ordinal) + ".tres",
            expectedType: "FakeResource",
            ResourceLoadMode.Synchronous,
            cachePolicy);
    }

    private static void Initialize(ResourceService service, BufferedFrameworkDiagnostics diagnostics)
    {
        service.InitializeAsync(new FrameworkContext(new ServiceRegistry(), diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(BufferedFrameworkDiagnostics diagnostics, string code)
    {
        var diagnostic = diagnostics.Records.Single(record => record.Code == code);

        TestAssert.Equal("GF-RESOURCE", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot after the service is initialized.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include a remediation action.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-007"), $"{code} should link resource traceability.");
        TestAssert.True(
            !diagnostic.Context.Values.Any(value => value.Contains("res://", StringComparison.OrdinalIgnoreCase)),
            $"{code} diagnostics should not expose catalog resource paths.");
        return diagnostic;
    }

    private static void AssertNoGenericFailureDiagnostics(BufferedFrameworkDiagnostics diagnostics)
    {
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Code is "gf.resource.load.adapter_exception" or "gf.resource.load.failed"),
            "Cancellation should not be converted into a generic GF-RESOURCE load failure diagnostic.");
    }

    private sealed class FakeResource
    {
        public FakeResource(string id)
        {
            Id = id;
        }

        public string Id { get; }
    }

    private sealed class StubResourceLoadAdapter : IResourceLoadAdapter
    {
        private readonly Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> _load;

        public StubResourceLoadAdapter(Func<ResourceLoadAdapterRequest, ResourceLoadAdapterResult> load)
        {
            _load = load;
        }

        public string AdapterName => "test.resource.stub";

        public int LoadCount { get; private set; }

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            return Task.FromResult(_load(request));
        }
    }

    private sealed class ThrowingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.resource.throwing";

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Adapter failed before returning a result.");
        }
    }
}
