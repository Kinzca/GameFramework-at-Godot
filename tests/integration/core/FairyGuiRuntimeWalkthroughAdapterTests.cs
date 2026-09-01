using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiRuntimeWalkthroughAdapterTests
{
    public static void AdapterRunsLoadingHomeAndBindsGuideButton()
    {
        var host = new RecordingFairyGuiRuntimeHost();
        var adapter = CreateInitializedAdapter(host, out var diagnostics, out _);

        var result = adapter.RunDefaultWalkthroughAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FairyGuiRuntimeWalkthroughStatus.ReadyForHomeInteraction, result.Status);
        TestAssert.True(result.Succeeded, "Walkthrough should reach Home and wait for the Home button.");
        TestAssert.True(result.FinalHandle is not null, "Successful walkthrough should preserve the Home UI handle.");
        TestAssert.Equal(3, result.Stages.Count);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.Passed, result.Stages[0].Status);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.Passed, result.Stages[1].Status);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.WaitingForInteraction, result.Stages[2].Status);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, result.FinalHandle!.UiKey);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName, result.TriggerChildName);
        TestAssert.True(!adapter.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide must not open before the Home button is clicked.");
        TestAssert.True(!adapter.IsOpen(FairyGuiAdapterProofPath.LoadingUiKey), "Loading surface should be closed after switching.");
        TestAssert.True(adapter.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home surface should remain open for manual interaction.");
        TestAssert.Equal(1, adapter.OpenHandles.Count);
        TestAssert.Equal(1, adapter.ActiveHostSurfaceCount);
        TestAssert.Equal(
            string.Join(",", new[] { FairyGuiAdapterProofPath.LoadingUiKey, FairyGuiAdapterProofPath.StartUiKey }),
            string.Join(",", host.OpenedDefinitions.Select(definition => definition.UiKey)));
        TestAssert.Equal(
            FairyGuiAdapterProofPath.LoadingUiKey,
            string.Join(",", host.ClosedHandles.Select(handle => handle.UiKey)));
        TestAssert.Equal(
            string.Join(",", new[] { FairyGuiAdapterProofPath.LoadingUiKey, FairyGuiAdapterProofPath.StartUiKey }),
            string.Join(",", host.BoundContent.Select(binding => binding.Definition.UiKey)));
        TestAssert.Equal(1, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.BoundPrimaryActions[0].Handle.UiKey);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName, host.BoundPrimaryActions[0].ChildName);

        host.TriggerPrimaryAction(result.FinalHandle, FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName);

        TestAssert.True(adapter.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide should open only after clicking Home learnButton.");
        TestAssert.True(!adapter.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home should close after entering Guide.");
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.OpenedDefinitions.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.ClosedHandles.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.BoundContent.Last().Definition.UiKey);
        TestAssert.Equal(2, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.BoundPrimaryActions[1].Handle.UiKey);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.GuideBackButtonName, host.BoundPrimaryActions[1].ChildName);

        host.TriggerPrimaryAction(host.BoundPrimaryActions[1].Handle, FairyGuiRuntimeWalkthroughAdapter.GuideBackButtonName);

        TestAssert.True(adapter.IsOpen(FairyGuiAdapterProofPath.StartUiKey), "Home should reopen after clicking Guide backBtn.");
        TestAssert.True(!adapter.IsOpen(FairyGuiAdapterProofPath.GameUiKey), "Guide should close after returning Home.");
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.OpenedDefinitions.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.GameUiKey, host.ClosedHandles.Last().UiKey);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.BoundContent.Last().Definition.UiKey);
        TestAssert.Equal(3, host.BoundPrimaryActions.Count);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, host.BoundPrimaryActions[2].Handle.UiKey);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughAdapter.HomeGuideButtonName, host.BoundPrimaryActions[2].ChildName);
        TestAssert.True(!diagnostics.Recent().Any(record => record.Code.Contains("fairygui", StringComparison.OrdinalIgnoreCase)), "Successful walkthrough should not emit FairyGUI diagnostics.");
    }

    public static void TemplateContentDefinesGodotSpecificGuideInstructions()
    {
        TestAssert.Equal(35, FairyGuiRuntimeTemplateContentBinding.LoadingProgressPercent);
        TestAssert.Equal(5, FairyGuiRuntimeTemplateContentBinding.GuideChapters.Count);

        var combined = string.Join(
            "\n",
            FairyGuiRuntimeTemplateContentBinding.GuideChapters.Select(chapter =>
                chapter.NavigationTitle + "\n" + chapter.ContentTitle + "\n" + chapter.Body));

        TestAssert.True(combined.Contains("CoreBootstrap", StringComparison.Ordinal), "Guide should teach the removable CoreBootstrap entry.");
        TestAssert.True(combined.Contains("GameFrameworkRoot Autoload", StringComparison.Ordinal), "Guide should teach the Godot Autoload root.");
        TestAssert.True(combined.Contains("ServiceRegistry", StringComparison.Ordinal), "Guide should teach service registration.");
        TestAssert.True(combined.Contains("Luban", StringComparison.Ordinal), "Guide should teach generated config usage.");
        TestAssert.True(combined.Contains("GF-RESOURCE", StringComparison.Ordinal), "Guide should teach resource key loading.");
        TestAssert.True(combined.Contains("ProjectDefault", StringComparison.Ordinal), "Guide should teach adapter boundaries.");
        TestAssert.True(!combined.Contains("Unity", StringComparison.Ordinal), "Guide content should not copy Unity template teaching semantics.");
        TestAssert.True(!combined.Contains("HybridCLR", StringComparison.Ordinal), "Guide content should stay focused on the Godot template.");
        TestAssert.True(!combined.Contains("YooAsset", StringComparison.Ordinal), "Guide content should stay focused on the Godot template.");
    }

    public static void AdapterStopsAtFirstFailingStageAndSkipsRemaining()
    {
        var host = new RecordingFairyGuiRuntimeHost(failingOpenKey: FairyGuiAdapterProofPath.StartUiKey);
        var adapter = CreateInitializedAdapter(host, out var diagnostics, out _);

        var result = adapter.RunDefaultWalkthroughAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FairyGuiRuntimeWalkthroughStatus.Failed, result.Status);
        TestAssert.True(!result.Succeeded, "Walkthrough should fail when the host cannot open Home.");
        TestAssert.True(result.FinalHandle is null, "Failed walkthrough must not report a final visual-inspection handle.");
        TestAssert.Equal(3, result.Stages.Count);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.Passed, result.Stages[0].Status);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.Failed, result.Stages[1].Status);
        TestAssert.Equal(FairyGuiRuntimeWalkthroughStageStatus.Skipped, result.Stages[2].Status);
        TestAssert.Equal(FairyGuiAdapterProofPath.StartUiKey, result.Stages[1].UiKey);
        TestAssert.Equal("gf.ui.fairygui.host_open_failed", result.ErrorCode);
        TestAssert.Equal(0, adapter.OpenHandles.Count);
        TestAssert.Equal(0, adapter.ActiveHostSurfaceCount);
        AssertDiagnostic(diagnostics, "gf.ui.fairygui.host_open_failed");
    }

    public static void AdapterDefinitionsMatchMigratedPackageBytes()
    {
        var root = TestRepository.FindRepositoryRoot();
        var definitions = FairyGuiRuntimePackageDefinition.CreateDefaultWalkthrough();

        TestAssert.Equal(3, definitions.Count);
        AssertDefinition(
            definitions[0],
            FairyGuiAdapterProofPath.LoadingUiKey,
            UiLayer.Loading,
            "FrameworkLoading",
            "framework_load_main");
        AssertDefinition(
            definitions[1],
            FairyGuiAdapterProofPath.StartUiKey,
            UiLayer.Screen,
            "FrameworkHome",
            "framework_home_main");
        AssertDefinition(
            definitions[2],
            FairyGuiAdapterProofPath.GameUiKey,
            UiLayer.Screen,
            "FrameworkGuide",
            "framework_guide_main");

        foreach (var definition in definitions)
        {
            var path = ProjectDefaultPackageFixture.ResolveSourceResourcePath(definition.PackageBytesPath);
            TestAssert.True(File.Exists(path), "Expected migrated FairyGUI package bytes to exist: " + definition.PackageBytesPath);
            TestAssert.True(definition.AssetNamePrefix.EndsWith("_fui", StringComparison.Ordinal), "FairyGUI asset prefix should remove the .bytes suffix.");
        }
    }

    public static void AdapterKeepsCoreContractsFairyGuiFree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));

        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not depend on Project Default.");
        TestAssert.True(
            File.ReadAllText(Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "FairyGuiRuntimeWalkthroughAdapter.cs"))
                .Contains("public sealed class FairyGuiRuntimeWalkthroughAdapter : IUiService", StringComparison.Ordinal),
            "Concrete FairyGUI runtime adapter should stay in ProjectDefault and implement the Core UI boundary.");
    }

    private static FairyGuiRuntimeWalkthroughAdapter CreateInitializedAdapter(
        RecordingFairyGuiRuntimeHost host,
        out DiagnosticsService diagnostics,
        out EventBus eventBus)
    {
        diagnostics = new DiagnosticsService();
        eventBus = new EventBus();
        var adapter = new FairyGuiRuntimeWalkthroughAdapter(host, instanceIdFactory: CreateSequentialGuidFactory());
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IUiService>(
            adapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var context = new FrameworkContext(registry, diagnostics);
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return adapter;
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-" + text);
        };
    }

    private static void AssertDefinition(
        FairyGuiRuntimePackageDefinition definition,
        string expectedUiKey,
        UiLayer expectedLayer,
        string expectedPackageName,
        string expectedComponentName)
    {
        TestAssert.Equal(expectedUiKey, definition.UiKey);
        TestAssert.Equal(expectedLayer, definition.Layer);
        TestAssert.Equal(expectedPackageName, definition.PackageName);
        TestAssert.Equal(expectedComponentName, definition.ComponentName);
        TestAssert.True(definition.PackageBytesPath.StartsWith("res://addons/game_framework_project_default/fairygui/", StringComparison.Ordinal), "Package bytes must stay under Project Default FairyGUI assets.");
    }

    private static void AssertDiagnostic(DiagnosticsService diagnostics, string expectedCode)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == expectedCode);
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "FairyGUI adapter diagnostics must not block Core boot.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), "FairyGUI adapter diagnostics should link UI boundary ADR.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "FairyGUI adapter diagnostics should link diagnostics ADR.");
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

        public List<FairyGuiRuntimePackageDefinition> OpenedDefinitions { get; } = new();

        public List<UiHandle> ClosedHandles { get; } = new();

        public List<(UiHandle Handle, FairyGuiRuntimePackageDefinition Definition)> BoundContent { get; } = new();

        public List<(UiHandle Handle, string ChildName)> BoundPrimaryActions { get; } = new();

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
                    "Recording host failed the requested FairyGUI stage."));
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
}
