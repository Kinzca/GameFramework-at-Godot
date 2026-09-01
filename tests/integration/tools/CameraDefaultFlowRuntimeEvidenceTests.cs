using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class CameraDefaultFlowRuntimeEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-camera-default-flow-runtime.md";
    private const string StoryRelativePath =
        "ccgs-data/production/epics/gf-camera-contract-default-phantom-adapter/story-005-default-flow-fairygui-camera-runtime-smoke-and-handoff.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-camera-contract-default-phantom-adapter/EPIC.md";

    public static void FallbackCameraDoesNotBlockFairyGuiDefaultFlowRoute()
    {
        var smoke = RunFallbackRuntimeSmoke();
        var report = DefaultFlowCameraRuntimeEvidenceBuilder.Create(new DefaultFlowCameraRuntimeEvidenceInput(
            smoke.UiFormRoute,
            smoke.CameraFallbackStatus,
            smoke.CameraActivation,
            PhantomCameraAdapterGate.Evaluate(PhantomCameraAdapterGateInput.CurrentInstalledButDeferred()),
            DefaultFlowCameraVisualObservationStatus.NotRun,
            HeadlessRuntime: true,
            ["gf.camera.default_flow.walkthrough:" + string.Join(">", smoke.UiFormRoute.VisualPath)]));

        TestAssert.Equal(FrameworkBootState.Booted, smoke.BootStateBeforeShutdown);
        TestAssert.Equal(DefaultFlowUiFormRouteStatus.Completed, smoke.UiFormRoute.Status);
        TestAssert.True(smoke.ResourceRequests.Contains(DefaultStartupSettingsKeys.DefaultLoadingUiKey, StringComparer.Ordinal), "Default Flow should request the configured Loading UI key through IResourceService.");
        TestAssert.True(smoke.ResourceRequests.Contains(FrameworkHomeBinding.UiKey, StringComparer.Ordinal), "Default Flow UIForm route should request the generated Home package resource.");
        TestAssert.True(smoke.ResourceRequests.Contains(FrameworkGuideBinding.UiKey, StringComparer.Ordinal), "Default Flow UIForm route should request the generated Guide package resource.");
        TestAssert.True(smoke.SceneRequests.Count > 0, "Default Flow runtime should request scene transitions before UIForm route evidence is extracted.");
        TestAssert.True(smoke.LoadingBindingCount > 0, "Runtime smoke should bind Loading UI through the route controller.");
        TestAssert.True(smoke.HomeNavigationBindingCount > 0, "Runtime smoke should bind Home navigation through the route controller.");
        TestAssert.True(smoke.GuideBackNavigationBindingCount > 0, "Runtime smoke should bind Guide back navigation through the route controller.");
        TestAssert.Equal(DefaultFlowCameraRuntimePath.Fallback, report.ActiveCameraPath);
        TestAssert.Equal(DefaultFlowCameraVisualObservationStatus.NotVisibleInHeadless, report.VisualObservationStatus);
        TestAssert.Equal(DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork, report.Handoff);
        TestAssert.True(report.DefaultFlowUsable, "Fallback camera must not block the FairyGUI default flow route.");
        TestAssert.True(!report.CoreBootBlocked, "Camera fallback smoke must not become a Core boot blocker.");
        TestAssert.True(report.VisualPath.SequenceEqual(["Loading", "Home", "Guide", "Home"], StringComparer.Ordinal), "Visual path should preserve the validated UIForm route.");
        RequireDiagnostic(report, "gf.camera.default_flow.activation:FallbackUnavailable:gf.camera.adapter.unavailable");
        RequireDiagnostic(report, "gf.camera.phantom.first_failure:RuntimeApiVerification");
        RequireDiagnostic(report, "gf.camera.phantom.deferred_to:GodotNative");
    }

    public static void ConcreteCameraPathCanBeReportedWithoutCoreOrUiFormContractDrift()
    {
        var report = DefaultFlowCameraRuntimeEvidenceBuilder.Create(new DefaultFlowCameraRuntimeEvidenceInput(
            CompletedUiFormRoute(),
            CameraFallbackStatus.ConcreteAdapter,
            CameraCommandResult.Applied("camera.default.main", targetKey: null, CameraPose.Origin, TimeSpan.FromMilliseconds(1)),
            PhantomCameraAdapterGate.Evaluate(PhantomCameraAdapterGateInput.CurrentInstalledButDeferred()),
            DefaultFlowCameraVisualObservationStatus.Observed,
            HeadlessRuntime: false,
            ["gf.camera.default_flow.adapter:GodotNative"]));
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var uiFormFlowSource = File.ReadAllText(Path.Combine(
            root,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "FairyGuiTemplateUiFormFlow.cs"));

        TestAssert.Equal(DefaultFlowCameraRuntimePath.GodotNative, report.ActiveCameraPath);
        TestAssert.Equal(DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork, report.Handoff);
        TestAssert.True(report.CameraDiagnostics.Contains("gf.camera.default_flow.activation:Applied", StringComparer.Ordinal), "Successful concrete activation should be visible in diagnostics.");
        TestAssert.True(uiFormFlowSource.Contains("FairyGuiUiFormDescriptor", StringComparison.Ordinal), "UIForm flow should remain descriptor/binding-facing.");
        RejectContains(uiFormFlowSource, "PhantomCamera", "UIForm route must not depend on Phantom Camera directly.");

        foreach (var file in Directory.EnumerateFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var source = File.ReadAllText(file);
            RejectContains(source, "DefaultFlowCameraRuntimeEvidence", "Core must not reference Project Default smoke evidence: " + Path.GetFileName(file));
            RejectContains(source, "PhantomCamera", "Core must not reference Phantom Camera: " + Path.GetFileName(file));
        }
    }

    public static void PhantomCandidateWithoutVisualObservationDoesNotBecomeReady()
    {
        var readyGate = PhantomCameraAdapterGate.Evaluate(new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: true,
            EditorPluginEnabled: true,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: true,
            NodeDiscoveryVerified: true,
            SceneBindingVerified: true,
            AdapterImplementationPresent: true,
            RequestedSelection: PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true));
        var report = DefaultFlowCameraRuntimeEvidenceBuilder.Create(new DefaultFlowCameraRuntimeEvidenceInput(
            CompletedUiFormRoute(),
            CameraFallbackStatus.Unknown,
            CameraCommandResult.Applied("camera.default.main", targetKey: null, CameraPose.Origin, TimeSpan.Zero),
            readyGate,
            DefaultFlowCameraVisualObservationStatus.NotRun,
            HeadlessRuntime: true,
            []));

        TestAssert.True(readyGate.CanSelectPhantom, "The regression setup should model a runtime-ready Phantom candidate.");
        TestAssert.Equal(DefaultFlowCameraRuntimePath.PhantomCandidate, report.ActiveCameraPath);
        TestAssert.Equal(DefaultFlowCameraVisualObservationStatus.NotVisibleInHeadless, report.VisualObservationStatus);
        TestAssert.Equal(DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork, report.Handoff);
        TestAssert.True(
            !string.Equals(report.HandoffMessage, "GF-CAMERA is ready for the current scoped camera path.", StringComparison.Ordinal),
            "Headless-only Phantom candidate evidence must not claim ReadyForCurrentScope without visual runtime proof.");
    }

    public static void PhantomCandidateHandoffRemainsDeferredUntilRuntimeAdapterIsProven()
    {
        var deferredGate = PhantomCameraAdapterGate.Evaluate(PhantomCameraAdapterGateInput.CurrentInstalledButDeferred());
        var report = DefaultFlowCameraRuntimeEvidenceBuilder.Create(new DefaultFlowCameraRuntimeEvidenceInput(
            CompletedUiFormRoute(),
            CameraFallbackStatus.ConcreteAdapter,
            CameraCommandResult.Applied("camera.default.main", targetKey: null, CameraPose.Origin, TimeSpan.Zero),
            deferredGate,
            DefaultFlowCameraVisualObservationStatus.Observed,
            HeadlessRuntime: false,
            []));

        TestAssert.Equal(PhantomCameraAdapterSelection.PhantomCandidate, deferredGate.RequestedSelection);
        TestAssert.Equal(PhantomCameraAdapterSelection.GodotNative, deferredGate.EffectiveSelection);
        TestAssert.Equal(PhantomCameraGateFailurePoint.RuntimeApiVerification, deferredGate.FirstFailurePoint);
        TestAssert.Equal(DefaultFlowCameraRuntimePath.GodotNative, report.ActiveCameraPath);
        TestAssert.Equal(DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork, report.Handoff);
        TestAssert.True(report.HandoffMessage.Contains("production adapter work", StringComparison.Ordinal), "Handoff should keep Phantom production work explicit.");
    }

    public static void EvidenceRecordsRuntimeMatrixDiagnosticsAndManualBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `GF_CAMERA_STORY_005_DEFAULT_FLOW_CAMERA_RUNTIME_SMOKE_READY`", "Evidence should record Story 005 result marker.");
        RequireContains(evidence, "Target UI path: `Loading -> Home -> Guide -> Home`.", "Evidence should name the target UI path.");
        RequireContains(evidence, "| Fallback camera + FairyGUI UIForm route | PASS |", "Evidence should record fallback camera route as PASS.");
        RequireContains(evidence, "| Godot-native camera adapter selected path | PASS |", "Evidence should record Godot-native path as PASS for current scope.");
        RequireContains(evidence, "| Phantom Camera candidate | DEFERRED |", "Evidence should keep Phantom candidate deferred.");
        RequireContains(evidence, "| Camera visual behavior in headless runtime | NOT VISIBLE IN HEADLESS |", "Headless should not be marked visual PASS.");
        RequireContains(evidence, "| Manual editor visual camera behavior | DEFERRED |", "Evidence should separate manual visual camera behavior.");
        RequireContains(evidence, "`gf.camera.default_flow.activation:FallbackUnavailable:gf.camera.adapter.unavailable`", "Evidence should include fallback activation diagnostic.");
        RequireContains(evidence, "`gf.camera.default_flow.activation:Applied`", "Evidence should include concrete activation diagnostic.");
        RequireContains(evidence, "`gf.camera.phantom.first_failure:RuntimeApiVerification`", "Evidence should include Phantom first blocker.");
        RequireContains(evidence, "Handoff decision: `NEEDS_PHANTOM_ADAPTER_WORK`.", "Evidence should record GF-CAMERA handoff.");
        RejectContains(evidence, "| Phantom Camera candidate | PASS |", "Evidence must not claim Phantom runtime pass.");
        RejectContains(evidence, "| Camera visual behavior in headless runtime | PASS |", "Evidence must not claim headless visual pass.");
    }

    public static void StoryAndEpicReferenceDefaultFlowCameraRuntimeEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, EvidenceRelativePath, "Story should cite camera default flow evidence.");
        RequireContains(story, "tests/integration/tools/CameraDefaultFlowRuntimeEvidenceTests.cs", "Story should cite the runtime evidence tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created after implementation.");
        RequireContains(story, "Current implementation result: `GF_CAMERA_STORY_005_DEFAULT_FLOW_CAMERA_RUNTIME_SMOKE_READY`", "Story should record the current result marker.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-default-flow-fairygui-camera-runtime-smoke-and-handoff.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
        RequireContains(epic, "gf-camera-default-flow-runtime.md", "Epic should cite Story 005 runtime evidence.");
    }

    private static DefaultFlowUiFormRouteResult CompletedUiFormRoute()
    {
        return new DefaultFlowUiFormRouteResult(
            DefaultFlowUiFormRouteStatus.Completed,
            "fairygui-uiform",
            "FairyGUI UIForm route completed.",
            ["Loading", "Home", "Guide", "Home"],
            "NONE");
    }

    private static DefaultFlowFallbackCameraRuntimeSmoke RunFallbackRuntimeSmoke()
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var runtime = CreateRuntime(
            host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true),
            out var sceneAdapter,
            out var resourceAdapter);
        try
        {
            runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
            runtime.RunPostBootRuntimeDriversAsync(CancellationToken.None).GetAwaiter().GetResult();
            var camera = runtime.GetService<ICameraService>();
            var activation = camera
                .ActivateAsync("camera.default.main", null, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            var route = ExtractCompletedRoute(runtime.GetService<IDiagnosticsService>());
            return new DefaultFlowFallbackCameraRuntimeSmoke(
                route,
                camera.FallbackStatus,
                activation,
                Array.AsReadOnly(resourceAdapter.Requests.Select(request => request.ResourceKey).ToArray()),
                Array.AsReadOnly(sceneAdapter.Requests.Select(request => request.SceneKey).ToArray()),
                host.LoadingRequests.Count,
                host.HomeNavigationRequests.Count,
                host.GuideBackNavigationRequests.Count,
                runtime.BootState);
        }
        finally
        {
            if (runtime.BootState == FrameworkBootState.Booted)
            {
                runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
        }
    }

    private static FrameworkRootRuntime CreateRuntime(
        RecordingIntegratedFairyGuiHost host,
        DefaultFlowUiFormRouteOptions options,
        out RecordingSceneTransitionAdapter sceneAdapter,
        out RecordingResourceLoadAdapter resourceAdapter)
    {
        resourceAdapter = new RecordingResourceLoadAdapter();
        sceneAdapter = new RecordingSceneTransitionAdapter();
        var registry = FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors());
        var uiService = new FairyGuiUiFormAdapter(registry, host, CreateSequentialGuidFactory());
        var resourceService = new ResourceService(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        var routeController = new DefaultFlowUiFormRouteController(
            host,
            options,
            uiThreadDispatcher: new ImmediateDefaultUiThreadDispatcher());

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
            uiService: uiService);
    }

    private static DefaultFlowUiFormRouteResult ExtractCompletedRoute(IDiagnosticsService diagnostics)
    {
        var completed = diagnostics
            .Recent()
            .LastOrDefault(record => record.Code == DefaultFlowUiFormRouteController.RouteCompletedCode);
        TestAssert.True(completed is not null, "Default Flow runtime smoke should emit completed UIForm route diagnostics.");
        var context = completed!.Context;
        var visualPath = context["visual_path"].Split(
            " -> ",
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new DefaultFlowUiFormRouteResult(
            DefaultFlowUiFormRouteStatus.Completed,
            context["route"],
            completed.Message,
            visualPath,
            context["fallback_decision"]);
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

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message + " Unexpected: " + unexpected);
    }

    private static void RequireDiagnostic(DefaultFlowCameraRuntimeEvidenceReport report, string diagnostic)
    {
        TestAssert.True(report.CameraDiagnostics.Contains(diagnostic, StringComparer.Ordinal), "Expected camera diagnostic: " + diagnostic);
    }

    private sealed record DefaultFlowFallbackCameraRuntimeSmoke(
        DefaultFlowUiFormRouteResult UiFormRoute,
        CameraFallbackStatus CameraFallbackStatus,
        CameraCommandResult CameraActivation,
        IReadOnlyList<string> ResourceRequests,
        IReadOnlyList<string> SceneRequests,
        int LoadingBindingCount,
        int HomeNavigationBindingCount,
        int GuideBackNavigationBindingCount,
        FrameworkBootState BootStateBeforeShutdown);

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
        public string AdapterName => "test.camera_default_flow.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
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
        public string AdapterName => "test.camera_default_flow.scene";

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

    private sealed record LoadedRuntimeResource(string ResourceKey);

    private sealed class RecordingIntegratedFairyGuiHost :
        IFairyGuiUiFormSurfaceHost,
        IFairyGuiTemplateUiFormBindingHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.camera_default_flow.fairygui_host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public List<FairyGuiUiFormSurfaceRequest> OpenRequests { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public List<FairyGuiTemplateLoadingBindingRequest> LoadingRequests { get; } = [];

        public List<FairyGuiTemplateHomeTextBindingRequest> HomeTextRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> HomeNavigationRequests { get; } = [];

        public List<FairyGuiTemplateLanguageSwitchBindingRequest> HomeLanguageSwitchRequests { get; } = [];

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
            HomeTextRequests.Add(request);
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
            HomeLanguageSwitchRequests.Add(request);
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
}
