using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class DefaultFlowObjectPoolConsumerTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-pool-default-flow-consumer.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-pool-object-pool-contract-runtime-lifecycle/story-006-default-flow-pool-consumer-smoke-and-handoff-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-pool-object-pool-contract-runtime-lifecycle/EPIC.md";

    public static void DefaultFlowRouteConsumesObjectPoolThroughConcreteService()
    {
        var fixture = CreateRouteFixture();
        var controller = new DefaultFlowUiFormRouteController(
            fixture.Host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true),
            fixture.Probes.Add,
            new ImmediateDefaultUiThreadDispatcher());

        var route = controller.RunAsync(
                fixture.Context,
                DefaultStartupSettings.CreateDefault(),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var report = controller.LastObjectPoolConsumerReport;

        TestAssert.True(route.Succeeded, route.Message);
        TestAssert.True(report is not null, "Default Flow UIForm route should run the GF-POOL consumer when IObjectPoolService is registered.");
        AssertCompletedReport(report!);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", string.Join(" -> ", route.VisualPath));
        TestAssert.True(
            fixture.Probes.Any(line => line.Contains("GF_POOL_DEFAULT_FLOW:status=Completed", StringComparison.Ordinal)),
            "Probe output should expose the Default Flow object-pool smoke.");
        TestAssert.True(
            fixture.Diagnostics.Recent().Any(record => record.Code == DefaultFlowObjectPoolConsumer.CompletedDiagnosticCode),
            "Default Flow pool consumer should emit a completion diagnostic.");
        TestAssert.True(
            fixture.Pools.TryGetSnapshot(DefaultFlowObjectPoolConsumer.PoolId, out var finalSnapshot),
            "Default Flow pool should expose a final snapshot.");
        TestAssert.Equal(1, finalSnapshot.AvailableCount);
        TestAssert.Equal(0, finalSnapshot.RentedCount);
        TestAssert.Equal(0, finalSnapshot.InvalidReturns);
    }

    public static void DefaultFlowRuntimeDriverConsumesPoolAndLeavesNoOwnerLeaks()
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var pools = new ObjectPoolService();
        var routeController = new DefaultFlowUiFormRouteController(
            host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true),
            uiThreadDispatcher: new ImmediateDefaultUiThreadDispatcher());
        var runtime = CreateRuntime(host, pools, routeController, out var sceneAdapter);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        var report = routeController.LastObjectPoolConsumerReport;

        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, runtime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.Equal(2, sceneAdapter.Requests.Count);
        TestAssert.True(report is not null, "Runtime driver route should expose the GF-POOL consumer report.");
        AssertCompletedReport(report!);
        TestAssert.True(
            pools.TryGetSnapshot(DefaultFlowObjectPoolConsumer.PoolId, out var snapshot),
            "Runtime driver should leave the Default Flow pool snapshot available.");
        TestAssert.Equal(0, snapshot.RentedCount);
        TestAssert.Equal(0, snapshot.OwnerCount);
        TestAssert.Equal(0, snapshot.LeakCandidateCount);
        TestAssert.True(
            runtime.GetService<IDiagnosticsService>().Recent().Any(record => record.Code == DefaultFlowObjectPoolConsumer.CompletedDiagnosticCode),
            "Runtime driver diagnostics should include GF-POOL consumer completion.");
    }

    public static void CoreOnlyBootRemainsValidWithoutProjectDefaultPoolConsumer()
    {
        var coreOnly = new FrameworkRootRuntime();
        coreOnly.BootAsync().GetAwaiter().GetResult();

        var poolService = coreOnly.GetService<IObjectPoolService>();
        var trim = poolService.Trim(DefaultFlowObjectPoolConsumer.PoolId);

        TestAssert.Equal(FrameworkBootState.Booted, coreOnly.BootState);
        TestAssert.Equal(PoolFallbackStatus.FallbackActive, poolService.FallbackStatus);
        TestAssert.Equal(PoolCommandStatus.FallbackUnavailable, trim.Status);
        TestAssert.True(!poolService.Snapshots.Any(snapshot => snapshot.PoolId == DefaultFlowObjectPoolConsumer.PoolId), "Core-only boot must not register Project Default pool descriptors.");
        TestAssert.True(
            coreOnly.GetService<IDiagnosticsService>().Recent().All(record => record.Code != DefaultFlowObjectPoolConsumer.CompletedDiagnosticCode),
            "Core-only boot should not run the Project Default pool consumer.");
    }

    public static void ConsumerSourcesAvoidRawGodotInstantiationAndKeepCoreBoundary()
    {
        var consumerSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowObjectPoolConsumer.cs");
        var routeSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormDefaultFlowIntegration.cs");
        var startupSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs");
        var coreRuntimeText = string.Join(
            "\n",
            Directory.GetFiles(
                    Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime"),
                    "*.cs",
                    SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));

        RequireContains(consumerSource, "IObjectPoolService", "Consumer should use the Core object-pool service contract.");
        RequireContains(consumerSource, "ReturnOwner", "Consumer should clean up through owner-scoped cleanup.");
        RequireContains(consumerSource, DefaultFlowObjectPoolConsumer.PoolId, "Consumer should use a stable pool id.");
        RequireContains(consumerSource, DefaultFlowObjectPoolConsumer.OwnerId, "Consumer should use a stable owner id.");
        RequireContains(routeSource, "DefaultFlowObjectPoolConsumer", "Default Flow UIForm route should invoke the Project Default pool consumer.");
        RequireContains(startupSource, "objectPoolService: new ObjectPoolService()", "Project Default Godot runtime adapter configuration should install the concrete Core pool service.");
        TestAssert.True(!coreRuntimeText.Contains("DefaultFlowObjectPoolConsumer", StringComparison.Ordinal), "Core runtime must not depend on the Project Default pool consumer.");
        foreach (var token in new[] { "PackedScene.Instantiate(", "new Node(", "QueueFree(", ".Free(" })
        {
            TestAssert.True(
                !consumerSource.Contains(token, StringComparison.Ordinal),
                "Default Flow pool consumer must not bypass GF-POOL with raw Godot lifecycle token: " + token);
        }
    }

    public static void EvidenceDocumentsSnapshotsDeferredConsumersAndRuntimeBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "GF_POOL_DEFAULT_FLOW_CONSUMER_STORY_006_READY", "Evidence should include Story 006 marker.");
        RequireContains(evidence, "DefaultFlowObjectPoolConsumerTests.cs", "Evidence should name the automated test file.");
        RequireContains(evidence, "| Automated C# Default Flow route | PASS |", "Evidence should record automated route coverage.");
        RequireContains(evidence, "| Full FrameworkRootRuntime driver | PASS |", "Evidence should record runtime-driver coverage.");
        RequireContains(evidence, "| Godot editor visual proof | NOT RUN |", "Evidence should keep visual proof honest.");
        RequireContains(evidence, "pool.default.flow.status_token", "Evidence should record the stable pool id.");
        RequireContains(evidence, "projectdefault.default_flow.pool_consumer", "Evidence should record the owner token.");
        RequireContains(evidence, "Before rent", "Evidence should include before-rent snapshot.");
        RequireContains(evidence, "During rent", "Evidence should include rented snapshot.");
        RequireContains(evidence, "After owner cleanup", "Evidence should include cleanup snapshot.");
        RequireContains(evidence, "projectile", "Evidence should defer projectile pooling.");
        RequireContains(evidence, "vfx", "Evidence should defer VFX pooling.");
        RequireContains(evidence, "ui_virtual_list", "Evidence should defer UI virtual-list pooling.");
        RequireContains(evidence, "gameplay_entity", "Evidence should defer gameplay entity pooling.");
        RequireContains(story, "tests/integration/core/DefaultFlowObjectPoolConsumerTests.cs", "Story should cite the required test file.");
        RequireContains(epic, "006 | [Default Flow Pool Consumer Smoke And Handoff Evidence]", "Epic should list Story 006.");
    }

    private static void AssertCompletedReport(DefaultFlowObjectPoolConsumerReport report)
    {
        TestAssert.Equal(DefaultFlowObjectPoolConsumerStatus.Completed, report.Status);
        TestAssert.Equal(DefaultFlowObjectPoolConsumer.PoolId, report.PoolId);
        TestAssert.Equal(DefaultFlowObjectPoolConsumer.OwnerId, report.OwnerId);
        TestAssert.Equal(PoolCommandStatus.Warmed, report.PrewarmStatus);
        TestAssert.Equal(PoolCommandStatus.Rented, report.RentStatus);
        TestAssert.Equal(PoolCommandStatus.OwnerReturned, report.CleanupStatus);
        TestAssert.True(report.BeforeRentSnapshot is not null, "Completed report should include before-rent snapshot.");
        TestAssert.True(report.RentedSnapshot is not null, "Completed report should include rented snapshot.");
        TestAssert.True(report.AfterCleanupSnapshot is not null, "Completed report should include after-cleanup snapshot.");
        TestAssert.Equal(1, report.BeforeRentSnapshot!.AvailableCount);
        TestAssert.Equal(0, report.BeforeRentSnapshot.RentedCount);
        TestAssert.Equal(1, report.RentedSnapshot!.RentedCount);
        TestAssert.Equal(1, report.RentedSnapshot.HighWaterMark);
        TestAssert.Equal(1, report.AfterCleanupSnapshot!.AvailableCount);
        TestAssert.Equal(0, report.AfterCleanupSnapshot.RentedCount);
        TestAssert.Equal(0, report.AfterCleanupSnapshot.OwnerCount);
        TestAssert.Equal(0, report.AfterCleanupSnapshot.InvalidReturns);
        TestAssert.True(report.DeferredProductionConsumers.Contains("projectile"), "Report should defer projectile pooling.");
        TestAssert.True(report.DeferredProductionConsumers.Contains("vfx"), "Report should defer VFX pooling.");
    }

    private static RouteFixture CreateRouteFixture()
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var diagnostics = new DiagnosticsService();
        var events = new EventBus();
        var timer = new TimerService();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        var pools = new ObjectPoolService();
        var uiService = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            host,
            CreateSequentialGuidFactory());
        var services = new ServiceRegistry();
        services.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IEventBus>(events, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<ITimerService>(timer, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true, replaceableAdapterSlot: true));
        services.Register<IResourceService>(resourceService, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(uiService, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        services.Register<IObjectPoolService>(pools, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new RouteFixture(host, diagnostics, pools, context, []);
    }

    private static FrameworkRootRuntime CreateRuntime(
        RecordingIntegratedFairyGuiHost host,
        ObjectPoolService pools,
        DefaultFlowUiFormRouteController routeController,
        out RecordingSceneTransitionAdapter sceneAdapter)
    {
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        var uiService = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            host,
            CreateSequentialGuidFactory());
        sceneAdapter = new RecordingSceneTransitionAdapter();
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions:
            [
                new DefaultFlowStartupExtension(
                    new DefaultLoadingUiObservabilityOptions(),
                    new NoOpLoadingVisibilityDelay(),
                    routeController,
                    ProjectDefaultCompositionTestFactory.Create(uiService))
            ],
            configService: new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot()))),
            resourceService: resourceService,
            sceneTransitionAdapter: sceneAdapter,
            uiService: uiService,
            objectPoolService: pools);
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("efefefef-efef-efef-efef-" + text);
        };
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private sealed record RouteFixture(
        RecordingIntegratedFairyGuiHost Host,
        DiagnosticsService Diagnostics,
        ObjectPoolService Pools,
        IFrameworkContext Context,
        List<string> Probes);

    private sealed class NoOpLoadingVisibilityDelay : IDefaultLoadingVisibilityDelay
    {
        public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = duration;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.default_flow_pool.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(ResourceLoadAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            object loaded = request.ExpectedType == ResourceCatalogEntry.BytesExpectedType
                ? new byte[] { 1, 2, 3, 4 }
                : new LoadedRuntimeResource(request.ResourceKey);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(loaded));
        }
    }

    private sealed class RecordingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        public string AdapterName => "test.default_flow_pool.scene";

        public List<SceneTransitionAdapterRequest> Requests { get; } = [];

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "Test scene transition completed.",
                transitionClaimed: false));
        }
    }

    private sealed class RecordingIntegratedFairyGuiHost :
        IFairyGuiUiFormSurfaceHost,
        IFairyGuiTemplateUiFormBindingHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.default_flow_pool.host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public List<FairyGuiUiFormSurfaceRequest> OpenRequests { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public List<FairyGuiTemplateLoadingBindingRequest> LoadingRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> HomeNavigationRequests { get; } = [];

        public List<FairyGuiTemplateGuideContentBindingRequest> GuideContentRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> GuideBackNavigationRequests { get; } = [];

        public Task<FairyGuiUiFormSurfaceResult> OpenAsync(
            FairyGuiUiFormSurfaceRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenRequests.Add(request);
            _openInstanceIds.Add(request.Handle.InstanceId);
            return Task.FromResult(FairyGuiUiFormSurfaceResult.Opened());
        }

        public Task<FairyGuiUiFormSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            if (!_openInstanceIds.Remove(handle.InstanceId))
            {
                return Task.FromResult(FairyGuiUiFormSurfaceResult.UnknownInstance());
            }

            return Task.FromResult(FairyGuiUiFormSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openInstanceIds.Clear();
            return Task.CompletedTask;
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
            FairyGuiTemplateLoadingBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadingRequests.Add(request);
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
            FairyGuiTemplateHomeTextBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeNavigationRequests.Add(request);
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
            FairyGuiTemplateLanguageSwitchBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
            FairyGuiTemplateGuideContentBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideContentRequests.Add(request);
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideBackNavigationRequests.Add(request);
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Bound());
        }
    }

    private sealed record LoadedRuntimeResource(string ResourceKey);
}
