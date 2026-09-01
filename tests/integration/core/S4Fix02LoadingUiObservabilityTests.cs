using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class S4Fix02LoadingUiObservabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-loading-ui-observability.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-002-loading-ui-observability-and-minimum-visible-duration.md";

    public static void ObservabilityPolicyValidatesMinimumVisibleDurationBoundaries()
    {
        var defaults = new DefaultLoadingUiObservabilityOptions();

        TestAssert.Equal(TimeSpan.FromMilliseconds(750), defaults.MinimumVisibleDuration);
        TestAssert.True(
            defaults.MinimumVisibleDuration <= DefaultLoadingUiObservabilityOptions.DefaultMaximumVisibleDuration,
            "Default Loading UI visibility duration must stay within the default startup budget.");
        TestAssert.True(!defaults.IsAcceptedRiskDisabled, "Default policy should require actual visible duration.");
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new DefaultLoadingUiObservabilityOptions(TimeSpan.FromMilliseconds(-1)));
        TestAssert.Throws<ArgumentException>(() => new DefaultLoadingUiObservabilityOptions(TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new DefaultLoadingUiObservabilityOptions(TimeSpan.FromMilliseconds(1001)));

        var disabled = new DefaultLoadingUiObservabilityOptions(TimeSpan.Zero, acceptedRiskReason: "manual runner unavailable");
        var extended = new DefaultLoadingUiObservabilityOptions(
            TimeSpan.FromMilliseconds(1001),
            extendedDurationReason: "project-specific capture window");

        TestAssert.True(disabled.IsAcceptedRiskDisabled, "Zero duration should be explicit accepted risk.");
        TestAssert.Equal("manual runner unavailable", disabled.AcceptedRiskReason);
        TestAssert.Equal(TimeSpan.FromMilliseconds(1001), extended.MinimumVisibleDuration);
        TestAssert.Equal("project-specific capture window", extended.ExtendedDurationReason);
    }

    public static void RuntimeDriverOpensBindsDelaysAndClosesLoadingUiThroughService()
    {
        var delay = new RecordingLoadingVisibilityDelay();
        var host = new RecordingLoadingUiSurfaceHost();
        var uiService = new GodotLoadingUiAdapter(host, instanceIdFactory: CreateSequentialGuidFactory());
        var runtime = CreateRuntime(
            new DefaultFlowStartupExtension(
                new DefaultLoadingUiObservabilityOptions(),
                delay,
                runtimeComposition: ProjectDefaultCompositionTestFactory.Create(uiService)),
            uiService,
            out var resourceAdapter,
            out var sceneAdapter);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, procedure.CurrentProcedureId);
        TestAssert.Equal(1, host.OpenRequests.Count);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingUiKey, host.OpenRequests[0].UiKey);
        TestAssert.True(host.BoundSnapshots.Any(snapshot => snapshot.Phase == DefaultLoadingStatusPhase.SceneLoading), "Driver should bind SceneLoading status before MainMenu handoff.");
        TestAssert.Equal(1, delay.Requests.Count);
        TestAssert.Equal(DefaultLoadingUiObservabilityOptions.DefaultMinimumVisibleDuration, delay.Requests[0]);
        TestAssert.Equal(1, host.CloseRequests.Count);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.True(
            resourceAdapter.Requests.Any(request => request.ResourceKey == DefaultStartupSettingsKeys.DefaultLoadingUiKey),
            "Loading UI should be loaded through GF-RESOURCE by key.");
        var sceneKeys = sceneAdapter.Requests.Select(request => request.SceneKey).ToArray();
        TestAssert.Equal(2, sceneKeys.Length);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, sceneKeys[0]);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, sceneKeys[1]);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == DefaultFlowStartupExtension.MinimumVisibleDurationAppliedCode),
            "Driver should emit evidence-friendly diagnostics for applied minimum visibility.");
    }

    public static void RuntimeDriverKeepsDefaultFlowMovingWhenConcreteUiAdapterIsUnavailable()
    {
        var delay = new RecordingLoadingVisibilityDelay();
        var runtime = CreateRuntime(
            new DefaultFlowStartupExtension(new DefaultLoadingUiObservabilityOptions(), delay),
            uiService: null,
            out _,
            out var sceneAdapter);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        var diagnostics = runtime.GetService<IDiagnosticsService>();
        var procedure = runtime.GetService<IProcedureService>();

        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(0, delay.Requests.Count);
        var sceneKeys = sceneAdapter.Requests.Select(request => request.SceneKey).ToArray();
        TestAssert.Equal(0, sceneKeys.Length);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == DefaultFlowStartupExtension.CompositionNotReadyCode),
            "Missing concrete UI adapter should keep the default path non-Ready without blocking Core boot.");
        TestAssert.True(
            diagnostics.Recent().Where(record => record.Code == DefaultFlowStartupExtension.CompositionNotReadyCode).All(record => !record.BlocksBoot),
            "Project Default composition gaps must not block Core boot.");
    }

    public static void RuntimeDriverClosesLoadingUiWhenLoadingSceneRequestFails()
    {
        var delay = new RecordingLoadingVisibilityDelay();
        var host = new RecordingLoadingUiSurfaceHost();
        var uiService = new GodotLoadingUiAdapter(host, instanceIdFactory: CreateSequentialGuidFactory());
        var runtime = CreateRuntime(
            new DefaultFlowStartupExtension(
                new DefaultLoadingUiObservabilityOptions(),
                delay,
                runtimeComposition: ProjectDefaultCompositionTestFactory.Create(uiService)),
            uiService,
            out _,
            out var sceneAdapter,
            failedSceneKey: DefaultStartupSettingsKeys.DefaultLoadingSceneKey);

        runtime.BootAsync().GetAwaiter().GetResult();

        TestAssert.Throws<InvalidOperationException>(() => runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        TestAssert.Equal(1, host.OpenRequests.Count);
        TestAssert.Equal(1, host.CloseRequests.Count);
        TestAssert.Equal(0, host.ActiveConnectionCount);
        TestAssert.Equal(0, delay.Requests.Count);

        var sceneKeys = sceneAdapter.Requests.Select(request => request.SceneKey).ToArray();
        TestAssert.Equal(1, sceneKeys.Length);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, sceneKeys[0]);
    }

    public static void GodotRootUsesExtensionConfiguratorWithoutImportingProjectDefault()
    {
        var rootSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs");
        var interfaceSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/IFrameworkGodotRuntimeAdapterConfigurator.cs");
        var configuratorSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultLoadingUiGodotRuntimeAdapterConfigurator.cs");

        TestAssert.True(rootSource.Contains("IFrameworkGodotRuntimeAdapterConfigurator", StringComparison.Ordinal), "GameFrameworkRoot should invoke generic Godot adapter configurators.");
        TestAssert.True(!rootSource.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core root must not import Project Default implementation namespace.");
        TestAssert.True(!rootSource.Contains("GodotLoadingUiAdapter", StringComparison.Ordinal), "Core root must not instantiate Project Default UI adapter directly.");
        TestAssert.True(interfaceSource.Contains("ConfigureGodotRuntimeAdapters", StringComparison.Ordinal), "Core configurator contract should expose one adapter configuration hook.");
        TestAssert.True(configuratorSource.Contains("GodotLoadingUiAdapter", StringComparison.Ordinal), "Project Default configurator should own the concrete UI adapter.");
        TestAssert.True(configuratorSource.Contains("GodotLoadingUiControlHost", StringComparison.Ordinal), "Project Default configurator should own the concrete Godot Control host.");
    }

    public static void EvidenceSeparatesLoadingVisibilityFromMainMenuReachability()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "| Loading visibility | PASS |", "Evidence should mark Loading visibility separately.");
        RequireContains(evidence, "| MainMenu reachability | PASS |", "Evidence should mark MainMenu reachability separately.");
        RequireContains(evidence, "| Screenshot capture | UNAVAILABLE |", "Evidence should not claim screenshot proof when unavailable.");
        RequireContains(evidence, "| Minimum visible duration | PASS | `750ms`", "Evidence should record the minimum visible duration.");
        RequireContains(evidence, "| Core-only boot | PASS |", "Evidence should preserve the Core-only boot boundary.");
        RequireContains(evidence, "MainMenu PASS does not imply Loading visibility PASS", "Evidence should reject false substitution.");
        RequireContains(evidence, "S4Fix02LoadingUiObservabilityTests.cs", "Evidence should cite the targeted integration test.");
        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, "750ms", "Story should retain the numeric default duration.");
        RequireContains(story, "1000ms", "Story should retain the startup budget.");
    }

    private static FrameworkRootRuntime CreateRuntime(
        DefaultFlowStartupExtension extension,
        IUiService? uiService,
        out RecordingResourceLoadAdapter resourceAdapter,
        out RecordingSceneTransitionAdapter sceneAdapter,
        string? failedSceneKey = null)
    {
        resourceAdapter = new RecordingResourceLoadAdapter();
        sceneAdapter = new RecordingSceneTransitionAdapter(failedSceneKey);
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: [extension],
            configService: new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot()))),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog(), resourceAdapter),
            resourceLoadAdapter: resourceAdapter,
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()),
            sceneTransitionAdapter: sceneAdapter,
            uiService: uiService);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("cccccccc-cccc-cccc-cccc-" + text);
        };
    }

    private sealed class RecordingLoadingVisibilityDelay : IDefaultLoadingVisibilityDelay
    {
        public List<TimeSpan> Requests { get; } = [];

        public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(duration);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.s4_fix_02.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(ResourceLoadAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new LoadedRuntimeResource(request.ResourceKey)));
        }
    }

    private sealed class RecordingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        private readonly string? _failedSceneKey;

        public RecordingSceneTransitionAdapter(string? failedSceneKey = null)
        {
            _failedSceneKey = failedSceneKey;
        }

        public string AdapterName => "test.s4_fix_02.scene";

        public List<SceneTransitionAdapterRequest> Requests { get; } = [];

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            if (string.Equals(request.SceneKey, _failedSceneKey, StringComparison.Ordinal))
            {
                return Task.FromResult(SceneTransitionAdapterResult.Failed(
                    request.SceneKey,
                    "test.s4_fix_02.scene_failed",
                    "S4-FIX-02 forced scene failure."));
            }

            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "S4-FIX-02 observed default flow scene request.",
                transitionClaimed: false));
        }
    }

    private sealed class RecordingLoadingUiSurfaceHost : IGodotLoadingUiSurfaceHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.s4_fix_02.loading_ui";

        public int ActiveConnectionCount => _openInstanceIds.Count;

        public List<UiHandle> OpenRequests { get; } = [];

        public List<GodotLoadingUiStatusSnapshot> BoundSnapshots { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(
            UiHandle handle,
            object loadedResource,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = loadedResource;
            OpenRequests.Add(handle);
            _openInstanceIds.Add(handle.InstanceId);
            return Task.FromResult(GodotLoadingUiSurfaceResult.Opened());
        }

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(
            UiHandle handle,
            GodotLoadingUiStatusSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openInstanceIds.Contains(handle.InstanceId))
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
            }

            BoundSnapshots.Add(snapshot);
            return Task.FromResult(GodotLoadingUiSurfaceResult.Bound());
        }

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            if (!_openInstanceIds.Remove(handle.InstanceId))
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
            }

            return Task.FromResult(GodotLoadingUiSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openInstanceIds.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed record LoadedRuntimeResource(string ResourceKey);
}
