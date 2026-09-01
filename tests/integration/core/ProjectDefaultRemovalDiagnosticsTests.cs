using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkManager.Core.Services;

internal static class ProjectDefaultRemovalDiagnosticsTests
{
    private static readonly DateTimeOffset CapturedAtUtc =
        new(2026, 7, 14, 9, 0, 0, TimeSpan.Zero);

    public static void ProjectDefaultSnapshotProjectsCapabilitiesAndRuntimeStateAsPlainValues()
    {
        var runtime = CreateReadyProjectDefaultRuntime();
        try
        {
            var source = ProjectDefaultRuntimeDebugPanelReportSource.FromContext(runtime.Context);
            var snapshot = source.CaptureProjectDefaultSnapshot(CapturedAtUtc);
            var report = source.Capture(CapturedAtUtc);
            var health = runtime.GetService<IDiagnosticsService>()
                .GetHealthReport(new HealthReportOptions(CapturedAtUtc));

            TestAssert.Equal(CapturedAtUtc, snapshot.CapturedAtUtc);
            TestAssert.Equal(4, snapshot.Capabilities.Count);
            TestAssert.True(
                snapshot.Capabilities
                    .Select(item => item.CapabilityId)
                    .OrderBy(item => item, StringComparer.Ordinal)
                    .SequenceEqual(["Audio", "Flow", "Input", "Ui"], StringComparer.Ordinal),
                "Snapshot should contain exactly Flow, UI, Audio, and Input.");
            foreach (var capability in snapshot.Capabilities)
            {
                TestAssert.True(!string.IsNullOrWhiteSpace(capability.ImplementationTypeName), capability.CapabilityId + " implementation should be visible.");
                TestAssert.Equal(ProjectDefaultRuntimeSelection.ProjectDefault.ToString(), capability.Selection);
                TestAssert.Equal(FrameworkPackageCategory.ProjectDefault.ToString(), capability.PackageCategory);
                TestAssert.Equal(ServiceLifecycleState.Ready.ToString(), capability.LifecycleState);
                TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Ready.ToString(), capability.CompositionState);
            }

            TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, snapshot.ActiveProcedureId);
            TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, snapshot.ActiveSceneKey);
            TestAssert.True(!string.IsNullOrWhiteSpace(snapshot.ActiveLocaleId), "Active locale should be projected as a stable id.");
            TestAssert.True(snapshot.InputSnapshotVersion > 0L, "MainMenu snapshot should follow at least one sampled input frame.");
            TestAssert.True(snapshot.AudioGroups.Count > 0, "Audio group settings should be included.");
            TestAssert.True(snapshot.SettingsReady, "Settings readiness should be included.");
            TestAssert.True(
                health.Results.Any(item => item.ReporterId == "gf.project_default.runtime_health" && item.Status == HealthStatus.Healthy),
                "Project Default health must be reported through the existing GF-LOG service.");

            var section = report.Sections.Single(item => item.SectionId == "project_default");
            TestAssert.True(
                section.Rows.Any(item => item.RowId == "project_default.runtime_state"),
                "GF-DEBUG report should consume the Project Default plain snapshot.");

            var publicPropertyTypes = typeof(ProjectDefaultRuntimeHealthSnapshot)
                .GetProperties()
                .Select(property => property.PropertyType)
                .ToArray();
            TestAssert.True(
                publicPropertyTypes.All(type =>
                    !typeof(Godot.GodotObject).IsAssignableFrom(type) &&
                    !(type.FullName ?? string.Empty).Contains("FairyGUI", StringComparison.Ordinal) &&
                    !(type.FullName ?? string.Empty).Contains("SoundManager", StringComparison.Ordinal)),
                "Snapshot public properties must not expose engine or middleware objects.");
        }
        finally
        {
            runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public static void FailureDiagnosticsCarryActionableFieldsAndSeparateBlockerScopes()
    {
        var projectDefaultRuntime = new FrameworkRootRuntime(
        [
            new DefaultFlowStartupExtension()
        ]);

        try
        {
            projectDefaultRuntime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
            var diagnostics = projectDefaultRuntime.GetService<IDiagnosticsService>();
            var health = diagnostics.GetHealthReport(new HealthReportOptions(CapturedAtUtc));
            var projectDefaultIssues = health.Results
                .Where(item => item.ReporterId == "gf.project_default.runtime_health")
                .SelectMany(item => item.Diagnostics)
                .ToArray();

            TestAssert.True(projectDefaultIssues.Length >= 2, "Headless degraded composition should preserve multiple Project Default health issues.");
            TestAssert.Equal(
                projectDefaultIssues.Length,
                projectDefaultIssues.Select(item => item.Context["subject"]).Distinct(StringComparer.Ordinal).Count());
            TestAssert.True(
                projectDefaultIssues.Any(item => item.Context["subject"] == ProjectDefaultRuntimeCapability.Ui.ToString()),
                "The explicit UI capability failure should remain visible when other capabilities also fail.");
            foreach (var issue in projectDefaultIssues)
            {
                AssertActionable(issue, ProjectDefaultDiagnosticBlockerScope.ProjectDefaultPath, blocksBoot: false);
            }
        }
        finally
        {
            projectDefaultRuntime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        var registry = new ServiceRegistry();
        var diagnosticsService = new DiagnosticsService();
        registry.Register<IDiagnosticsService>(
            diagnosticsService,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<FailingRequiredCoreService>(
            new FailingRequiredCoreService(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var context = new FrameworkContext(registry, diagnosticsService);
        TestAssert.Throws<InvalidOperationException>(() =>
            registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult());

        var coreHealth = new ProjectDefaultRuntimeDiagnosticsReporter(registry)
            .CheckHealth(new HealthCheckContext(CapturedAtUtc, diagnosticsService.Recent()));
        var coreIssue = coreHealth.Diagnostics.First(item => item.Context["scope"] == ProjectDefaultDiagnosticBlockerScope.CoreBoot.ToString());
        AssertActionable(coreIssue, ProjectDefaultDiagnosticBlockerScope.CoreBoot, blocksBoot: true);

        diagnosticsService.Emit(new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Error,
            "gf.project_default.health.unknown_exception",
            "GF-PROJECT-DEFAULT",
            "Unknown capability exception",
            "Unexpected capability failure. Inspect sanitized context for details.",
            actions: null,
            new Dictionary<string, string>
            {
                ["owner"] = "GF-PROJECT-DEFAULT",
                ["expected"] = "Capability initializes without an exception.",
                ["actual"] = "System.InvalidOperationException at C:\\Users\\example\\private\\save.json",
                ["nextAction"] = "Inspect the sanitized diagnostic and repair the selected adapter.",
                ["scope"] = ProjectDefaultDiagnosticBlockerScope.ProjectDefaultPath.ToString()
            },
            ["ADR-0016"],
            ["TR-systems-index-017"],
            CapturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer));
        var sanitizedUnknown = diagnosticsService.Recent()
            .Single(item => item.Code == "gf.project_default.health.unknown_exception");
        TestAssert.Equal("gf.project_default.health.unknown_exception", sanitizedUnknown.Code);
        RejectContains(
            sanitizedUnknown.Context["actual"],
            "C:\\Users\\",
            "Unknown exception context must redact Windows absolute paths.");

        var missingReporterSection = new ProjectDefaultRuntimeDebugPanelReportSource(
                new DiagnosticsService(),
                new ServiceRegistry())
            .Capture(CapturedAtUtc)
            .Sections
            .Single(item => item.SectionId == "project_default");
        TestAssert.Equal(RuntimeDebugPanelStatus.Degraded, missingReporterSection.Status);
        TestAssert.Equal("Project Default GF-LOG reporter is not registered.", missingReporterSection.Summary);
    }

    public static void CoreOnlyRuntimeReachesIdleAndHasNoProjectDefaultResidue()
    {
        ProjectDefaultConstructionProbeExtension.Reset();
        var discoveredCoreOnlyExtensions = FrameworkStartupExtensionDiscovery.Discover(
            [typeof(ProjectDefaultConstructionProbeExtension).Assembly],
            type => type == typeof(ProjectDefaultConstructionProbeExtension) &&
                    GameFrameworkRoot.ShouldInstantiateStartupExtension(type, projectDefaultEnabled: false));
        TestAssert.Equal(0, discoveredCoreOnlyExtensions.Count);
        TestAssert.Equal(0, ProjectDefaultConstructionProbeExtension.ConstructionCount);
        TestAssert.True(
            !GameFrameworkRoot.ShouldInstantiateStartupExtension(
                typeof(DefaultFlowStartupExtension),
                projectDefaultEnabled: false),
            "Core-only discovery must reject the real Project Default extension before construction.");

        var selectedExtensions = GameFrameworkRoot.SelectStartupExtensions(
            [new DefaultFlowStartupExtension()],
            projectDefaultEnabled: false);
        var runtime = new FrameworkRootRuntime(selectedExtensions);
        try
        {
            runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
            var descriptors = runtime.Context.Services.Descriptors;
            var procedure = runtime.GetService<IProcedureService>();
            var diagnostics = runtime.GetService<IDiagnosticsService>();

            TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
            TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
            TestAssert.True(
                descriptors.Where(item => item.RequiredForCoreBoot).All(item =>
                    item.Category == FrameworkPackageCategory.Core &&
                    item.State == ServiceLifecycleState.Ready &&
                    !item.EditorOnly),
                "Every required Core service must remain valid in a fresh Core-only environment.");
            TestAssert.True(
                descriptors.All(item => item.Category != FrameworkPackageCategory.ProjectDefault),
                "Core-only registry must not retain Project Default services.");
            TestAssert.True(
                procedure.Procedures.All(item => item.Category != FrameworkPackageCategory.ProjectDefault),
                "Core-only Procedure graph must not retain Project Default procedures.");
            TestAssert.Equal(0, SceneCatalog.CreateDefault().Entries.Count);
            TestAssert.Equal(0, ResourceCatalog.CreateDefault().Entries.Count);

            var missingDefault = diagnostics.Recent().Single(item => item.Code == "gf.procedure.default_start_absent");
            TestAssert.True(!missingDefault.BlocksBoot, "Project Default absence must not block Core boot.");

            TestAssert.Equal(0, selectedExtensions.Count);
            var repositoryRoot = TestRepository.FindRepositoryRoot();
            var projectSettings = File.ReadAllText(Path.Combine(repositoryRoot, "project.godot"));
            var autoloadMessages = new CoreAutoloadService().ValidateProjectText(projectSettings);
            TestAssert.Equal(0, autoloadMessages.Count);
            TestAssert.True(
                projectSettings.Contains("run/main_scene=\"res://scenes/core/CoreBootstrap.tscn\"", StringComparison.Ordinal),
                "The real project must start from a Core-owned scene that survives Project Default removal.");
            TestAssert.True(
                projectSettings.Contains("project_default_enabled=false", StringComparison.Ordinal),
                "The real project must default the optional ProjectDefault startup switch to disabled.");
            TestAssert.True(
                File.Exists(Path.Combine(repositoryRoot, "scenes", "core", "CoreBootstrap.tscn")),
                "The configured Core bootstrap scene must exist.");

            var coreRuntimeSources = Directory
                .EnumerateFiles(
                    Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime"),
                    "*.cs",
                    SearchOption.AllDirectories)
                .Select(File.ReadAllText)
                .ToArray();
            foreach (var source in coreRuntimeSources)
            {
                TestAssert.True(
                    !source.Contains("using GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal),
                    "Core runtime must not import Project Default implementation namespaces.");
                RejectContains(source, "res://scenes/default", "Core runtime must not retain Project Default scene resource paths.");
                RejectContains(source, "ui.default.loading", "Core runtime must not retain Project Default UI resource keys.");
            }
        }
        finally
        {
            runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public static void ReleaseGateBlocksPanelRedactsOutputAndCaptureStaysOnDemand()
    {
        var runtime = CreateReadyProjectDefaultRuntime(VersionBuildMode.Release);
        try
        {
            var diagnostics = runtime.GetService<IDiagnosticsService>();
            diagnostics.Emit(new FrameworkDiagnosticRecord(
                FrameworkDiagnosticSeverity.Warning,
                "gf.project_default.release.sensitive_probe",
                "GF-PROJECT-DEFAULT",
                "Sensitive probe",
                "Save payload and local AI content must not escape.",
                actions: null,
                new Dictionary<string, string>
                {
                    ["absolute_path"] = "/Users/example/private/save.json",
                    ["save_payload"] = "player-secret-save-content",
                    ["local_ai_content"] = ".codex prompt history"
                },
                ["ADR-0016"],
                ["TR-systems-index-017"],
                CapturedAtUtc,
                blocksBoot: false,
                FrameworkDiagnosticAudience.Developer));

            var storedSensitiveProbe = diagnostics.Recent()
                .Single(item => item.Code == "gf.project_default.release.sensitive_probe");
            var storedProbeText = string.Join(
                '\n',
                new[] { storedSensitiveProbe.Title, storedSensitiveProbe.Message }
                    .Concat(storedSensitiveProbe.Context.Values)
                    .Concat(storedSensitiveProbe.Actions.SelectMany(action =>
                        new[] { action.Label, action.Description, action.Command, action.DocumentPath }
                            .Where(value => value is not null)!)));
            RejectContains(storedProbeText, "/Users/", "GF-LOG records must redact absolute paths before GF-DEBUG consumes them.");
            RejectContains(storedProbeText, "player-secret-save-content", "GF-LOG records must redact save payload content.");
            RejectContains(storedProbeText, "prompt history", "GF-LOG records must redact local AI content.");

            var probeCaptureCount = 0;
            var source = new ProjectDefaultRuntimeDebugPanelReportSource(
                diagnostics,
                runtime.Context.Services,
                () =>
                {
                    probeCaptureCount++;
                    return null;
                });
            var before = source.CaptureProjectDefaultSnapshot(CapturedAtUtc);

            runtime.TickProcessTimersAsync(TimeSpan.FromMilliseconds(16), CancellationToken.None).GetAwaiter().GetResult();
            runtime.TickProcessTimersAsync(TimeSpan.FromMilliseconds(16), CancellationToken.None).GetAwaiter().GetResult();
            TestAssert.Equal(0, probeCaptureCount);

            var host = new RecordingPanelHost();
            var adapter = ProjectDefaultRuntimeDebugPanelAdapter.FromContext(
                runtime.Context,
                host,
                runtimeProbeSnapshotFactory: () =>
                {
                    probeCaptureCount++;
                    return null;
                });
            var result = adapter.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();

            TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Disabled, result.Status);
            TestAssert.Equal("gf.debug.panel.release_disabled", result.ErrorCode);
            TestAssert.Equal(0, host.OpenCount);
            TestAssert.Equal(1, probeCaptureCount);
            TestAssert.True(result.Report is not null, "Release gate should return only its safe disabled evidence model.");
            var output = string.Join('\n', PublicStrings(result.Report!));
            RejectContains(output, "/Users/", "Release diagnostics must not expose absolute paths.");
            RejectContains(output, "player-secret-save-content", "Release diagnostics must not expose save payloads.");
            RejectContains(output, "prompt history", "Release diagnostics must not expose local AI content.");

            var after = source.CaptureProjectDefaultSnapshot(CapturedAtUtc);
            AssertSnapshotsEquivalent(before, after);

            var captureSource = File.ReadAllText(Path.Combine(
                TestRepository.FindRepositoryRoot(),
                "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
                "ProjectDefaultRuntimeDiagnostics.cs"));
            RejectContains(captureSource, "GetTree(", "Snapshot capture must not traverse the scene tree.");
            RejectContains(captureSource, "GetNodesInGroup", "Snapshot capture must not scan scene groups.");
            RejectContains(captureSource, "_Process(", "Snapshot capture must not be attached to regular frame processing.");
            RejectContains(captureSource, "_PhysicsProcess(", "Snapshot capture must not be attached to physics frame processing.");
        }
        finally
        {
            runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    private static FrameworkRootRuntime CreateReadyProjectDefaultRuntime(
        VersionBuildMode buildMode = VersionBuildMode.Development)
    {
        var resourceAdapter = new ReadyResourceLoadAdapter();
        var extension = new DefaultFlowStartupExtension(
            loadingUiObservability: null,
            loadingVisibilityDelay: null,
            runtimeComposition: ProjectDefaultCompositionTestFactory.Create());
        var runtime = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: [extension],
            configService: new ConfigService(new GeneratedConfigTablesLoader(
                ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot()))),
            versionService: new TestVersionService(buildMode),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog(), resourceAdapter),
            resourceLoadAdapter: resourceAdapter,
            sceneTransitionAdapter: new ReadySceneTransitionAdapter(),
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()));
        runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        runtime.RunPostBootRuntimeDriversAsync(CancellationToken.None).GetAwaiter().GetResult();
        runtime.UpdateInputFrame(1L);
        return runtime;
    }

    private static void AssertSnapshotsEquivalent(
        ProjectDefaultRuntimeHealthSnapshot expected,
        ProjectDefaultRuntimeHealthSnapshot actual)
    {
        TestAssert.Equal(expected.ActiveProcedureId, actual.ActiveProcedureId);
        TestAssert.Equal(expected.ActiveSceneKey, actual.ActiveSceneKey);
        TestAssert.Equal(expected.ActiveLocaleId, actual.ActiveLocaleId);
        TestAssert.Equal(expected.InputSnapshotVersion, actual.InputSnapshotVersion);
        TestAssert.Equal(expected.SettingsReady, actual.SettingsReady);
        TestAssert.Equal(expected.SettingsPersistenceReady, actual.SettingsPersistenceReady);
        TestAssert.Equal(expected.RecentCapabilityOperationCount, actual.RecentCapabilityOperationCount);
        TestAssert.True(expected.AudioGroups.SequenceEqual(actual.AudioGroups), "Snapshot capture must not mutate audio group state.");
        TestAssert.True(expected.Capabilities.SequenceEqual(actual.Capabilities), "Snapshot capture must not mutate capability state.");
    }

    private static void AssertActionable(
        FrameworkDiagnosticRecord diagnostic,
        ProjectDefaultDiagnosticBlockerScope scope,
        bool blocksBoot)
    {
        foreach (var key in new[] { "owner", "expected", "actual", "nextAction", "scope" })
        {
            TestAssert.True(
                diagnostic.Context.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value),
                diagnostic.Code + " should include actionable context field " + key + ".");
        }

        TestAssert.Equal(scope.ToString(), diagnostic.Context["scope"]);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
    }

    private static void RejectProjectDefaultResidue(string value, string label)
    {
        foreach (var token in new[]
                 {
                     "GameFrameworkAtGodot.ProjectDefault",
                     "GameFramework.ProjectDefault",
                     "project_default",
                     "default.bootstrap",
                     "default.config_settings",
                     "default.loading",
                     "default.enter_main"
                 })
        {
            RejectContains(value, token, label + " must not retain " + token + ".");
        }
    }

    private static IEnumerable<string> PublicStrings(RuntimeDebugPanelReport report)
    {
        yield return report.Source;
        foreach (var section in report.Sections)
        {
            yield return section.Title;
            yield return section.Summary;
            foreach (var row in section.Rows)
            {
                yield return row.Label;
                foreach (var value in row.Values)
                {
                    yield return value.DisplayValue;
                }
            }
        }
    }

    private static void RejectContains(string source, string unexpected, string message)
    {
        TestAssert.True(!source.Contains(unexpected, StringComparison.OrdinalIgnoreCase), message);
    }

    private sealed class FailingRequiredCoreService : IFrameworkService
    {
        public string ServiceName => "GF-TEST-REQUIRED";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Expected test failure.");
        }

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class RecordingPanelHost : IProjectDefaultRuntimeDebugPanelHost
    {
        public string HostName => "test.story005.release";

        public int ActivePanelCount => 0;

        public int OpenCount { get; private set; }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
            Guid panelId,
            string panelTitle,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            OpenCount++;
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Opened());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
            Guid panelId,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken) =>
            Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(
            Guid panelId,
            CancellationToken cancellationToken) =>
            Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class ReadyResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.story005.resource";

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new object()));
        }
    }

    private sealed class ReadySceneTransitionAdapter : ISceneTransitionAdapter
    {
        public string AdapterName => "test.story005.scene";

        public Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(SceneTransitionAdapterResult.Completed(
                request.SceneKey,
                "Story 005 deterministic scene transition completed.",
                transitionClaimed: true));
        }
    }
}
