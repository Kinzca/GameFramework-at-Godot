using System.Globalization;
using System.Text;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ProjectDefaultStartupChainWiringTests
{
    public static void StartupChainUsesOneProcedureGraphAndConfiguredSceneRequests()
    {
        var withLoading = CreateHarness(CreateStartupConfig(useLoadingScene: true));
        var withLoadingProcedureIds = RunAndCaptureProcedureIds(withLoading);
        withLoading.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        AssertSequence(
            withLoadingProcedureIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);
        AssertSequence(
            withLoading.SceneAdapter.Requests.Select(request => request.SceneKey).ToArray(),
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            DefaultStartupSettingsKeys.DefaultMainSceneKey);
        TestAssert.Equal(
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            withLoading.Runtime.GetService<ISceneService>().ActiveSceneKey);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, withLoading.Runtime.GetService<IProcedureService>().CurrentProcedureId);

        var withoutLoading = CreateHarness(CreateStartupConfig(useLoadingScene: false));
        var withoutLoadingProcedureIds = RunAndCaptureProcedureIds(withoutLoading);
        AssertSequence(
            withoutLoading.SceneAdapter.Requests.Select(request => request.SceneKey).ToArray(),
            DefaultStartupSettingsKeys.DefaultMainSceneKey);
        AssertSequence(
            withoutLoadingProcedureIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);

        var projectDefaultIds = withoutLoading.Runtime.GetService<IProcedureService>().Procedures
            .Where(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault)
            .Select(descriptor => descriptor.ProcedureId)
            .ToArray();
        AssertSequence(
            projectDefaultIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);
        TestAssert.True(
            projectDefaultIds.All(id => !id.Contains("sample", StringComparison.OrdinalIgnoreCase) && !id.Contains("gameplay", StringComparison.OrdinalIgnoreCase)),
            "The Project Default startup graph must not register SampleLevel or gameplay branches.");
    }

    public static void StartupChainUsesConfigResourceSceneAndUiContractsOnly()
    {
        var config = new StartupConfigService(CreateStartupConfig(useLoadingScene: true));
        var harness = CreateHarness(config.StartupConfig, config);
        RunToMain(harness);

        TestAssert.True(
            config.RequestedTableTypes.SequenceEqual([typeof(cfg.ProjectDefault.StartupConfig)]),
            "The startup chain should read the generated startup table once through IConfigService.");
        AssertSequence(
            harness.ResourceAdapter.Requests.Select(request => request.ResourceKey).ToArray(),
            DefaultStartupSettingsKeys.DefaultLoadingUiKey,
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            DefaultStartupSettingsKeys.DefaultMainSceneKey);
        TestAssert.Equal(1, harness.UiHost.OpenRequests.Count);
        TestAssert.Equal(1, harness.UiHost.CloseRequests.Count);
        TestAssert.True(typeof(IDefaultLoadingStatusSink).IsAssignableFrom(typeof(GodotLoadingUiAdapter)), "Godot Loading UI must implement the adapter-neutral status sink.");
        TestAssert.True(typeof(IDefaultLoadingStatusSink).IsAssignableFrom(typeof(FairyGuiUiFormAdapter)), "The selected FairyGUI UIForm adapter must implement the same status sink.");

        var source = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs") +
            ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultStartupSettingsProcedure.cs");
        RejectContains(source, "ResourceLoader");
        RejectContains(source, "SceneTree");
        RejectContains(source, "ChangeSceneTo");
        RejectContains(source, "res://");
        RequireContains(source, "IConfigService");
        RequireContains(source, "ProcedureSceneRequestBoundary");
        RequireContains(source, "IDefaultLoadingStatusSink");
    }

    public static void LoadingProgressIsZeroSixtyFiveHundredBeforeCloseAndDoesNotRepeat()
    {
        var harness = CreateHarness(CreateStartupConfig(useLoadingScene: true));
        harness.UiHost.ProcedureIdProvider = () => harness.Runtime.GetService<IProcedureService>().CurrentProcedureId;
        harness.UiHost.ActiveSceneKeyProvider = () => harness.Runtime.GetService<ISceneService>().ActiveSceneKey;

        RunToMain(harness);
        harness.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();

        AssertSequence(
            harness.UiService.LoadingStatusHistory.Select(model => model.ProgressPercent ?? -1).ToArray(),
            0,
            65,
            100);
        AssertSequence(
            harness.UiHost.BoundSnapshots.Select(snapshot => (int)Math.Round(snapshot.Progress * 100, MidpointRounding.AwayFromZero)).ToArray(),
            0,
            65,
            100);
        AssertSequence(
            harness.EventOrder,
            "ui:open",
            "ui:progress:0",
            "scene:" + DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            "ui:progress:65",
            "scene:" + DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "ui:progress:100",
            "ui:close");
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, harness.UiHost.ProcedureIdAtHundredPercent);
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, harness.UiHost.ProcedureIdAtClose);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, harness.UiHost.ActiveSceneKeyAtClose);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, harness.Runtime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.Equal(1, harness.UiHost.CloseRequests.Count);

        var delayed = CreateHarness(
            CreateStartupConfig(useLoadingScene: true),
            blockedSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        delayed.Runtime.BootAsync().GetAwaiter().GetResult();
        var delayedDriver = delayed.Runtime.RunPostBootRuntimeDriversAsync();
        delayed.SceneAdapter.WaitUntilBlocked();

        TestAssert.Equal(
            DefaultFlowProcedureIds.Loading,
            delayed.Runtime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.Equal(
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            delayed.Runtime.GetService<ISceneService>().ActiveSceneKey);
        AssertSequence(
            delayed.UiService.LoadingStatusHistory.Select(model => model.ProgressPercent ?? -1).ToArray(),
            0,
            65);

        delayed.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        delayed.SceneAdapter.ReleaseBlocked();
        delayed.SceneAdapter.ReleaseBlocked();
        delayedDriver.GetAwaiter().GetResult();

        AssertSequence(
            delayed.UiService.LoadingStatusHistory.Select(model => model.ProgressPercent ?? -1).ToArray(),
            0,
            65,
            100);
        TestAssert.Equal(1, delayed.UiHost.CloseRequests.Count);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, delayed.Runtime.GetService<IProcedureService>().CurrentProcedureId);
    }

    public static void StartupFailuresAreNonBlockingDiagnosticsAndNeverEnterFailedProcedure()
    {
        var missingConfig = CreateHarness(startupConfig: null, new StartupConfigService(startupConfig: null));
        missingConfig.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => missingConfig.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            missingConfig,
            "GF-CONFIG",
            DefaultStartupSettingsKeys.StartupTableKey,
            "config");

        var emptyMain = CreateHarness(CreateStartupConfig(mainSceneKey: string.Empty, useLoadingScene: false));
        emptyMain.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => emptyMain.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(emptyMain, "GF-CONFIG", "<empty>", "config");

        var unsafeMain = CreateHarness(CreateStartupConfig(mainSceneKey: "res://private/main.tscn", useLoadingScene: false));
        unsafeMain.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => unsafeMain.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(unsafeMain, "GF-CONFIG", "[redacted]", "config");

        var unknownMain = CreateHarness(CreateStartupConfig(mainSceneKey: "scene.default.unknown", useLoadingScene: false));
        unknownMain.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => unknownMain.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(unknownMain, "GF-RESOURCE", "scene.default.unknown", "main_scene");

        var sceneFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: false),
            failedSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        sceneFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => sceneFailure.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            sceneFailure,
            "GF-SCENE",
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "main_scene");

        var loadingSceneFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: true),
            failedSceneKey: DefaultStartupSettingsKeys.DefaultLoadingSceneKey);
        loadingSceneFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => loadingSceneFailure.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            loadingSceneFailure,
            "GF-SCENE",
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            "loading_scene");

        var resourceFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: false),
            failedResourceKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        resourceFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => resourceFailure.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            resourceFailure,
            "GF-RESOURCE",
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "main_scene");

        var loadingResourceFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: true),
            failedResourceKey: DefaultStartupSettingsKeys.DefaultLoadingSceneKey);
        loadingResourceFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => loadingResourceFailure.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            loadingResourceFailure,
            "GF-RESOURCE",
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            "loading_scene");

        var resourceException = CreateHarness(
            CreateStartupConfig(useLoadingScene: false),
            exceptionResourceKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        resourceException.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => resourceException.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            resourceException,
            "GF-RESOURCE",
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "main_scene");

        var sceneException = CreateHarness(
            CreateStartupConfig(useLoadingScene: false),
            exceptionSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        sceneException.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => sceneException.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        AssertFailure(
            sceneException,
            "GF-SCENE",
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "main_scene");

        var delayedFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: true),
            failedSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey,
            blockedSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        delayedFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        var delayedFailureDriver = delayedFailure.Runtime.RunPostBootRuntimeDriversAsync();
        delayedFailure.SceneAdapter.WaitUntilBlocked();
        delayedFailure.SceneAdapter.ReleaseBlocked();
        delayedFailure.SceneAdapter.ReleaseBlocked();
        TestAssert.Throws<InvalidOperationException>(() => delayedFailureDriver.GetAwaiter().GetResult());
        AssertFailure(
            delayedFailure,
            "GF-SCENE",
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            "main_scene");
        AssertSequence(
            delayedFailure.UiService.LoadingStatusHistory.Select(model => model.ProgressPercent ?? -1).ToArray(),
            0,
            65);
        TestAssert.Equal(1, delayedFailure.UiHost.CloseRequests.Count);

        var closeFailure = CreateHarness(
            CreateStartupConfig(useLoadingScene: false),
            failLoadingClose: true);
        closeFailure.Runtime.BootAsync().GetAwaiter().GetResult();
        TestAssert.Throws<InvalidOperationException>(() => closeFailure.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult());
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, closeFailure.Runtime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, closeFailure.Runtime.GetService<ISceneService>().ActiveSceneKey);
        TestAssert.Equal(1, closeFailure.UiHost.ActiveConnectionCount);
        TestAssert.True(
            closeFailure.Runtime.GetService<IDiagnosticsService>().Recent().Any(record =>
                record.Code == "gf.ui.loading.test_close_failed" && !record.BlocksBoot),
            "Loading close failure should remain diagnosable without reporting EnterMain completion.");

        var canceled = CreateHarness(
            CreateStartupConfig(useLoadingScene: true),
            blockedSceneKey: DefaultStartupSettingsKeys.DefaultMainSceneKey);
        canceled.Runtime.BootAsync().GetAwaiter().GetResult();
        using var cancellation = new CancellationTokenSource();
        var canceledDriver = canceled.Runtime.RunPostBootRuntimeDriversAsync(cancellation.Token);
        canceled.SceneAdapter.WaitUntilBlocked();
        cancellation.Cancel();
        TestAssert.Throws<OperationCanceledException>(() => canceledDriver.GetAwaiter().GetResult());
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, canceled.Runtime.GetService<IProcedureService>().CurrentProcedureId);
        TestAssert.Equal(1, canceled.UiHost.CloseRequests.Count);
        TestAssert.Equal(0, canceled.UiHost.ActiveConnectionCount);
    }

    private static RuntimeHarness CreateHarness(
        cfg.ProjectDefault.StartupConfig? startupConfig,
        StartupConfigService? configService = null,
        string? failedSceneKey = null,
        string? blockedSceneKey = null,
        string? exceptionSceneKey = null,
        string? failedResourceKey = null,
        string? exceptionResourceKey = null,
        bool failLoadingClose = false)
    {
        var events = new List<string>();
        var uiHost = new RecordingLoadingUiHost(events) { FailClose = failLoadingClose };
        var uiService = new GodotLoadingUiAdapter(uiHost, instanceIdFactory: () => Guid.Parse("91919191-9191-9191-9191-919191919191"));
        var resourceAdapter = new RecordingResourceAdapter(failedResourceKey, exceptionResourceKey);
        var sceneAdapter = new RecordingSceneAdapter(events, failedSceneKey, blockedSceneKey, exceptionSceneKey);
        var extension = new DefaultFlowStartupExtension(
            new DefaultLoadingUiObservabilityOptions(TimeSpan.Zero, acceptedRiskReason: "deterministic integration test"),
            new NoDelay(),
            runtimeComposition: ProjectDefaultCompositionTestFactory.Create(uiService));
        var runtime = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: [extension],
            configService: configService ?? new StartupConfigService(startupConfig),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog(), resourceAdapter),
            resourceLoadAdapter: resourceAdapter,
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()),
            sceneTransitionAdapter: sceneAdapter,
            uiService: uiService);
        return new RuntimeHarness(runtime, uiService, uiHost, resourceAdapter, sceneAdapter, events);
    }

    private static void RunToMain(RuntimeHarness harness)
    {
        harness.Runtime.BootAsync().GetAwaiter().GetResult();
        harness.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.Booted, harness.Runtime.BootState);
    }

    private static string[] RunAndCaptureProcedureIds(RuntimeHarness harness)
    {
        harness.Runtime.BootAsync().GetAwaiter().GetResult();
        var procedure = harness.Runtime.GetService<IProcedureService>();
        var ids = new List<string> { procedure.CurrentProcedureId };
        using var subscription = harness.Runtime.GetService<IEventBus>().Subscribe<ProcedureChangedEvent>(
            new object(),
            evt => ids.Add(evt.ToProcedureId),
            new EventSubscriptionOptions(diagnosticName: "story-002-procedure-order"));
        harness.Runtime.RunPostBootRuntimeDriversAsync().GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.Booted, harness.Runtime.BootState);
        return ids.ToArray();
    }

    private static void AssertFailure(
        RuntimeHarness harness,
        string systemId,
        string stableKey,
        string failureStage)
    {
        var procedure = harness.Runtime.GetService<IProcedureService>();
        var scene = harness.Runtime.GetService<ISceneService>();
        var diagnostic = harness.Runtime.GetService<IDiagnosticsService>().Recent()
            .Last(record =>
                record.SystemId == systemId &&
                record.Context.TryGetValue("failure_stage", out var stage) &&
                string.Equals(stage, failureStage, StringComparison.Ordinal));

        TestAssert.Equal(FrameworkBootState.Booted, harness.Runtime.BootState);
        TestAssert.Equal(stableKey, diagnostic.Context["stable_key"]);
        TestAssert.True(!diagnostic.BlocksBoot, "Project Default startup failure must not become a Core boot failure.");
        TestAssert.True(!string.Equals(DefaultFlowProcedureIds.EnterMain, procedure.CurrentProcedureId, StringComparison.Ordinal), "Failed startup must not enter main.");
        TestAssert.True(!procedure.Procedures.Any(descriptor => descriptor.ProcedureId == "default.failed"), "Failed is a diagnostic result, not a registered Procedure.");
        TestAssert.True(!string.Equals(DefaultStartupSettingsKeys.DefaultMainSceneKey, scene.ActiveSceneKey, StringComparison.Ordinal), "Failed startup must not report MainMenu active.");
    }

    private static cfg.ProjectDefault.StartupConfig CreateStartupConfig(
        string mainSceneKey = DefaultStartupSettingsKeys.DefaultMainSceneKey,
        bool useLoadingScene = true)
    {
        using var stream = new MemoryStream();
        WriteSize(stream, 1);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultConfigId);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultLoadingSceneKey);
        WriteString(stream, mainSceneKey);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultLoadingUiKey);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultLocaleKey);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultAdapterProfile);
        WriteString(stream, DefaultStartupSettingsKeys.DefaultStartupProcedureId);
        stream.WriteByte(useLoadingScene ? (byte)1 : (byte)0);
        return new cfg.ProjectDefault.StartupConfig(new Luban.ByteBuf(stream.ToArray()));
    }

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteSize(stream, bytes.Length);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void WriteSize(Stream stream, int value)
    {
        if (value < 0x80)
        {
            stream.WriteByte((byte)value);
            return;
        }

        throw new ArgumentOutOfRangeException(nameof(value), "Test fixture strings must fit one-byte Luban sizes.");
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string value, string expected)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), "Expected source marker: " + expected);
    }

    private static void RejectContains(string value, string rejected)
    {
        TestAssert.True(!value.Contains(rejected, StringComparison.Ordinal), "Forbidden source marker: " + rejected);
    }

    private static void AssertSequence<T>(IReadOnlyList<T> actual, params T[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private sealed record RuntimeHarness(
        FrameworkRootRuntime Runtime,
        GodotLoadingUiAdapter UiService,
        RecordingLoadingUiHost UiHost,
        RecordingResourceAdapter ResourceAdapter,
        RecordingSceneAdapter SceneAdapter,
        List<string> EventOrder);

    private sealed class StartupConfigService : IConfigService
    {
        public StartupConfigService(cfg.ProjectDefault.StartupConfig? startupConfig)
        {
            StartupConfig = startupConfig;
        }

        public cfg.ProjectDefault.StartupConfig? StartupConfig { get; }

        public string ServiceName => "GF-CONFIG";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public bool IsLoaded => true;

        public ConfigSnapshotInfo SnapshotInfo => ConfigSnapshotInfo.Empty;

        public List<Type> RequestedTableTypes { get; } = [];

        public TTable GetTable<TTable>() where TTable : class
        {
            return TryGetTable<TTable>(out var table)
                ? table
                : throw new KeyNotFoundException(typeof(TTable).FullName);
        }

        public bool TryGetTable<TTable>(out TTable table) where TTable : class
        {
            RequestedTableTypes.Add(typeof(TTable));
            if (StartupConfig is not null && typeof(TTable) == typeof(cfg.ProjectDefault.StartupConfig))
            {
                table = (TTable)(object)StartupConfig;
                return true;
            }

            table = null!;
            return false;
        }

        public TRow GetRow<TRow>(string tableKey, string rowKey) where TRow : class =>
            throw new KeyNotFoundException(tableKey + "/" + rowKey);

        public bool TryGetRow<TRow>(string tableKey, string rowKey, out TRow row) where TRow : class
        {
            row = null!;
            return false;
        }

        public Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(ConfigReloadResult.Success(SnapshotInfo));

        public ConfigValidationReport Validate() => ConfigValidationReport.Success();

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class RecordingResourceAdapter : IResourceLoadAdapter
    {
        private readonly string? _failedResourceKey;
        private readonly string? _exceptionResourceKey;

        public RecordingResourceAdapter(string? failedResourceKey, string? exceptionResourceKey)
        {
            _failedResourceKey = failedResourceKey;
            _exceptionResourceKey = exceptionResourceKey;
        }

        public string AdapterName => "test.story002.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(ResourceLoadAdapterRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            if (string.Equals(request.ResourceKey, _exceptionResourceKey, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Story 002 forced resource adapter exception.");
            }

            if (string.Equals(request.ResourceKey, _failedResourceKey, StringComparison.Ordinal))
            {
                return Task.FromResult(ResourceLoadAdapterResult.Failed(
                    "gf.resource.load.test_failed",
                    "Story 002 forced resource adapter failure."));
            }

            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new LoadedResource(request.ResourceKey)));
        }
    }

    private sealed class RecordingSceneAdapter : ISceneTransitionAdapter
    {
        private readonly List<string> _events;
        private readonly string? _failedSceneKey;
        private readonly string? _blockedSceneKey;
        private readonly string? _exceptionSceneKey;
        private readonly TaskCompletionSource _blockedEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _blockedRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public RecordingSceneAdapter(
            List<string> events,
            string? failedSceneKey,
            string? blockedSceneKey,
            string? exceptionSceneKey)
        {
            _events = events;
            _failedSceneKey = failedSceneKey;
            _blockedSceneKey = blockedSceneKey;
            _exceptionSceneKey = exceptionSceneKey;
        }

        public string AdapterName => "test.story002.scene";

        public List<SceneTransitionAdapterRequest> Requests { get; } = [];

        public async Task<SceneTransitionAdapterResult> ChangeSceneAsync(
            SceneTransitionAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            _events.Add("scene:" + request.SceneKey);
            if (string.Equals(request.SceneKey, _exceptionSceneKey, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Story 002 forced scene adapter exception.");
            }

            if (string.Equals(request.SceneKey, _blockedSceneKey, StringComparison.Ordinal))
            {
                _blockedEntered.TrySetResult();
                await _blockedRelease.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return string.Equals(request.SceneKey, _failedSceneKey, StringComparison.Ordinal)
                ? SceneTransitionAdapterResult.Failed(request.SceneKey, "gf.scene.transition.test_failed", "Story 002 forced scene failure.")
                : SceneTransitionAdapterResult.Completed(request.SceneKey, "Story 002 scene transition completed.", transitionClaimed: true);
        }

        public void WaitUntilBlocked()
        {
            _blockedEntered.Task.GetAwaiter().GetResult();
        }

        public void ReleaseBlocked()
        {
            _blockedRelease.TrySetResult();
        }
    }

    private sealed class RecordingLoadingUiHost : IGodotLoadingUiSurfaceHost
    {
        private readonly List<string> _events;
        private readonly HashSet<Guid> _openIds = [];

        public RecordingLoadingUiHost(List<string> events)
        {
            _events = events;
        }

        public string HostName => "test.story002.loading";

        public int ActiveConnectionCount => _openIds.Count;

        public bool FailClose { get; init; }

        public Func<string?>? ProcedureIdProvider { get; set; }

        public Func<string?>? ActiveSceneKeyProvider { get; set; }

        public string? ProcedureIdAtHundredPercent { get; private set; }

        public string? ProcedureIdAtClose { get; private set; }

        public string? ActiveSceneKeyAtClose { get; private set; }

        public List<UiHandle> OpenRequests { get; } = [];

        public List<GodotLoadingUiStatusSnapshot> BoundSnapshots { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(UiHandle handle, object loadedResource, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = loadedResource;
            OpenRequests.Add(handle);
            _openIds.Add(handle.InstanceId);
            _events.Add("ui:open");
            return Task.FromResult(GodotLoadingUiSurfaceResult.Opened());
        }

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(UiHandle handle, GodotLoadingUiStatusSnapshot snapshot, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openIds.Contains(handle.InstanceId))
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
            }

            BoundSnapshots.Add(snapshot);
            var percent = (int)Math.Round(snapshot.Progress * 100, MidpointRounding.AwayFromZero);
            _events.Add("ui:progress:" + percent.ToString(CultureInfo.InvariantCulture));
            if (percent == 100)
            {
                ProcedureIdAtHundredPercent = ProcedureIdProvider?.Invoke();
            }

            return Task.FromResult(GodotLoadingUiSurfaceResult.Bound());
        }

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            ProcedureIdAtClose = ProcedureIdProvider?.Invoke();
            ActiveSceneKeyAtClose = ActiveSceneKeyProvider?.Invoke();
            _events.Add("ui:close");
            if (FailClose)
            {
                return Task.FromResult(GodotLoadingUiSurfaceResult.Failed(
                    "gf.ui.loading.test_close_failed",
                    "Story 002 forced Loading close failure."));
            }

            return Task.FromResult(_openIds.Remove(handle.InstanceId)
                ? GodotLoadingUiSurfaceResult.Closed()
                : GodotLoadingUiSurfaceResult.UnknownInstance());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            _openIds.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class NoDelay : IDefaultLoadingVisibilityDelay
    {
        public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = duration;
            return Task.CompletedTask;
        }
    }

    private sealed record LoadedResource(string ResourceKey);
}
