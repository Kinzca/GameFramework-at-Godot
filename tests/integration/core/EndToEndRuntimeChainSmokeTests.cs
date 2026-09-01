using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class EndToEndRuntimeChainSmokeTests
{
    private const string ChainReason = "s4-07-csharp-chain-smoke";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md";

    public static void ProjectAutoloadAndBootSceneEntryAreConfiguredForRuntimeChain()
    {
        var root = TestRepository.FindRepositoryRoot();
        var projectText = File.ReadAllText(Path.Combine(root, "project.godot"));
        var bootstrapSceneText = File.ReadAllText(Path.Combine(root, "scenes", "core", "CoreBootstrap.tscn"));
        var autoloads = ParseAutoloads(projectText);

        TestAssert.True(autoloads.TryGetValue("GameFrameworkRoot", out var rootAutoload), "GameFrameworkRoot Autoload should exist.");
        TestAssert.Equal("*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs", rootAutoload);
        TestAssert.Equal(1, autoloads.Keys.Count(name => name == "GameFrameworkRoot"));
        TestAssert.True(projectText.Contains("run/main_scene=\"res://scenes/core/CoreBootstrap.tscn\"", StringComparison.Ordinal), "CoreBootstrap should remain the stable main scene entry.");
        TestAssert.True(bootstrapSceneText.Contains("[node name=\"CoreBootstrap\" type=\"Node\"", StringComparison.Ordinal), "CoreBootstrap should remain a minimal runtime scene root.");
        TestAssert.True(!bootstrapSceneText.Contains("GameFrameworkRoot", StringComparison.Ordinal), "CoreBootstrap must not instance a second framework root.");

        var rootSource = RuntimeCoreSource("GameFrameworkRoot.cs");
        TestAssert.True(rootSource.Contains("public override void _Ready()", StringComparison.Ordinal), "GameFrameworkRoot should own the Godot _Ready entry.");
        TestAssert.True(rootSource.Contains("CreateStartupExtensions()", StringComparison.Ordinal), "GameFrameworkRoot should use the startup extension hook.");
        TestAssert.True(rootSource.Contains("FrameworkStartupExtensionDiscovery.Discover(type =>", StringComparison.Ordinal), "Project Default startup should be discovered through pre-construction Core extension discovery.");
    }

    public static void ProjectDefaultStartupAttachesAndCoreOnlyBootRemainsValid()
    {
        var projectDefault = CreateBootedHarness(includeProjectDefault: true);

        var projectProcedure = projectDefault.Runtime.GetService<IProcedureService>();
        var projectDiagnostics = projectDefault.Runtime.GetService<IDiagnosticsService>();
        var startupState = projectDefault.Runtime.GetService<IDefaultStartupSettingsState>();
        var projectDefaultProcedures = projectProcedure.Procedures
            .Where(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault)
            .ToArray();

        TestAssert.Equal(FrameworkBootState.Booted, projectDefault.Runtime.BootState);
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, projectProcedure.CurrentProcedureId);
        TestAssert.True(!startupState.HasSettings, "Project Default state should exist before ConfigSettings reads generated config.");
        TestAssert.Equal(4, projectDefaultProcedures.Length);
        foreach (var descriptor in projectDefaultProcedures)
        {
            TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default procedures must not become Core boot requirements.");
        }

        TestAssert.True(
            !projectDiagnostics.Recent().Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Enabled Project Default startup should avoid the Core-only missing-default diagnostic.");

        var coreOnly = CreateBootedHarness(includeProjectDefault: false);
        var coreProcedure = coreOnly.Runtime.GetService<IProcedureService>();
        var coreDiagnostics = coreOnly.Runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, coreOnly.Runtime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, coreProcedure.CurrentProcedureId);
        TestAssert.True(
            !coreProcedure.Procedures.Any(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            "Core-only boot should not retain Project Default descriptors.");

        var missingDefault = coreDiagnostics.Recent().Single(record => record.Code == "gf.procedure.default_start_absent");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, missingDefault.Severity);
        TestAssert.True(!missingDefault.BlocksBoot, "Missing Project Default startup must not block Core-only boot.");
    }

    public static void GeneratedLubanStartupConfigDrivesSceneKeysWithoutSettingsFallback()
    {
        var harness = CreateBootedHarness(includeProjectDefault: true);
        var config = harness.Runtime.GetService<IConfigService>();
        var diagnostics = harness.Runtime.GetService<IDiagnosticsService>();

        TestAssert.True(config.IsLoaded, "GF-CONFIG should load generated tables during Core boot.");
        var descriptor = config.SnapshotInfo.TableDescriptors.Single(
            table => table.TableKey == DefaultStartupSettingsKeys.StartupTableKey);
        TestAssert.Equal("cfg.ProjectDefault.StartupConfig", descriptor.TableTypeName);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default startup config must not become a Core boot requirement.");
        TestAssert.Equal(ConfigTableLoadStatus.Loaded, descriptor.LoadStatus);
        TestAssert.Equal("packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes", descriptor.GeneratedBytePath);

        var startup = DefaultStartupSettingsReader.Read(config, diagnostics);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, startup.MainSceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, startup.LoadingSceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingUiKey, startup.LoadingUiKey);
        TestAssert.Equal(GodotLoadingUiAdapter.DefaultLoadingUiKey, startup.LoadingUiKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLocaleKey, startup.LocaleKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultAdapterProfile, startup.AdapterProfile);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultStartupProcedureId, startup.StartupProcedureId);
        TestAssert.True(startup.UseLoadingScene, "Generated startup config should keep the Loading scene enabled.");

        var procedure = harness.Runtime.GetService<IProcedureService>();
        var transition = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(transition.Succeeded, transition.Message);
        var startupState = harness.Runtime.GetService<IDefaultStartupSettingsState>();
        TestAssert.True(startupState.HasSettings, "ConfigSettings should store generated startup settings for later phases.");
        TestAssert.Equal(startup.MainSceneKey, startupState.Current!.MainSceneKey);

        foreach (var source in ConfigFacingProjectDefaultSources())
        {
            AssertSourceDoesNotContain(source.Path, source.Text, "ISettingsService");
            AssertSourceDoesNotContain(source.Path, source.Text, "SettingsService");
            AssertSourceDoesNotContain(source.Path, source.Text, "Settings JSON");
            AssertSourceDoesNotContain(source.Path, source.Text, "DefaultStartupSettings.CreateDefault");
        }
    }

    public static void ConfigSceneAndUiKeysResolveThroughResourceCatalogAndService()
    {
        var harness = CreateBootedHarness(includeProjectDefault: true);
        var config = harness.Runtime.GetService<IConfigService>();
        var startup = DefaultStartupSettingsReader.Read(config, harness.Runtime.GetService<IDiagnosticsService>());
        var resources = harness.Runtime.GetService<IResourceService>();

        AssertSceneResource(resources.Resolve(startup.LoadingSceneKey), startup.LoadingSceneKey);
        AssertSceneResource(resources.Resolve(startup.MainSceneKey), startup.MainSceneKey);
        AssertUiResource(resources.Resolve(startup.LoadingUiKey), startup.LoadingUiKey);

        var loadedUi = resources
            .LoadAsync<object>(
                startup.LoadingUiKey,
                new ResourceLoadOptions(reportProgress: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(loadedUi is LoadedRuntimeResource, "GF-RESOURCE should load the Loading UI through the adapter boundary.");
        var uiRequest = harness.ResourceAdapter.Requests.Single(request => request.ResourceKey == startup.LoadingUiKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, uiRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, uiRequest.ExpectedType);
        TestAssert.True(uiRequest.ReportProgress, "Loading UI resource loads should be progress-capable.");
    }

    public static void SceneRequestsRouteThroughResourceBackedSceneServiceBoundary()
    {
        var harness = CreateBootedHarness(includeProjectDefault: true, includeSceneTransition: true);
        var procedure = harness.Runtime.GetService<IProcedureService>();
        var configTransition = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(configTransition.Succeeded, configTransition.Message);
        var loadingTransition = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.Loading, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(loadingTransition.Succeeded, loadingTransition.Message);
        var startup = harness.Runtime.GetService<IDefaultStartupSettingsState>().Current!;

        var sceneResult = ProcedureSceneRequestBoundary
            .RequestSceneAsync(
                harness.Runtime.Context,
                startup.MainSceneKey,
                DefaultFlowProcedureIds.Loading,
                ChainReason,
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(sceneResult.Succeeded, sceneResult.Message);
        TestAssert.Equal(SceneRequestStatus.TransitionCompleted, sceneResult.Status);
        TestAssert.Equal(startup.MainSceneKey, sceneResult.SceneKey);
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, sceneResult.RequesterProcedureId);
        TestAssert.True(!sceneResult.TransitionClaimed, "C# chain smoke must not claim a live Godot SceneTree transition.");

        var resourceRequest = harness.ResourceAdapter.Requests.Single(request => request.ResourceKey == startup.MainSceneKey);
        TestAssert.Equal(ResourceCatalogCategory.Scene, resourceRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, resourceRequest.ExpectedType);
        TestAssert.True(harness.SceneAdapter!.Requests.Count == 1, "Scene transition adapter should receive exactly one resource-backed request.");
        var transitionRequest = harness.SceneAdapter.Requests.Single();
        TestAssert.Equal(startup.MainSceneKey, transitionRequest.ResourceKey);
        TestAssert.Equal(string.Empty, transitionRequest.ResourcePath);
        TestAssert.True(transitionRequest.LoadedResource is LoadedRuntimeResource, "Scene adapter should receive the GF-RESOURCE loaded object.");

        foreach (var source in ProcedureSceneBoundarySources())
        {
            foreach (var token in new[] { "ResourceLoader", "SceneTree", "ChangeSceneToFile", "ChangeSceneToPacked", "res://scenes/default" })
            {
                AssertSourceDoesNotContain(source.Path, source.Text, token);
            }
        }
    }

    public static void LoadingUiRoutesThroughIUiServiceAndProjectDefaultAdapterBoundary()
    {
        var harness = CreateBootedHarness(
            includeProjectDefault: true,
            includeSceneTransition: false,
            includeUiAdapter: true);
        var uiService = harness.Runtime.GetService<IUiService>();
        var startup = DefaultStartupSettingsReader.Read(
            harness.Runtime.GetService<IConfigService>(),
            harness.Runtime.GetService<IDiagnosticsService>());

        var opened = uiService
            .OpenAsync(startup.LoadingUiKey, new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(opened.Succeeded, opened.Message);
        TestAssert.Equal(UiOpenStatus.Opened, opened.Status);
        TestAssert.Equal(startup.LoadingUiKey, opened.UiKey);
        TestAssert.Equal(UiLayer.Loading, opened.Layer);
        TestAssert.Equal(1, harness.UiHost!.OpenRequests.Count);
        TestAssert.True(harness.UiHost.OpenResources.Single() is LoadedRuntimeResource, "Project Default UI host should receive the GF-RESOURCE loaded UI resource.");

        var uiRequest = harness.ResourceAdapter.Requests.Single(request => request.ResourceKey == startup.LoadingUiKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, uiRequest.Category);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, uiRequest.ExpectedType);

        var loadingAdapter = (GodotLoadingUiAdapter)uiService;
        var bound = loadingAdapter
            .BindStatusAsync(
                opened.Handle!,
                DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.SceneLoading),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(bound.Succeeded, bound.Message);
        TestAssert.Equal(DefaultLoadingStatusPhase.SceneLoading, bound.Snapshot!.Phase);
        TestAssert.Equal(startup.LoadingUiKey, bound.Snapshot.UiKey);

        var closed = uiService
            .CloseAsync(opened.Handle!, new UiCloseOptions(immediate: true, reason: ChainReason), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.Equal(0, harness.UiHost.ActiveConnectionCount);

        foreach (var source in UiContractBoundarySources())
        {
            foreach (var token in new[] { "FairyGUI", "UIForm", "Godot.Control", "PackedScene", "ResourceLoader", "SceneTree" })
            {
                AssertSourceDoesNotContain(source.Path, source.Text, token);
            }
        }
    }

    public static void FailureFixturesEmitActionableNonCoreBlockingDiagnostics()
    {
        var missingConfigDiagnostics = new DiagnosticsService();
        var missingConfig = CaptureThrows<InvalidOperationException>(
            () => DefaultStartupSettingsReader.Read(new MissingStartupConfigService(), missingConfigDiagnostics));
        TestAssert.True(missingConfig.Message.Contains("Project Default startup config", StringComparison.Ordinal), "Missing config should fail the Project Default config read.");
        AssertDiagnostic(
            missingConfigDiagnostics.Recent().Single(record => record.Code == DefaultStartupSettingsReader.MissingStartupConfigCode),
            DefaultStartupSettingsReader.MissingStartupConfigCode,
            FrameworkDiagnosticSeverity.Error,
            expectedAdr: "ADR-0006",
            expectedTraceability: "TR-systems-index-006");

        var missingSceneHarness = CreateBootedHarness(includeProjectDefault: true, includeSceneTransition: true);
        var missingScene = ProcedureSceneRequestBoundary
            .RequestSceneAsync(
                missingSceneHarness.Runtime.Context,
                "scene.default.missing",
                DefaultFlowProcedureIds.Loading,
                "missing-scene-fixture",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(!missingScene.Succeeded, "Missing scene key should fail before loading or transition.");
        TestAssert.Equal(SceneRequestStatus.Rejected, missingScene.Status);
        TestAssert.Equal("gf.resource.key.unknown", missingScene.ErrorCode);
        TestAssert.Equal(0, missingSceneHarness.ResourceAdapter.Requests.Count);
        TestAssert.Equal(0, missingSceneHarness.SceneAdapter!.Requests.Count);
        AssertDiagnostic(
            missingSceneHarness.Runtime.GetService<IDiagnosticsService>().Recent().Last(record => record.Code == "gf.resource.key.unknown"),
            "gf.resource.key.unknown",
            FrameworkDiagnosticSeverity.Warning,
            expectedAdr: "ADR-0007",
            expectedTraceability: "TR-systems-index-008");

        var missingUiHarness = CreateBootedHarness(includeProjectDefault: true, includeUiAdapter: true);
        var missingUi = missingUiHarness.Runtime.GetService<IUiService>()
            .OpenAsync("ui.default.missing", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(!missingUi.Succeeded, "Missing UI key should fail without opening a host surface.");
        TestAssert.Equal(UiOpenStatus.Failed, missingUi.Status);
        TestAssert.Equal("gf.resource.key.unknown", missingUi.ErrorCode);
        TestAssert.Equal(0, missingUiHarness.UiHost!.OpenRequests.Count);
        AssertDiagnostic(
            missingUiHarness.Runtime.GetService<IDiagnosticsService>().Recent().Last(record => record.Code == "gf.resource.key.unknown"),
            "gf.resource.key.unknown",
            FrameworkDiagnosticSeverity.Warning,
            expectedAdr: "ADR-0009",
            expectedTraceability: "TR-systems-index-013");
    }

    public static void EvidenceMarksStoryTwoAsCSharpOnlyAndKeepsGodotRuntimeUnclaimed()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current verdict: `FINAL S4-07: C# INTEGRATION PASS / LIVE GODOT RUNTIME FAILS AT AUTOLOAD CORE BOOT`", "Evidence should preserve Story 002 C# coverage while reflecting the final Story 004 runtime failure verdict.");
        RequireContains(evidence, "| C# integration chain smoke | PASS | Story 002 | `tests/integration/core/EndToEndRuntimeChainSmokeTests.cs`", "Story 002 C# chain smoke row should be PASS.");
        RequireContains(evidence, "| Story 002: Autoload ProjectDefault Config Resource Scene Ui Chain Smoke | PASS |", "Story handoff table should mark Story 002 PASS.");
        RequireContains(evidence, "| `tests/integration/core/EndToEndRuntimeChainSmokeTests.cs` | PASS |", "Required tests table should mark the Story 002 test file PASS.");
        RequireContains(evidence, "This is C# integration coverage only", "Evidence should keep the C#-only boundary explicit.");
        RequireContains(evidence, "Generated StartupConfig provides Loading/Main scene keys and `loading_ui_key`", "Evidence should document the generated UI-key boundary.");

        foreach (var label in new[]
        {
            "Godot MCP scene/resource inspection for S4-07",
            "Godot editor manual play",
            "Godot headless",
            "GdUnit",
            "Actual `.tscn` transition observation",
            "Loading UI visual/status observation",
            "Screenshot",
            "Export/CI coverage"
        })
        {
            TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun Godot runtime coverage passed: " + label);
        }
    }

    private static RuntimeHarness CreateBootedHarness(
        bool includeProjectDefault,
        bool includeSceneTransition = false,
        bool includeUiAdapter = false)
    {
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, new BufferedFrameworkDiagnostics());
        var resourceAdapter = new RecordingResourceLoadAdapter();
        RecordingSceneTransitionAdapter? sceneAdapter = null;
        RecordingLoadingUiSurfaceHost? uiHost = null;
        GodotLoadingUiAdapter? uiAdapter = null;

        if (includeSceneTransition)
        {
            sceneAdapter = new RecordingSceneTransitionAdapter();
            registry.Register<ISceneTransitionAdapter>(
                sceneAdapter,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        if (includeUiAdapter)
        {
            uiHost = new RecordingLoadingUiSurfaceHost();
            uiAdapter = new GodotLoadingUiAdapter(uiHost, instanceIdFactory: CreateSequentialGuidFactory());
            registry.Register<IUiService>(
                uiAdapter,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        IEnumerable<IFrameworkStartupExtension> extensions = includeProjectDefault
            ? [new DefaultFlowStartupExtension(
                loadingUiObservability: null,
                loadingVisibilityDelay: null,
                runtimeComposition: ProjectDefaultCompositionTestFactory.Create(uiAdapter))]
            : Array.Empty<IFrameworkStartupExtension>();
        var runtime = new FrameworkRootRuntime(
            context,
            startupExtensions: extensions,
            configService: CreateGeneratedConfigService(),
            resourceService: new ResourceService(
                includeProjectDefault
                    ? ProjectDefaultRuntimeCatalog.CreateResourceCatalog()
                    : ResourceCatalog.CreateDefault(),
                resourceAdapter),
            resourceLoadAdapter: resourceAdapter,
            sceneKeyResolver: new SceneKeyResolver(
                includeProjectDefault
                    ? ProjectDefaultRuntimeCatalog.CreateSceneCatalog()
                    : SceneCatalog.CreateDefault()));

        runtime.BootAsync().GetAwaiter().GetResult();
        return new RuntimeHarness(runtime, resourceAdapter, sceneAdapter, uiHost, uiAdapter);
    }

    private static ConfigService CreateGeneratedConfigService()
    {
        return new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot())));
    }

    private static void AssertSceneResource(ResourceResolveResult result, string resourceKey)
    {
        TestAssert.True(result.Succeeded, resourceKey + " should resolve through GF-RESOURCE.");
        TestAssert.Equal(resourceKey, result.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Scene, result.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, result.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, result.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, result.CachePolicy);
    }

    private static void AssertUiResource(ResourceResolveResult result, string resourceKey)
    {
        TestAssert.True(result.Succeeded, resourceKey + " should resolve through GF-RESOURCE.");
        TestAssert.Equal(resourceKey, result.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Ui, result.Category);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, result.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, result.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.Session, result.CachePolicy);
    }

    private static void AssertDiagnostic(
        FrameworkDiagnosticRecord diagnostic,
        string code,
        FrameworkDiagnosticSeverity severity,
        string expectedAdr,
        string expectedTraceability)
    {
        TestAssert.Equal(code, diagnostic.Code);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, code + " should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, code + " should include actionable remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains(expectedAdr), code + " should link " + expectedAdr + ".");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains(expectedTraceability), code + " should link " + expectedTraceability + ".");
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("/Users/", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("PackedScene(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase),
            "Diagnostic context should stay sanitized, got: " + value);
    }

    private static IReadOnlyDictionary<string, string> ParseAutoloads(string projectText)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        var inAutoloadSection = false;

        foreach (var rawLine in projectText.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == ';')
            {
                continue;
            }

            if (line.StartsWith("[", StringComparison.Ordinal))
            {
                inAutoloadSection = line.Equals("[autoload]", StringComparison.Ordinal);
                continue;
            }

            if (!inAutoloadSection)
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = line[..separator].Trim().Trim('"');
            var value = line[(separator + 1)..].Trim().Trim('"');
            entries[name] = value;
        }

        return entries;
    }

    private static IReadOnlyList<(string Path, string Text)> ConfigFacingProjectDefaultSources()
    {
        return ReadSources(
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "DefaultStartupSettingsProcedure.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "DefaultStartupSettingsReader.cs"));
    }

    private static IReadOnlyList<(string Path, string Text)> ProcedureSceneBoundarySources()
    {
        return ReadSources(
            Path.Combine("src", "GameFramework.Runtime.Core", "Runtime", "ProcedureSceneRequestBoundary.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "DefaultFlowProcedure.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "DefaultFlowProcedureRegistrar.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "DefaultFlowStartupExtension.cs"));
    }

    private static IReadOnlyList<(string Path, string Text)> UiContractBoundarySources()
    {
        return ReadSources(
            Path.Combine("src", "GameFramework.Runtime.Core", "Runtime", "IUiService.cs"),
            Path.Combine("src", "GameFramework.Runtime.Core", "Runtime", "UiHandle.cs"),
            Path.Combine("src", "GameFramework.Runtime.Core", "Runtime", "UiOpenResult.cs"),
            Path.Combine("src", "GameFramework.Runtime.Core", "Runtime", "UiCloseResult.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "GodotLoadingUiAdapter.cs"),
            Path.Combine("packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "IGodotLoadingUiSurfaceHost.cs"));
    }

    private static IReadOnlyList<(string Path, string Text)> ReadSources(params string[] relativePaths)
    {
        var root = TestRepository.FindRepositoryRoot();
        return relativePaths
            .Select(relativePath => (relativePath, File.ReadAllText(Path.Combine(root, relativePath))))
            .ToArray();
    }

    private static void AssertSourceDoesNotContain(string relativePath, string source, string token)
    {
        TestAssert.True(
            !source.Contains(token, StringComparison.Ordinal),
            relativePath + " should not contain boundary-forbidden token: " + token);
    }

    private static string RuntimeCoreSource(string fileName)
    {
        var module = fileName.Equals("GameFrameworkRoot.cs", StringComparison.Ordinal)
            ? "GameFramework.Runtime.Godot"
            : "GameFramework.Runtime.Core";
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            module,
            "Runtime",
            fileName));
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
            return Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-" + text);
        };
    }

    private static TException CaptureThrows<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException ex)
        {
            return ex;
        }

        throw new Exception("Expected exception " + typeof(TException).Name + ".");
    }

    private sealed record RuntimeHarness(
        FrameworkRootRuntime Runtime,
        RecordingResourceLoadAdapter ResourceAdapter,
        RecordingSceneTransitionAdapter? SceneAdapter,
        RecordingLoadingUiSurfaceHost? UiHost,
        GodotLoadingUiAdapter? UiAdapter);

    private sealed record LoadedRuntimeResource(
        string ResourceKey,
        ResourceCatalogCategory Category,
        string ExpectedType);

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.s4_07.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new LoadedRuntimeResource(
                request.ResourceKey,
                request.Category,
                request.ExpectedType)));
        }
    }

    private sealed class RecordingSceneTransitionAdapter : ISceneTransitionAdapter
    {
        public string AdapterName => "test.s4_07.scene_transition";

        public List<SceneTransitionAdapterRequest> Requests { get; } = [];

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "S4-07 C# chain accepted the resource-backed scene request.",
                transitionClaimed: false));
        }
    }

    private sealed class RecordingLoadingUiSurfaceHost : IGodotLoadingUiSurfaceHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.s4_07.loading_ui_host";

        public int ActiveConnectionCount => _openInstanceIds.Count;

        public List<UiHandle> OpenRequests { get; } = [];

        public List<object> OpenResources { get; } = [];

        public List<GodotLoadingUiStatusSnapshot> BoundSnapshots { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public int ShutdownCount { get; private set; }

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(
            UiHandle handle,
            object loadedResource,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenRequests.Add(handle);
            OpenResources.Add(loadedResource);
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

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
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
            ShutdownCount++;
            _openInstanceIds.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class MissingStartupConfigService : IConfigService
    {
        public string ServiceName => "GF-CONFIG";

        public IReadOnlyList<Type> RequiredServices => Array.Empty<Type>();

        public IReadOnlyList<Type> OptionalServices => Array.Empty<Type>();

        public bool IsLoaded => true;

        public ConfigSnapshotInfo SnapshotInfo { get; } = new(
            "test",
            "missing-startup-config",
            DateTimeOffset.UnixEpoch,
            [
                new ConfigTableDescriptor(
                    DefaultStartupSettingsKeys.StartupTableKey,
                    "cfg.ProjectDefault.StartupConfig",
                    rowCount: 0,
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    generatedBytePath: "packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes",
                    ConfigTableLoadStatus.NotLoaded)
            ]);

        public TTable GetTable<TTable>()
            where TTable : class
        {
            throw new KeyNotFoundException("Generated config table is missing for test: " + typeof(TTable).FullName);
        }

        public bool TryGetTable<TTable>(out TTable table)
            where TTable : class
        {
            table = null!;
            return false;
        }

        public TRow GetRow<TRow>(string tableKey, string rowKey)
            where TRow : class
        {
            throw new KeyNotFoundException("Generated config row is missing for test: " + tableKey + "/" + rowKey);
        }

        public bool TryGetRow<TRow>(string tableKey, string rowKey, out TRow row)
            where TRow : class
        {
            row = null!;
            return false;
        }

        public Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ConfigReloadResult.Success(SnapshotInfo));
        }

        public ConfigValidationReport Validate()
        {
            return ConfigValidationReport.Success();
        }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
