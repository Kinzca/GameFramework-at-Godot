using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class FairyGuiUiFormTemplateStackIntegrationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/fairygui-uiform-runtime-stack-and-navigation/story-004-loading-home-guide-stack-integration-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/fairygui-uiform-runtime-stack-and-navigation/EPIC.md";

    public static void LoadingHomeGuideFlowUsesStackRouterAndGeneratedBindings()
    {
        var fixture = CreateFixture();

        var result = fixture.Integration
            .RunAsync(runAutomatedNavigation: true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", string.Join(" -> ", result.VisualPath));
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, fixture.Integration.Router.BackStack.Count);
        TestAssert.Equal(1, fixture.Integration.Stack.Entries.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, fixture.Integration.Stack.Top!.UiKey);
        TestAssert.Equal(FairyGuiUiFormLayerRole.Screen, fixture.Integration.Stack.Top.LayerRole);
        TestAssert.Equal(
            fixture.UiService.OpenHandles.Single(handle => handle.UiKey == FrameworkHomeBinding.UiKey),
            fixture.Integration.Stack.Top.Handle);
        TestAssert.Equal(fixture.Integration.Stack.Top.Handle, fixture.Integration.Router.ActiveScreen.Handle);

        TestAssert.Equal(2, fixture.Host.LoadingRequests.Count);
        TestAssert.Equal(FrameworkLoadingBinding.ProgressBarName, fixture.Host.LoadingRequests[0].ProgressBarMemberName);
        TestAssert.Equal(FrameworkLoadingBinding.PercentTextName, fixture.Host.LoadingRequests[0].PercentTextMemberName);
        TestAssert.Equal("0%", fixture.Host.LoadingRequests[0].Status.PercentText);
        TestAssert.Equal("100%", fixture.Host.LoadingRequests[1].Status.PercentText);
        TestAssert.Equal(2, fixture.Host.HomeNavigationRequests.Count);
        TestAssert.Equal(FrameworkHomeBinding.LearnButtonName, fixture.Host.HomeNavigationRequests[0].ButtonMemberName);
        TestAssert.Equal(1, fixture.Host.GuideContentRequests.Count);
        TestAssert.Equal(1, fixture.Host.GuideBackNavigationRequests.Count);
        TestAssert.Equal(FrameworkGuideBinding.BackButtonName, fixture.Host.GuideBackNavigationRequests[0].ButtonMemberName);

        TestAssert.True(
            fixture.ResourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkLoadingBinding.UiKey),
            "Loading package should load through GF-RESOURCE.");
        TestAssert.True(
            fixture.ResourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkHomeBinding.UiKey),
            "Home package should load through GF-RESOURCE.");
        TestAssert.True(
            fixture.ResourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkGuideBinding.UiKey),
            "Guide package should load through GF-RESOURCE.");
        TestAssert.True(
            fixture.Host.CloseRequests.Any(handle => handle.UiKey == FrameworkLoadingBinding.UiKey),
            "Loading should be closed by the integration when Home becomes active.");
        TestAssert.True(
            fixture.Host.CloseRequests.Any(handle => handle.UiKey == FrameworkGuideBinding.UiKey),
            "Guide should be closed before returning Home.");
    }

    public static void GeneratedCallbacksRouteThroughScreenRouterAndBackStack()
    {
        var fixture = CreateFixture();

        var loading = fixture.Integration
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(25, "Loading"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var home = fixture.Integration.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(loading.Succeeded, loading.Message);
        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);

        var toGuide = fixture.Host.HomeNavigationRequests.Single().NavigateAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(toGuide.Succeeded, toGuide.Message);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.GuideRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(1, fixture.Integration.Router.BackStack.Count);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.BackStack[0].RouteId);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, fixture.Integration.Stack.Top!.UiKey);

        var backHome = fixture.Host.GuideBackNavigationRequests.Single().NavigateAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(backHome.Succeeded, backHome.Message);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, fixture.Integration.Router.BackStack.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, fixture.Integration.Stack.Top!.UiKey);
        TestAssert.Equal(2, fixture.Host.HomeNavigationRequests.Count);
    }

    public static void HomeBindingFailureDoesNotCommitRouteAndKeepsLoadingState()
    {
        var fixture = CreateFixture();
        var loading = fixture.Integration
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(50, "Loading"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        fixture.Host.HomeNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
            FrameworkHomeBinding.LearnButtonName,
            FrameworkGuideBinding.UiKey);

        var home = fixture.Integration.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(loading.Succeeded, loading.Message);
        TestAssert.Equal(FairyGuiTemplateUiFormBindingStatus.MissingNavigationTarget, home.Status);
        TestAssert.True(fixture.Integration.Router.ActiveScreen is null, "Home route should not commit when generated binding fails.");
        TestAssert.Equal(1, fixture.Integration.Stack.Entries.Count);
        TestAssert.Equal(FrameworkLoadingBinding.UiKey, fixture.Integration.Stack.Top!.UiKey);
        TestAssert.True(fixture.UiService.IsOpen(FrameworkLoadingBinding.UiKey), "Loading should remain open after Home binding failure.");
        TestAssert.True(!fixture.UiService.IsOpen(FrameworkHomeBinding.UiKey), "Half-open Home should be rolled back after binding failure.");
        TestAssert.True(
            fixture.Host.CloseRequests.Any(handle => handle.UiKey == FrameworkHomeBinding.UiKey),
            "Home binding failure should close the real Home surface handle.");
    }

    public static void GuideBindingFailurePreservesHomeRouteStackAndSurface()
    {
        var fixture = CreateFixture();
        fixture.Integration
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(100, "Ready"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var home = fixture.Integration.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();
        fixture.Host.GuideBackNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
            FrameworkGuideBinding.BackButtonName,
            FrameworkHomeBinding.UiKey);

        var guide = fixture.Integration.NavigateHomeToGuideAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.Equal(FairyGuiTemplateUiFormNavigationStatus.BindingFailed, guide.Status);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, fixture.Integration.Router.BackStack.Count);
        TestAssert.Equal(1, fixture.Integration.Stack.Entries.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, fixture.Integration.Stack.Top!.UiKey);
        TestAssert.Equal(
            fixture.UiService.OpenHandles.Single(handle => handle.UiKey == FrameworkHomeBinding.UiKey),
            fixture.Integration.Stack.Top.Handle);
        TestAssert.True(fixture.UiService.IsOpen(FrameworkHomeBinding.UiKey), "Home should remain usable after Guide binding failure.");
        TestAssert.True(!fixture.UiService.IsOpen(FrameworkGuideBinding.UiKey), "Failed Guide should be rolled back.");
        TestAssert.Equal(1, fixture.Host.HomeNavigationRequests.Count);
    }

    public static void MissingGuideResourceStopsBeforeOpeningGuideAndReportsFirstFailure()
    {
        var fixture = CreateFixture(CreateCatalogWithout(FrameworkGuideBinding.UiKey));

        var result = fixture.Integration
            .RunAsync(runAutomatedNavigation: true, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegrationStatus.GuideFailed, result.Status);
        TestAssert.Equal("Guide", result.FirstFailureStage);
        TestAssert.Equal("gf.ui.fairygui.route.resource_unresolved", result.FirstFailureCode);
        TestAssert.Equal("Loading -> Home", string.Join(" -> ", result.VisualPath));
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.Integration.Router.ActiveScreen!.RouteId);
        TestAssert.True(
            !fixture.Host.OpenRequests.Any(request => request.UiKey == FrameworkGuideBinding.UiKey),
            "Guide should not open if its GF-RESOURCE package key cannot resolve.");
        TestAssert.True(
            fixture.Diagnostics.Recent().Any(record => record.Code == "gf.ui.fairygui.route.resource_unresolved"),
            "Missing Guide resource should emit a route diagnostic.");
    }

    public static void DefaultFlowRouteUsesTemplateStackIntegrationAndKeepsFallbackStages()
    {
        var fixture = CreateFixture();
        var controller = new DefaultFlowUiFormRouteController(
            fixture.Host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true));

        var result = controller
            .RunAsync(fixture.Context, DefaultStartupSettings.CreateDefault(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", string.Join(" -> ", result.VisualPath));

        var failingFixture = CreateFixture();
        failingFixture.Host.HomeNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
            FrameworkHomeBinding.LearnButtonName,
            FrameworkGuideBinding.UiKey);
        var degraded = new DefaultFlowUiFormRouteController(
                failingFixture.Host,
                new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true))
            .RunAsync(failingFixture.Context, DefaultStartupSettings.CreateDefault(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(DefaultFlowUiFormRouteStatus.Degraded, degraded.Status);
        TestAssert.Equal("Home", degraded.FirstFailureStage);
        TestAssert.Equal("gf.ui.fairygui.uiform.navigation_target_missing", degraded.FirstFailureCode);

        var source = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormDefaultFlowIntegration.cs");
        TestAssert.True(
            source.Contains("FairyGuiUiFormTemplateStackIntegration.CreateDefault", StringComparison.Ordinal),
            "Default Flow route should delegate Loading/Home/Guide work to the stack integration.");
        TestAssert.True(
            !source.Contains("new FairyGuiTemplateUiFormFlow", StringComparison.Ordinal),
            "Default Flow route should not use the old one-off template switch path directly.");
    }

    public static void TemplateStackIntegrationPayloadsAndSourcesPreserveBoundaries()
    {
        foreach (var type in PlainTemplateStackIntegrationPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }

            TestAssert.Equal("GameFrameworkAtGodot.ProjectDefault", type.Namespace);
        }

        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));
        var integrationSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormTemplateStackIntegration.cs");
        var templateFlowSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiTemplateUiFormFlow.cs");

        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("UIForm", StringComparison.Ordinal), "Core runtime source must remain UIForm-free.");
        foreach (var token in new[] { "using Godot", "global::FairyGUI", "FairyGUI.", "Godot.Node", "Godot.Control", "PackedScene", "ResourceLoader", "SceneTree", "Variant", "res://" })
        {
            TestAssert.True(
                !integrationSource.Contains(token, StringComparison.Ordinal),
                "Template stack integration should not expose concrete runtime or raw resource path token: " + token);
        }

        TestAssert.True(
            templateFlowSource.Contains("FrameworkHomeBinding.LearnButtonName", StringComparison.Ordinal),
            "Home navigation must stay connected to generated binding constants.");
        TestAssert.True(
            templateFlowSource.Contains("FrameworkGuideBinding.BackButtonName", StringComparison.Ordinal),
            "Guide back navigation must stay connected to generated binding constants.");
        TestAssert.True(
            templateFlowSource.Contains("homeToGuideNavigation", StringComparison.Ordinal) &&
            templateFlowSource.Contains("guideToHomeNavigation", StringComparison.Ordinal),
            "Template flow should expose injectable callbacks so generated bindings route through the stack integration.");
    }

    public static void EvidenceDocumentsTemplateStackIntegrationCoverage()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "FAIRYGUI_UIFORM_RUNTIME_STACK_STORY_004_TEMPLATE_STACK_READY", "Evidence should include Story 004 result marker.");
        RequireContains(evidence, "FairyGuiUiFormTemplateStackIntegrationTests", "Evidence should name the Story 004 test file.");
        RequireContains(evidence, "Loading -> Home -> Guide -> Home", "Evidence should document the integrated route.");
        RequireContains(evidence, "gf.ui.fairygui.route.resource_unresolved", "Evidence should document resource resolution failure.");
        RequireContains(evidence, "Manual/Godot visual walkthrough: PASS via Story 005 user-assisted rerun", "Evidence should record the fresh visual runtime claim.");
        RequireContains(evidence, "Godot headless FairyGUI UIForm visual route: NOT RUN", "Evidence should keep headless visual coverage separate.");
        RequireContains(story, "tests/integration/core/FairyGuiUiFormTemplateStackIntegrationTests.cs", "Story should cite the required test file.");
        RequireContains(epic, "004 | [Loading Home Guide Stack Integration Evidence]", "Epic should list Story 004.");
    }

    private static IntegrationFixture CreateFixture(ResourceCatalog? catalog = null)
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var diagnostics = new DiagnosticsService();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(catalog ?? FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        var uiService = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            host,
            CreateSequentialGuidFactory());
        var services = new ServiceRegistry();
        services.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IResourceService>(resourceService, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(uiService, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        var integration = FairyGuiUiFormTemplateStackIntegration.CreateDefault(
            uiService,
            host,
            resourceService,
            diagnostics,
            CreateSequentialGuidFactory());
        return new IntegrationFixture(host, diagnostics, resourceAdapter, resourceService, uiService, services, context, integration);
    }

    private static ResourceCatalog CreateCatalogWithout(string resourceKey)
    {
        return new ResourceCatalog(
            FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog().Entries
                .Where(entry => !string.Equals(entry.ResourceKey, resourceKey, StringComparison.Ordinal)));
    }

    private static IReadOnlyList<Type> PlainTemplateStackIntegrationPayloadTypes()
    {
        return
        [
            typeof(FairyGuiUiFormTemplateStackIntegration),
            typeof(FairyGuiUiFormTemplateStackIntegrationResult),
            typeof(FairyGuiUiFormTemplateStackIntegrationStatus)
        ];
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in payloadType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static void AssertNoForbiddenRuntimeType(Type owner, Type type)
    {
        foreach (var candidate in FlattenType(type))
        {
            var effectiveType = Nullable.GetUnderlyingType(candidate) ?? candidate;
            TestAssert.True(
                !typeof(Godot.GodotObject).IsAssignableFrom(effectiveType),
                $"{owner.Name} exposes Godot object type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("Godot.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes Godot namespace type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("FairyGUI.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes FairyGUI namespace type {effectiveType.FullName}.");
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        yield return effectiveType;

        if (effectiveType.HasElementType && effectiveType.GetElementType() is { } elementType)
        {
            foreach (var nested in FlattenType(elementType))
            {
                yield return nested;
            }
        }

        if (effectiveType.IsGenericType)
        {
            foreach (var argument in effectiveType.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("eeeeeeee-eeee-eeee-eeee-" + text);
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
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message);
    }

    private sealed record IntegrationFixture(
        RecordingIntegratedFairyGuiHost Host,
        DiagnosticsService Diagnostics,
        RecordingResourceLoadAdapter ResourceAdapter,
        ResourceService ResourceService,
        FairyGuiUiFormAdapter UiService,
        ServiceRegistry Services,
        IFrameworkContext Context,
        FairyGuiUiFormTemplateStackIntegration Integration);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.fairygui_template_stack.resource";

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

        public string HostName => "test.fairygui_template_stack.host";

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
