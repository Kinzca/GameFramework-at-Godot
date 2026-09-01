using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class FairyGuiUiFormDefaultFlowIntegrationTests
{
    public static void DefaultFlowSelectsFairyGuiUiFormRouteAndKeepsFallbackSelectable()
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var runtime = CreateRuntime(
            host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true),
            out var sceneAdapter,
            out var resourceAdapter);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        var inputFrame = runtime.UpdateInputFrame(1);
        TestAssert.True(inputFrame?.Succeeded == true, inputFrame?.Message ?? "Selected input updater was unavailable.");

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, procedure.CurrentProcedureId);
        TestAssert.Equal(2, sceneAdapter.Requests.Count);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, sceneAdapter.Requests[0].SceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, sceneAdapter.Requests[1].SceneKey);
        TestAssert.True(
            resourceAdapter.Requests.Any(request => request.ResourceKey == DefaultStartupSettingsKeys.DefaultLoadingUiKey),
            "Default Flow should still be able to open the generated default Loading UI key as a FairyGUI alias.");
        TestAssert.True(
            !resourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkLoadingBinding.UiKey),
            "EnterMain UIForm routing must reuse the completed startup Loading stage instead of loading a second Loading UIForm.");
        TestAssert.True(
            resourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkHomeBinding.UiKey),
            "UIForm route should load Home through GF-RESOURCE.");
        TestAssert.True(
            resourceAdapter.Requests.Any(request => request.ResourceKey == FrameworkGuideBinding.UiKey),
            "UIForm route should load Guide through GF-RESOURCE.");
        TestAssert.Equal(
            1,
            resourceAdapter.Requests.Count(request => request.ResourceKey == ProjectDefaultAudioCatalog.UiReadyResourceKey));
        TestAssert.Equal(3, host.LoadingRequests.Count);
        TestAssert.Equal("0%", host.LoadingRequests[0].Status.PercentText);
        TestAssert.Equal("65%", host.LoadingRequests[1].Status.PercentText);
        TestAssert.Equal("100%", host.LoadingRequests[2].Status.PercentText);
        TestAssert.Equal(2, host.HomeNavigationRequests.Count);
        TestAssert.Equal(1, host.GuideContentRequests.Count);
        TestAssert.Equal(1, host.GuideBackNavigationRequests.Count);
        TestAssert.True(
            host.OpenRequests.Any(request => request.UiKey == FrameworkHomeBinding.UiKey),
            "Home should open through the UIForm adapter.");
        TestAssert.True(
            host.OpenRequests.Any(request => request.UiKey == FrameworkGuideBinding.UiKey),
            "Guide should open through the UIForm adapter.");
        TestAssert.True(
            host.CloseRequests.Any(handle => handle.UiKey == FrameworkGuideBinding.UiKey),
            "Automated UIForm walkthrough should close Guide before returning Home.");

        var completed = diagnostics.Recent().Last(record => record.Code == DefaultFlowUiFormRouteController.RouteCompletedCode);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", completed.Context["visual_path"]);
        TestAssert.Equal("NONE", completed.Context["fallback_decision"]);
        TestAssert.True(!completed.BlocksBoot, "FairyGUI UIForm route completion must not block Core boot.");
        var capabilityOperations = runtime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.ToList();
        var uiReady = capabilityOperations.Last(operation => operation.Capability == "UI" && operation.Operation == "open_home_route");
        var audioReady = capabilityOperations.Last(operation => operation.Capability == "Audio" && operation.Operation == "play_ui");
        var inputReady = capabilityOperations.Last(operation => operation.Capability == "Input" && operation.Operation == "update_frame");
        TestAssert.True(uiReady.Succeeded, uiReady.Message);
        TestAssert.True(audioReady.Succeeded, audioReady.Message);
        TestAssert.True(inputReady.Succeeded, inputReady.Message);
        TestAssert.True(capabilityOperations.IndexOf(uiReady) < capabilityOperations.IndexOf(audioReady), "UI-ready audio must be requested only after the Home route completes.");

        var audioOperationsBeforeReentry = capabilityOperations.Count(operation =>
            operation.Capability == "Audio" && operation.Operation == "play_ui");
        TestAssert.Equal(1, audioOperationsBeforeReentry);
        var homeOpensBeforeReentry = host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey);
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(
            audioOperationsBeforeReentry,
            runtime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.Count(operation =>
                operation.Capability == "Audio" && operation.Operation == "play_ui"));
        TestAssert.Equal(homeOpensBeforeReentry, host.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey));

        var nativeFallback = new FallbackUiService();
        nativeFallback
            .InitializeAsync(new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var fallbackOpen = nativeFallback
            .OpenAsync(DefaultStartupSettingsKeys.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackOpen.Status);
    }

    public static void ConfigProfileAndRuntimeOptionSelectRouteWithoutMutatingCoreCatalog()
    {
        var fromConfig = new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FromStartupConfig);
        var runtimeOverride = new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm);
        var nativeSettings = DefaultStartupSettings.CreateDefault();
        var fairySettings = new DefaultStartupSettings(
            nativeSettings.MainSceneKey,
            nativeSettings.LoadingSceneKey,
            nativeSettings.LoadingUiKey,
            nativeSettings.LocaleKey,
            DefaultFlowUiFormRouteOptions.FairyGuiAdapterProfile,
            nativeSettings.StartupProcedureId,
            nativeSettings.UseLoadingScene);

        TestAssert.True(!fromConfig.ShouldRun(nativeSettings), "Config mode should keep Godot-native fallback for adapter.local.");
        TestAssert.True(fromConfig.ShouldRun(fairySettings), "Config mode should select FairyGUI UIForm for the FairyGUI adapter profile.");
        TestAssert.True(runtimeOverride.ShouldRun(nativeSettings), "Runtime override should select FairyGUI UIForm even when config remains adapter.local.");

        var coreCatalog = ResourceCatalog.CreateDefault();
        TestAssert.True(!coreCatalog.TryGet(FrameworkLoadingBinding.UiKey, out _), "Core default catalog must not own optional FairyGUI UIForm package keys.");
        var projectDefaultCatalog = FairyGuiUiFormResourceCatalog.CreateDefaultCatalog();
        TestAssert.True(projectDefaultCatalog.TryGet(FrameworkLoadingBinding.UiKey, out var loading), "ProjectDefault catalog should add FairyGUI Loading package key.");
        TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, loading!.ExpectedType);
        TestAssert.True(projectDefaultCatalog.TryGet(DefaultStartupSettingsKeys.DefaultLoadingUiKey, out var nativeLoading), "ProjectDefault default catalog should keep the Godot-native Loading UI fallback.");
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, nativeLoading!.ExpectedType);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", nativeLoading.Path);

        var routeCatalog = FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog();
        TestAssert.True(routeCatalog.TryGet(DefaultStartupSettingsKeys.DefaultLoadingUiKey, out var alias), "Explicit UIForm route catalog should add the generated default Loading alias.");
        TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, alias!.ExpectedType);
    }

    public static void UiReadyAudioRunsOnlyAfterCompletedHomeRoute()
    {
        var completedHost = new RecordingIntegratedFairyGuiHost();
        var completedRuntime = CreateRuntime(
            completedHost,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm),
            out _,
            out var completedResources);
        completedRuntime.BootAsync().GetAwaiter().GetResult();
        completedRuntime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(
            1,
            completedRuntime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.Count(operation =>
                operation.Capability == "Audio" && operation.Operation == "play_ui"));
        completedRuntime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(
            1,
            completedRuntime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.Count(operation =>
                operation.Capability == "Audio" && operation.Operation == "play_ui"));
        TestAssert.Equal(
            1,
            completedResources.Requests.Count(request => request.ResourceKey == ProjectDefaultAudioCatalog.UiReadyResourceKey));
        TestAssert.Equal(1, completedHost.OpenRequests.Count(request => request.UiKey == FrameworkHomeBinding.UiKey));

        var degradedHost = new RecordingIntegratedFairyGuiHost();
        degradedHost.NextOpenResults[FrameworkHomeBinding.UiKey] = FairyGuiUiFormSurfaceResult.MissingPackage(FrameworkHomeBinding.PackageName);
        var degradedRuntime = CreateRuntime(
            degradedHost,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm),
            out _,
            out var degradedResources);
        degradedRuntime.BootAsync().GetAwaiter().GetResult();
        degradedRuntime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(
            0,
            degradedResources.Requests.Count(request => request.ResourceKey == ProjectDefaultAudioCatalog.UiReadyResourceKey));
        TestAssert.Equal(
            0,
            degradedRuntime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.Count(operation =>
                operation.Capability == "Audio" && operation.Operation == "play_ui"));
        TestAssert.True(
            degradedRuntime.GetService<IProjectDefaultCapabilityOperationStore>().Recent.Any(operation =>
                operation.Capability == "UI" &&
                operation.Operation == "open_home_route" &&
                !operation.Succeeded),
            "A degraded Home route must be recorded without an Audio operation.");
    }

    public static void FailureScenariosProduceActionableFallbackDiagnostics()
    {
        AssertFailureScenario(
            "missing-plugin",
            host =>
            {
                host.NextOpenResults[FrameworkLoadingBinding.UiKey] = FairyGuiUiFormSurfaceResult.PluginUnavailable();
            },
            "gf.ui.fairygui.plugin_missing",
            "Loading");
        AssertFailureScenario(
            "disabled-plugin",
            host =>
            {
                host.NextOpenResults[FrameworkLoadingBinding.UiKey] = FairyGuiUiFormSurfaceResult.Failed(
                    "gf.ui.fairygui.plugin_disabled",
                    "FairyGUI plugin is present but disabled in Godot editor state.");
            },
            "gf.ui.fairygui.plugin_disabled",
            "Loading");
        AssertFailureScenario(
            "missing-package",
            host =>
            {
                host.NextOpenResults[FrameworkHomeBinding.UiKey] = FairyGuiUiFormSurfaceResult.MissingPackage(FrameworkHomeBinding.PackageName);
            },
            "gf.ui.fairygui.package_missing",
            "Home");
        AssertFailureScenario(
            "missing-binding",
            host =>
            {
                host.HomeNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
                    FrameworkHomeBinding.LearnButtonName,
                    FrameworkGuideBinding.UiKey);
            },
            "gf.ui.fairygui.uiform.navigation_target_missing",
            "Home");
        AssertFailureScenario(
            "runtime-open-failure",
            host =>
            {
                host.NextOpenResults[FrameworkGuideBinding.UiKey] = FairyGuiUiFormSurfaceResult.Failed(
                    "gf.ui.fairygui.host_open_failed.test",
                    "Test host rejected Guide open.");
            },
            "gf.ui.fairygui.host_open_failed.test",
            "Guide");
    }

    public static void CoreOnlyBootAndGodotNativeDefaultFlowRemainPassing()
    {
        var coreOnly = new FrameworkRootRuntime();
        coreOnly.BootAsync().GetAwaiter().GetResult();

        var coreProcedure = coreOnly.GetService<IProcedureService>();
        TestAssert.Equal(FrameworkBootState.Booted, coreOnly.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, coreProcedure.CurrentProcedureId);
        TestAssert.True(
            coreOnly.GetService<IDiagnosticsService>().Recent().Any(record => record.Code == "gf.procedure.default_start_absent" && !record.BlocksBoot),
            "Core-only boot should keep missing Project Default as a non-blocking diagnostic.");

        var nativeRuntime = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions:
            [
                new DefaultFlowStartupExtension(
                    new DefaultLoadingUiObservabilityOptions(),
                    new NoOpLoadingVisibilityDelay())
            ],
            configService: new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot()))),
            resourceLoadAdapter: new RecordingResourceLoadAdapter(),
            sceneTransitionAdapter: new RecordingSceneTransitionAdapter(),
            uiService: new FallbackUiService());

        nativeRuntime.BootAsync().GetAwaiter().GetResult();
        nativeRuntime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, nativeRuntime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, nativeRuntime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.True(
            nativeRuntime.GetService<IDiagnosticsService>().Recent().Any(record => record.Code == DefaultFlowStartupExtension.CompositionNotReadyCode),
            "Core fallback must keep the Project Default route non-Ready without blocking Core boot.");

        var fallbackResourceAdapter = new RecordingResourceLoadAdapter();
        var fallbackHost = new RecordingLoadingUiSurfaceHost();
        var fallbackAdapter = CreateInitializedGodotLoadingAdapter(
            fallbackHost,
            fallbackResourceAdapter,
            FairyGuiUiFormResourceCatalog.CreateDefaultCatalog());
        var opened = fallbackAdapter
            .OpenAsync(DefaultStartupSettingsKeys.DefaultLoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(opened.Succeeded, opened.Message);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, fallbackResourceAdapter.Requests.Last().ExpectedType);
        TestAssert.True(fallbackHost.OpenResources.Single() is LoadedRuntimeResource, "Fallback-safe catalog must not feed FairyGUI bytes into the Godot-native Loading host.");
    }

    public static void ProductionHostAndDefaultFlowSourcesStayInProjectDefaultBoundary()
    {
        var root = TestRepository.FindRepositoryRoot();
        var hostSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/GodotFairyGuiUiFormSurfaceHost.cs");
        var routeSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiUiFormDefaultFlowIntegration.cs");
        var defaultFlowSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs");
        var coreRuntimeSource = string.Join(
            "\n",
            Directory.GetFiles(Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime"), "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));

        TestAssert.True(hostSource.Contains("IFairyGuiUiFormSurfaceHost", StringComparison.Ordinal), "Production host should expose the UIForm surface host contract.");
        TestAssert.True(hostSource.Contains("IFairyGuiTemplateUiFormBindingHost", StringComparison.Ordinal), "Production host should expose generated binding callbacks.");
        TestAssert.True(hostSource.Contains("request.PackageResourcePath", StringComparison.Ordinal), "Production host should consume the GF-RESOURCE catalog path supplied by the UIForm adapter.");
        TestAssert.True(!hostSource.Contains("FairyGuiUiFormResourceCatalog.PackageBytesPath(request.PackageName)", StringComparison.Ordinal), "Production host must not recompute package paths from package names after GF-RESOURCE load.");
        TestAssert.True(routeSource.Contains("DefaultFlowUiFormRouteOptions", StringComparison.Ordinal), "Default Flow UIForm selection should be explicit and testable.");
        TestAssert.True(defaultFlowSource.Contains("DefaultFlowUiFormRouteController?", StringComparison.Ordinal), "Default Flow should accept an optional UIForm route controller.");
        TestAssert.True(!coreRuntimeSource.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime must not import ProjectDefault.");
        TestAssert.True(!coreRuntimeSource.Contains("FairyGUI", StringComparison.Ordinal), "Core runtime must not import FairyGUI runtime symbols.");
        TestAssert.True(!ResourceCatalog.CreateDefault().TryGet(FrameworkGuideBinding.UiKey, out _), "Core default resource catalog should stay FairyGUI-free.");
    }

    public static void DefaultGodotDiscoverySelectsUiFormRouteAndExcludesLegacyWalkthrough()
    {
        var extensions = FrameworkStartupExtensionDiscovery
            .Discover([typeof(DefaultFlowStartupExtension).Assembly])
            .Select(extension => extension.ExtensionId)
            .ToArray();
        var defaultFlowSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs");
        var legacySource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/FairyGuiRuntimeWalkthroughStartupExtension.cs");
        var nativeLoadingSource = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultLoadingUiGodotRuntimeAdapterConfigurator.cs");

        TestAssert.True(
            extensions.Contains(DefaultFlowProcedureRegistrar.ExtensionId),
            "Default Flow startup extension should remain discoverable for real Godot Autoload boot.");
        TestAssert.True(
            !extensions.Contains("gf-project-default-fairygui-runtime-walkthrough"),
            "Legacy FairyGUI walkthrough extension must not be auto-discovered after UIForm stack route becomes the default runtime path.");
        TestAssert.True(
            !extensions.Contains("gf-default-loading-ui-godot-adapter"),
            "Native Loading UI configurator must not override the default FairyGUI UIForm adapter in real Godot discovery.");

        TestAssert.True(defaultFlowSource.Contains("IFrameworkGodotRuntimeAdapterConfigurator", StringComparison.Ordinal), "Default Flow should own Godot runtime adapter configuration.");
        TestAssert.True(defaultFlowSource.Contains("GodotFairyGuiUiFormSurfaceHost", StringComparison.Ordinal), "Default Flow should configure the production UIForm surface host.");
        TestAssert.True(defaultFlowSource.Contains("FairyGuiUiFormAdapter", StringComparison.Ordinal), "Default Flow should configure the UIForm adapter as IUiService.");
        TestAssert.True(defaultFlowSource.Contains("FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog()", StringComparison.Ordinal), "Default Flow should install the UIForm route resource catalog.");
        TestAssert.True(defaultFlowSource.Contains("DefaultFlowUiFormRouteMode.FairyGuiUiForm", StringComparison.Ordinal), "Default Flow should select the UIForm route by default in Godot runtime.");
        TestAssert.True(defaultFlowSource.Contains("IsUiFormAutoWalkthroughRequested()", StringComparison.Ordinal), "Default runtime should keep automated Home/Guide traversal behind an explicit probe switch.");
        TestAssert.True(defaultFlowSource.Contains("--gf-uiform-auto-walkthrough", StringComparison.Ordinal), "Default runtime should expose a stable UIForm automation argument for Godot walkthrough probes.");
        TestAssert.True(defaultFlowSource.Contains("GF_UIFORM_ROUTE:", StringComparison.Ordinal), "Default runtime should print a route probe line for manual verification.");
        TestAssert.True(legacySource.Contains("CreateForLegacyWalkthrough()", StringComparison.Ordinal), "Legacy walkthrough should remain available only through explicit factory use.");
        TestAssert.True(nativeLoadingSource.Contains("CreateForNativeLoadingUi()", StringComparison.Ordinal), "Native Loading UI configurator should remain available only through explicit factory use.");
    }

    private static void AssertFailureScenario(
        string scenario,
        Action<RecordingIntegratedFairyGuiHost> configure,
        string expectedFailureCode,
        string expectedFailureStage)
    {
        var host = new RecordingIntegratedFairyGuiHost();
        configure(host);
        var context = CreateInitializedContext(host, out _);
        var controller = new DefaultFlowUiFormRouteController(
            host,
            new DefaultFlowUiFormRouteOptions(DefaultFlowUiFormRouteMode.FairyGuiUiForm, runAutomatedNavigation: true),
            uiThreadDispatcher: new ImmediateDefaultUiThreadDispatcher());

        var result = controller
            .RunAsync(context, DefaultStartupSettings.CreateDefault(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(DefaultFlowUiFormRouteStatus.Degraded, result.Status);
        TestAssert.Equal(expectedFailureCode, result.FirstFailureCode);
        TestAssert.Equal(expectedFailureStage, result.FirstFailureStage);
        TestAssert.True(result.FallbackDecision.Contains("GODOT_NATIVE_FALLBACK", StringComparison.Ordinal), "Failure should keep an explicit fallback decision for " + scenario);
        var degraded = context.Services.Get<IDiagnosticsService>().Recent().Last(record => record.Code == DefaultFlowUiFormRouteController.RouteDegradedCode);
        TestAssert.Equal(expectedFailureCode, degraded.Context["first_failure_code"]);
        TestAssert.Equal(expectedFailureStage, degraded.Context["stage"]);
        TestAssert.True(!degraded.BlocksBoot, "Failure scenario must not block Core boot: " + scenario);
        TestAssert.True(degraded.Actions.Count > 0, "Failure scenario should include remediation: " + scenario);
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
        var resourceService = new ResourceService(
            ProjectDefaultAudioCatalog.AddTo(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog()),
            resourceAdapter);
        var routeController = new DefaultFlowUiFormRouteController(
            host,
            options,
            uiThreadDispatcher: new ImmediateDefaultUiThreadDispatcher());

        var runtime = new FrameworkRootRuntime(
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
        runtime.ConfigureInputFrameResultObserver(result =>
        {
            if (runtime.Context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var store))
            {
                store.Record(ProjectDefaultCapabilityOperationResult.FromInputFrame(result));
            }
        });
        return runtime;
    }

    private static IFrameworkContext CreateInitializedContext(
        RecordingIntegratedFairyGuiHost host,
        out FairyGuiUiFormAdapter adapter)
    {
        var diagnostics = new DiagnosticsService();
        var services = new ServiceRegistry();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        adapter = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            host,
            CreateSequentialGuidFactory());

        services.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IResourceService>(resourceService, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(adapter, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));

        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return context;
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
        public string AdapterName => "test.fairygui_uiform_default_flow.resource";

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
        public string AdapterName => "test.fairygui_uiform_default_flow.scene";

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

    private static GodotLoadingUiAdapter CreateInitializedGodotLoadingAdapter(
        RecordingLoadingUiSurfaceHost host,
        RecordingResourceLoadAdapter resourceAdapter,
        ResourceCatalog catalog)
    {
        var diagnostics = new DiagnosticsService();
        var eventBus = new EventBus();
        var resourceService = new ResourceService(catalog, resourceAdapter);
        var adapter = new GodotLoadingUiAdapter(host, instanceIdFactory: CreateSequentialGuidFactory());
        var services = new ServiceRegistry();
        services.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IEventBus>(eventBus, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IResourceService>(resourceService, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(adapter, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        services.InitializeAsync(new FrameworkContext(services, diagnostics), CancellationToken.None).GetAwaiter().GetResult();
        return adapter;
    }

    private sealed class RecordingLoadingUiSurfaceHost : IGodotLoadingUiSurfaceHost
    {
        public string HostName => "test.fairygui_uiform_default_flow.native_loading";

        public int ActiveConnectionCount => OpenResources.Count;

        public List<object> OpenResources { get; } = [];

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(
            UiHandle handle,
            object loadedResource,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (loadedResource is byte[])
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.InvalidResource(
                    "Godot-native Loading host received package bytes instead of a Loading Control resource."));
            }

            OpenResources.Add(loadedResource);
            return Task.FromResult(GodotLoadingUiSurfaceResult.Opened());
        }

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(
            UiHandle handle,
            GodotLoadingUiStatusSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(GodotLoadingUiSurfaceResult.Bound());
        }

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenResources.Clear();
            return Task.FromResult(GodotLoadingUiSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenResources.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingIntegratedFairyGuiHost :
        IFairyGuiUiFormSurfaceHost,
        IFairyGuiTemplateUiFormBindingHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.fairygui_uiform_default_flow.host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public Dictionary<string, FairyGuiUiFormSurfaceResult> NextOpenResults { get; } = new(StringComparer.Ordinal);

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
            var result = NextOpenResults.GetValueOrDefault(request.UiKey) ?? FairyGuiUiFormSurfaceResult.Opened();
            if (result.Succeeded)
            {
                _openInstanceIds.Add(request.Handle.InstanceId);
            }

            return Task.FromResult(result);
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
