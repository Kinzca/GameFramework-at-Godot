using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiDefaultFlowWalkthroughModeTests
{
    public static void WalkthroughModeRunsAfterDefaultFlowAndWaitsForHomeButton()
    {
        var host = new RecordingFairyGuiRuntimeHost();
        var uiService = new FairyGuiRuntimeWalkthroughAdapter(
            host,
            FairyGuiRuntimeWalkthroughStartupExtension.CreateDefaultRuntimeDefinitions(),
            CreateSequentialGuidFactory());
        var runtime = CreateRuntime(uiService, out _, out var sceneAdapter);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, procedure.CurrentProcedureId);
        TestAssert.Equal(2, sceneAdapter.Requests.Count);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, sceneAdapter.Requests[0].SceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, sceneAdapter.Requests[1].SceneKey);
        TestAssert.Equal(
            string.Join(",", new[]
            {
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                FairyGuiAdapterProofPath.LoadingUiKey,
                FairyGuiAdapterProofPath.StartUiKey
            }),
            string.Join(",", host.OpenedDefinitions.Select(definition => definition.UiKey)));
        TestAssert.Equal(
            string.Join(",", new[]
            {
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                FairyGuiAdapterProofPath.LoadingUiKey,
                FairyGuiAdapterProofPath.StartUiKey
            }),
            string.Join(",", host.BoundContent.Select(binding => binding.Definition.UiKey)));
        TestAssert.Equal(
            string.Join(",", new[]
            {
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                FairyGuiAdapterProofPath.LoadingUiKey
            }),
            string.Join(",", host.ClosedHandles.Select(handle => handle.UiKey)));
        TestAssert.True(uiService.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home should remain open until the user clicks learnButton.");
        TestAssert.True(!uiService.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide should not open before Home learnButton is clicked.");
        TestAssert.True(!uiService.IsOpen(DefaultStartupSettingsKeys.DefaultLoadingUiKey), "Default Flow Loading alias should be closed before walkthrough inspection.");
        TestAssert.Equal(1, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName, host.BoundPrimaryActions[0].ChildName);
        TestAssert.True(
            diagnostics.Recent().Any(record =>
                record.Code == FairyGuiRuntimeWalkthroughStartupExtension.WalkthroughReadyCode &&
                record.Context["final_ui_key"] == FairyGuiAdapterProofPath.StartUiKey &&
                record.Context["trigger_child_name"] == FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName),
            "Successful walkthrough mode should emit the Home interaction handoff diagnostic.");

        host.TriggerPrimaryAction(host.BoundPrimaryActions[0].Handle, FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName);

        TestAssert.True(uiService.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide should open after clicking Home learnButton.");
        TestAssert.True(!uiService.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home should close after entering Guide.");
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.OpenedDefinitions.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.ClosedHandles.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.BoundContent.Last().Definition.UiKey);
        TestAssert.Equal(2, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.GuideBackButtonName, host.BoundPrimaryActions[1].ChildName);

        host.TriggerPrimaryAction(host.BoundPrimaryActions[1].Handle, FairyGuiRuntimeWalkthroughAdapter.GuideBackButtonName);

        TestAssert.True(uiService.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home should reopen after clicking Guide backBtn.");
        TestAssert.True(!uiService.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide should close after returning Home.");
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.OpenedDefinitions.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.ClosedHandles.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.BoundContent.Last().Definition.UiKey);
        TestAssert.Equal(3, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName, host.BoundPrimaryActions[2].ChildName);
    }

    public static void WalkthroughModeRecordsFirstFailingStageWithoutBlockingDefaultFlow()
    {
        var host = new RecordingFairyGuiRuntimeHost(failingOpenKey: FairyGuiAdapterProofPath.StartUiKey);
        var uiService = new FairyGuiRuntimeWalkthroughAdapter(
            host,
            FairyGuiRuntimeWalkthroughStartupExtension.CreateDefaultRuntimeDefinitions(),
            CreateSequentialGuidFactory());
        var runtime = CreateRuntime(uiService, out _, out _);

        runtime.BootAsync().GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, procedure.CurrentProcedureId);
        TestAssert.True(!uiService.OpenHandles.Any(), "Failed walkthrough should not leave a partially opened FairyGUI surface.");
        var diagnostic = diagnostics.Recent().Last(record => record.Code == FairyGuiRuntimeWalkthroughStartupExtension.WalkthroughFailedCode);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, diagnostic.Context["first_failed_ui_key"]);
        TestAssert.Equal("gf.ui.fairygui.host_open_failed", diagnostic.Context["first_failed_error_code"]);
        TestAssert.True(!diagnostic.BlocksBoot, "FairyGUI walkthrough failure must not roll back Core boot or MainMenu reachability.");
    }

    public static void WalkthroughDefinitionsBridgeGeneratedLoadingKeyToMigratedFairyGuiPackage()
    {
        var definitions = FairyGuiRuntimeWalkthroughStartupExtension.CreateDefaultRuntimeDefinitions();
        var defaultLoading = definitions.Single(definition => definition.UiKey == DefaultStartupSettingsKeys.DefaultLoadingUiKey);
        var fairyLoading = definitions.Single(definition => definition.UiKey == FairyGuiAdapterProofPath.LoadingUiKey);

        TestAssert.Equal(4, definitions.Count);
        TestAssert.Equal(fairyLoading.PackageName, defaultLoading.PackageName);
        TestAssert.Equal(fairyLoading.ComponentName, defaultLoading.ComponentName);
        TestAssert.Equal(fairyLoading.PackageBytesPath, defaultLoading.PackageBytesPath);
        TestAssert.Equal(UiLayer.Loading, defaultLoading.Layer);
    }

    public static void WalkthroughGodotConfiguratorOwnsConcreteAdapterAndKeepsCoreClean()
    {
        var root = TestRepository.FindRepositoryRoot();
        var configuratorSource = File.ReadAllText(Path.Combine(
            root,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "FairyGuiRuntimeWalkthroughStartupExtension.cs"));
        var coreRootSource = File.ReadAllText(Path.Combine(
            root,
            "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs"));

        TestAssert.True(configuratorSource.Contains("GodotFairyGuiRuntimeHost", StringComparison.Ordinal), "ProjectDefault should own the concrete Godot/FairyGUI host.");
        TestAssert.True(configuratorSource.Contains("ConfigureGodotRuntimeAdapters", StringComparison.Ordinal), "Walkthrough mode should use the existing Godot adapter configuration hook.");
        TestAssert.True(!coreRootSource.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core GameFrameworkRoot must remain FairyGUI-free.");
        TestAssert.True(!coreRootSource.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core GameFrameworkRoot must not import ProjectDefault.");
    }

    private static FrameworkRootRuntime CreateRuntime(
        IUiService uiService,
        out RecordingResourceLoadAdapter resourceAdapter,
        out RecordingSceneTransitionAdapter sceneAdapter)
    {
        resourceAdapter = new RecordingResourceLoadAdapter();
        sceneAdapter = new RecordingSceneTransitionAdapter();
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions:
            [
                new DefaultFlowStartupExtension(
                    new DefaultLoadingUiObservabilityOptions(),
                    new NoOpLoadingVisibilityDelay(),
                    runtimeComposition: ProjectDefaultCompositionTestFactory.Create(uiService)),
                FairyGuiRuntimeWalkthroughStartupExtension.CreateForLegacyWalkthrough()
            ],
            configService: new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot()))),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog()),
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()),
            resourceLoadAdapter: resourceAdapter,
            sceneTransitionAdapter: sceneAdapter,
            uiService: uiService);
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
        public string AdapterName => "test.fairygui_default_flow.resource";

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
        public string AdapterName => "test.fairygui_default_flow.scene";

        public List<SceneTransitionAdapterRequest> Requests { get; } = [];

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "FairyGUI Default Flow walkthrough test observed scene request.",
                transitionClaimed: false));
        }
    }

    private sealed class RecordingFairyGuiRuntimeHost : IFairyGuiRuntimeHost, IFairyGuiRuntimeInteractionHost, IFairyGuiRuntimeContentHost
    {
        private readonly string? _failingOpenKey;
        private readonly Dictionary<Guid, FairyGuiRuntimePackageDefinition> _openDefinitionsById = new();
        private readonly Dictionary<(Guid InstanceId, string ChildName), Func<CancellationToken, Task>> _primaryActions = new();

        public RecordingFairyGuiRuntimeHost(string? failingOpenKey = null)
        {
            _failingOpenKey = failingOpenKey;
        }

        public int ActiveSurfaceCount => _openDefinitionsById.Count;

        public List<FairyGuiRuntimePackageDefinition> OpenedDefinitions { get; } = [];

        public List<UiHandle> ClosedHandles { get; } = [];

        public List<(UiHandle Handle, FairyGuiRuntimePackageDefinition Definition)> BoundContent { get; } = [];

        public List<(UiHandle Handle, string ChildName)> BoundPrimaryActions { get; } = [];

        public Task<FairyGuiRuntimeHostResult> OpenAsync(
            FairyGuiRuntimePackageDefinition definition,
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenedDefinitions.Add(definition);
            if (definition.UiKey == _failingOpenKey)
            {
                return Task.FromResult(FairyGuiRuntimeHostResult.Failed(
                    "gf.ui.fairygui.host_open_failed",
                    "Recording host failed the requested FairyGUI Default Flow stage."));
            }

            _openDefinitionsById.Add(handle.InstanceId, definition);
            return Task.FromResult(FairyGuiRuntimeHostResult.Opened());
        }

        public FairyGuiRuntimeContentBindingResult BindContent(
            FairyGuiRuntimePackageDefinition definition,
            UiHandle handle)
        {
            if (!_openDefinitionsById.ContainsKey(handle.InstanceId))
            {
                return FairyGuiRuntimeContentBindingResult.UnknownInstance();
            }

            BoundContent.Add((handle, definition));
            return FairyGuiRuntimeContentBindingResult.Bound();
        }

        public Task<FairyGuiRuntimeHostResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openDefinitionsById.Remove(handle.InstanceId))
            {
                return Task.FromResult(FairyGuiRuntimeHostResult.UnknownInstance());
            }

            ClosedHandles.Add(handle);
            return Task.FromResult(FairyGuiRuntimeHostResult.Closed());
        }

        public FairyGuiRuntimeInteractionBindingResult BindPrimaryAction(
            UiHandle handle,
            string childName,
            Func<CancellationToken, Task> action)
        {
            if (!_openDefinitionsById.ContainsKey(handle.InstanceId))
            {
                return FairyGuiRuntimeInteractionBindingResult.UnknownInstance();
            }

            BoundPrimaryActions.Add((handle, childName));
            _primaryActions[(handle.InstanceId, childName)] = action;
            return FairyGuiRuntimeInteractionBindingResult.Bound();
        }

        public void TriggerPrimaryAction(UiHandle handle, string childName)
        {
            _primaryActions[(handle.InstanceId, childName)].Invoke(CancellationToken.None).GetAwaiter().GetResult();
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openDefinitionsById.Clear();
            _primaryActions.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed record LoadedRuntimeResource(string ResourceKey);
}
