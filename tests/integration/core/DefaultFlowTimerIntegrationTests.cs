using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class DefaultFlowTimerIntegrationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-timer-default-flow-uiform.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-timer-scheduler-contract-runtime-tick-service/story-005-default-flow-uiform-timer-integration-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-timer-scheduler-contract-runtime-tick-service/EPIC.md";

    public static void DefaultFlowRouteGuideBackButtonSchedulesThroughTimerService()
    {
        var fixture = CreateFixture();
        var controller = new DefaultFlowUiFormRouteController(
            fixture.Host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: false),
            fixture.Probes.Add,
            new ImmediateDefaultUiThreadDispatcher());

        var route = controller
            .RunAsync(fixture.Context, DefaultStartupSettings.CreateDefault(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var toGuide = fixture.Host.HomeNavigationRequests.Single()
            .NavigateAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var guideCloseCountBeforeBack = fixture.Host.CloseRequests.Count(handle => handle.UiKey == FrameworkGuideBinding.UiKey);
        var homeOpenCountBeforeBack = fixture.Host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey);
        var backScheduled = fixture.Host.GuideBackNavigationRequests.Single()
            .NavigateAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var beforeDue = Tick(
            fixture.Timer,
            FrameworkClock.RealtimeUnscaled,
            DefaultFlowUiFormTimerIntegration.DefaultGuideBackDelay - TimeSpan.FromMilliseconds(1));

        TestAssert.True(route.Succeeded, route.Message);
        TestAssert.Equal("Loading -> Home", string.Join(" -> ", route.VisualPath));
        TestAssert.True(toGuide.Succeeded, toGuide.Message);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, toGuide.TargetUiKey);
        TestAssert.True(backScheduled.Succeeded, backScheduled.Message);
        TestAssert.True(
            backScheduled.Message.Contains("GF-TIMER", StringComparison.Ordinal),
            "Guide back generated callback should report GF-TIMER scheduling.");
        TestAssert.Equal(1, beforeDue.ActiveTimerCount);
        TestAssert.Equal(0, beforeDue.DispatchCount);
        TestAssert.Equal(
            guideCloseCountBeforeBack,
            fixture.Host.CloseRequests.Count(handle => handle.UiKey == FrameworkGuideBinding.UiKey));
        TestAssert.Equal(
            homeOpenCountBeforeBack,
            fixture.Host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey));

        var due = Tick(fixture.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(1));

        TestAssert.Equal(1, due.DispatchCount);
        TestAssert.True(
            fixture.Host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey) > homeOpenCountBeforeBack,
            "Home should reopen through the existing UIForm route after GF-TIMER dispatch.");
        TestAssert.True(
            fixture.Host.CloseRequests.Count(handle => handle.UiKey == FrameworkGuideBinding.UiKey) > guideCloseCountBeforeBack,
            "Guide should close through the existing UIForm route after GF-TIMER dispatch.");
        TestAssert.True(
            fixture.Timer.ActiveTimers.All(timer => timer.OwnerId != DefaultFlowUiFormTimerIntegration.GuideBackOwnerId),
            "One-shot Guide back timer should be removed after dispatch.");
        AssertDiagnostic(fixture.Diagnostics, "gf.default_flow.uiform.timer.guide_back_scheduled");
        AssertDiagnostic(fixture.Diagnostics, "gf.default_flow.uiform.timer.guide_back_dispatched");
        TestAssert.True(
            fixture.Probes.Any(line => line.Contains("GF_TIMER_UIFORM:event=guide_back_scheduled", StringComparison.Ordinal)),
            "Runtime probe output should expose the timer-backed UIForm schedule event.");
    }

    public static void GuideBackOwnerCancellationPreventsStaleNavigation()
    {
        var fixture = CreateFixture(useTimerBackCallback: false);
        var integration = CreateDirectIntegration(fixture);
        var cancelledEvents = new List<TimerOwnerCancelledEvent>();
        fixture.Events.Subscribe<TimerOwnerCancelledEvent>(new object(), cancelledEvents.Add);

        var loading = integration.OpenLoadingAsync(
                new FairyGuiTemplateLoadingStatus(100, "Ready"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var home = integration.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();
        var guide = integration.NavigateHomeToGuideAsync(CancellationToken.None).GetAwaiter().GetResult();
        var schedule = fixture.TimerIntegration.ScheduleGuideBackNavigation(
            TimeSpan.FromSeconds(1),
            integration.NavigateGuideToHomeAsync,
            CancellationToken.None);
        var cancel = fixture.TimerIntegration.CancelGuideBackNavigation("guide-closed-before-delay");
        var tick = Tick(fixture.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));

        TestAssert.True(loading.Succeeded, loading.Message);
        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.True(guide.Succeeded, guide.Message);
        TestAssert.Equal(TimerScheduleStatus.Scheduled, schedule.Status);
        TestAssert.Equal(TimerCommandStatus.Applied, cancel.Status);
        TestAssert.Equal(1, cancelledEvents.Count);
        TestAssert.Equal(DefaultFlowUiFormTimerIntegration.GuideBackOwnerId, cancelledEvents[0].OwnerId);
        TestAssert.Equal(1, cancelledEvents[0].CancelledCount);
        TestAssert.Equal(0, tick.DispatchCount);
        TestAssert.True(
            integration.Router.ActiveScreen?.RouteId == FairyGuiUiFormTemplateStackIntegration.GuideRouteId,
            "Cancelled owner timer must not mutate the active Guide route.");
        TestAssert.True(
            fixture.UiService.IsOpen(FrameworkGuideBinding.UiKey),
            "Guide should remain open after pending back navigation is cancelled.");
        TestAssert.True(
            fixture.TimerIntegration.LastGuideBackNavigationResult is null,
            "Cancelled owner timer should not produce a stale navigation result.");
        TestAssert.Equal(0, fixture.TimerIntegration.Snapshot.ActiveGuideBackTimerCount);
        AssertDiagnostic(fixture.Diagnostics, "gf.default_flow.uiform.timer.guide_back_cancelled");
    }

    public static void GuideCloseEventCancelsPendingGuideBackTimer()
    {
        var fixture = CreateFixture();
        var controller = new DefaultFlowUiFormRouteController(
            fixture.Host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: false),
            fixture.Probes.Add,
            new ImmediateDefaultUiThreadDispatcher());
        var cancelledEvents = new List<TimerOwnerCancelledEvent>();
        fixture.Events.Subscribe<TimerOwnerCancelledEvent>(new object(), cancelledEvents.Add);

        var route = controller
            .RunAsync(fixture.Context, DefaultStartupSettings.CreateDefault(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var toGuide = fixture.Host.HomeNavigationRequests.Single()
            .NavigateAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var homeOpenCountBeforeBack = fixture.Host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey);
        var backScheduled = fixture.Host.GuideBackNavigationRequests.Single()
            .NavigateAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var closedGuide = fixture.UiService
            .CloseByKeyAsync(
                FrameworkGuideBinding.UiKey,
                new UiCloseOptions(immediate: true, reason: "test-guide-closed-before-delay"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var tick = Tick(fixture.Timer, FrameworkClock.RealtimeUnscaled, DefaultFlowUiFormTimerIntegration.DefaultGuideBackDelay);

        TestAssert.True(route.Succeeded, route.Message);
        TestAssert.True(toGuide.Succeeded, toGuide.Message);
        TestAssert.True(backScheduled.Succeeded, backScheduled.Message);
        TestAssert.True(closedGuide.Succeeded, closedGuide.Message);
        TestAssert.Equal(0, tick.DispatchCount);
        TestAssert.Equal(
            homeOpenCountBeforeBack,
            fixture.Host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey));
        TestAssert.True(
            !fixture.UiService.IsOpen(FrameworkGuideBinding.UiKey),
            "Guide should remain closed after its pending back timer is cancelled by UiClosedEvent.");
        TestAssert.Equal(1, cancelledEvents.Count);
        TestAssert.Equal(DefaultFlowUiFormTimerIntegration.GuideBackOwnerId, cancelledEvents[0].OwnerId);
        TestAssert.Equal(1, cancelledEvents[0].CancelledCount);
        AssertDiagnostic(fixture.Diagnostics, "gf.default_flow.uiform.timer.guide_back_cancelled");
    }

    public static void FallbackTimerUnavailableDegradesWithoutOpeningHome()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var context = new FrameworkContext(registry, diagnostics);
        var fallback = new FallbackTimerService();
        fallback.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        var integration = new DefaultFlowUiFormTimerIntegration(fallback, diagnostics);
        var navigateCount = 0;

        var result = integration
            .ScheduleGuideBackNavigationAsCallbackAsync(
                _ =>
                {
                    navigateCount++;
                    return Task.FromResult(new FairyGuiTemplateUiFormNavigationResult(
                        FairyGuiTemplateUiFormNavigationStatus.Completed,
                        FrameworkGuideBinding.UiKey,
                        FrameworkHomeBinding.UiKey,
                        errorCode: null,
                        "Unexpected navigation."));
                },
                TimeSpan.FromMilliseconds(1),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(FairyGuiTemplateUiFormNavigationStatus.OpenFailed, result.Status);
        TestAssert.Equal("gf.timer.scheduler.unavailable", result.ErrorCode);
        TestAssert.Equal(0, navigateCount);
        AssertDiagnostic(diagnostics, "gf.timer.scheduler.unavailable");
        AssertDiagnostic(diagnostics, "gf.default_flow.uiform.timer.guide_back_schedule_failed");
    }

    public static void IntegrationSourcesUseGfTimerContractsOnly()
    {
        var timerIntegrationSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowUiFormTimerIntegration.cs");
        var defaultFlowSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormDefaultFlowIntegration.cs");
        var stackSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormTemplateStackIntegration.cs");
        var templateFlowSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiTemplateUiFormFlow.cs");
        var rootRuntimeSource = ReadRepositoryFile("src/GameFramework.Runtime.Core/Runtime/FrameworkRootRuntime.cs");
        var rootSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs");

        RequireContains(timerIntegrationSource, "ITimerService", "Timer integration should consume the Core timer contract.");
        RequireContains(timerIntegrationSource, "ScheduleOnce", "Timer integration should schedule through ITimerService.");
        RequireContains(timerIntegrationSource, "CancelOwner", "Timer integration should clean up through owner cancellation.");
        RequireContains(timerIntegrationSource, "FrameworkClock.RealtimeUnscaled", "UI delay protection should use realtime unscaled clock.");
        RequireContains(timerIntegrationSource, "ObserveGuideUiClosed", "Timer integration should observe Guide UIForm close lifecycle.");
        RequireContains(timerIntegrationSource, "UiClosedEvent", "Timer integration should clean up when Guide UIForm closes.");
        RequireContains(defaultFlowSource, "DefaultFlowUiFormTimerIntegration", "Default Flow UIForm route should wire the timer integration.");
        RequireContains(defaultFlowSource, "ITimerService", "Default Flow should resolve the Core timer contract.");
        RequireContains(defaultFlowSource, "ObserveGuideUiClosed", "Default Flow should wire UI close cleanup into the timer integration.");
        RequireContains(stackSource, "guideBackNavigationOverride ?? NavigateGuideToHomeAsync", "Stack integration should keep immediate fallback when no timer callback is supplied.");

        foreach (var source in new[] { timerIntegrationSource, defaultFlowSource, stackSource, templateFlowSource })
        {
            foreach (var token in new[] { "Task.Delay", "CreateTimer", "SceneTreeTimer", "new Timer(", "System.Threading.Timer", "System.Timers", "_Process", "_PhysicsProcess" })
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    "Default Flow/UIForm scheduling must not bypass GF-TIMER with token: " + token);
            }
        }

        TestAssert.True(!rootRuntimeSource.Contains("DefaultFlowUiFormTimerIntegration", StringComparison.Ordinal), "Core runtime must not depend on Project Default timer integration.");
        TestAssert.True(!rootSource.Contains("DefaultFlowUiFormTimerIntegration", StringComparison.Ordinal), "GameFrameworkRoot must not depend on Project Default timer integration.");
    }

    public static void EvidenceDocumentsTimerUiFormCoverage()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "GF_TIMER_DEFAULT_FLOW_UIFORM_STORY_005_READY", "Evidence should include Story 005 marker.");
        RequireContains(evidence, "DefaultFlowTimerIntegrationTests", "Evidence should name the automated test file.");
        RequireContains(evidence, "Pure C# automated: PASS", "Evidence should record pure C# coverage.");
        RequireContains(evidence, "Godot headless: NOT RUN", "Evidence should keep headless coverage honest.");
        RequireContains(evidence, "Editor/manual visual timing: NOT RUN", "Evidence should not claim visual timing without manual observation.");
        RequireContains(evidence, "Guide back-button delay protection", "Evidence should identify the selected integration path.");
        RequireContains(evidence, "UiClosedEvent", "Evidence should record close lifecycle cleanup coverage.");
        RequireContains(evidence, DefaultFlowUiFormTimerIntegration.GuideBackOwnerId, "Evidence should record owner cleanup scope.");
        RequireContains(story, "tests/integration/core/DefaultFlowTimerIntegrationTests.cs", "Story should cite the required test file.");
        RequireContains(epic, "005 | [Default Flow UIForm Timer Integration Evidence]", "Epic should list Story 005.");
    }

    private static RuntimeFixture CreateFixture(bool useTimerBackCallback = true)
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var diagnostics = new DiagnosticsService();
        var events = new EventBus();
        var timer = new TimerService();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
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
        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        var probes = new List<string>();
        var timerIntegration = new DefaultFlowUiFormTimerIntegration(timer, diagnostics, probes.Add);
        return new RuntimeFixture(
            host,
            diagnostics,
            events,
            timer,
            timerIntegration,
            resourceAdapter,
            resourceService,
            uiService,
            services,
            context,
            probes,
            useTimerBackCallback);
    }

    private static FairyGuiUiFormTemplateStackIntegration CreateDirectIntegration(RuntimeFixture fixture)
    {
        FairyGuiUiFormTemplateStackIntegration? integration = null;
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? guideBackOverride = fixture.UseTimerBackCallback
            ? cancellationToken =>
            {
                if (integration is null)
                {
                    throw new InvalidOperationException("Test integration was not created.");
                }

                return fixture.TimerIntegration.ScheduleGuideBackNavigationAsCallbackAsync(
                    integration.NavigateGuideToHomeAsync,
                    DefaultFlowUiFormTimerIntegration.DefaultGuideBackDelay,
                    cancellationToken);
            }
            : null;

        integration = FairyGuiUiFormTemplateStackIntegration.CreateDefault(
            fixture.UiService,
            fixture.Host,
            fixture.ResourceService,
            fixture.Diagnostics,
            CreateSequentialGuidFactory(),
            fixture.Probes.Add,
            guideBackNavigationOverride: guideBackOverride);
        return integration;
    }

    private static TimerTickResult Tick(TimerService timer, FrameworkClock clock, TimeSpan delta)
    {
        return timer.TickAsync(clock, delta, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("dddddddd-dddd-dddd-dddd-" + text);
        };
    }

    private static void AssertDiagnostic(IDiagnosticsService diagnostics, string code)
    {
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == code),
            "Expected diagnostic code: " + code);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message);
    }

    private sealed record RuntimeFixture(
        RecordingIntegratedFairyGuiHost Host,
        DiagnosticsService Diagnostics,
        EventBus Events,
        TimerService Timer,
        DefaultFlowUiFormTimerIntegration TimerIntegration,
        RecordingResourceLoadAdapter ResourceAdapter,
        ResourceService ResourceService,
        FairyGuiUiFormAdapter UiService,
        ServiceRegistry Services,
        IFrameworkContext Context,
        List<string> Probes,
        bool UseTimerBackCallback);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.default_flow_timer.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new byte[] { 1, 2, 3, 4 }));
        }
    }

    private sealed class RecordingIntegratedFairyGuiHost :
        IFairyGuiUiFormSurfaceHost,
        IFairyGuiTemplateUiFormBindingHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.default_flow_timer.host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public FairyGuiTemplateUiFormBindingResult LoadingResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeTextResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeLanguageSwitchResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideContentResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideBackNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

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
            return Task.FromResult(LoadingResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
            FairyGuiTemplateHomeTextBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeTextRequests.Add(request);
            return Task.FromResult(HomeTextResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeNavigationRequests.Add(request);
            return Task.FromResult(HomeNavigationResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
            FairyGuiTemplateLanguageSwitchBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeLanguageSwitchRequests.Add(request);
            return Task.FromResult(HomeLanguageSwitchResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
            FairyGuiTemplateGuideContentBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideContentRequests.Add(request);
            return Task.FromResult(GuideContentResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideBackNavigationRequests.Add(request);
            return Task.FromResult(GuideBackNavigationResult);
        }
    }
}
