using System.Text;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class DefaultFlowConfigStartupTests
{
    private static readonly string[] ForbiddenDefaultFlowSourceTokens =
    [
        "ISettingsService",
        "DefaultStartupSettingsKeys.MainSceneKey",
        "DefaultStartupSettingsKeys.LocaleKey",
        "DefaultStartupSettingsKeys.AdapterProfile",
        "res://",
        "SceneTree",
        "ResourceLoader",
        "PackedScene",
        "ChangeSceneToFile",
        "ChangeSceneToPacked"
    ];

    public static void DefaultFlowGraphRequiresConfigServiceForStartupConfigPhase()
    {
        var graph = DefaultFlowProcedureGraph.CreateDefault();
        var descriptor = graph.Descriptors.Single(step => step.ProcedureId == DefaultFlowProcedureIds.ConfigSettings);

        TestAssert.Equal(2, descriptor.RequiredServices.Count);
        TestAssert.Equal(typeof(IConfigService), descriptor.RequiredServices[0]);
        TestAssert.Equal(typeof(IDefaultStartupSettingsState), descriptor.RequiredServices[1]);
        TestAssert.True(!descriptor.RequiredServices.Contains(typeof(ISettingsService)), "Default Flow config phase must not require GF-SETTINGS for Luban-owned startup config.");
    }

    public static void ConfigPhaseReadsGeneratedStartupConfigThroughConfigService()
    {
        var config = TrackingConfigService.Loaded(CreateStartupConfig());

        var result = RunConfigPhase(config, out var diagnostics);

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.True(config.RequestedTableTypes.Contains(typeof(cfg.ProjectDefault.StartupConfig)), "Startup phase should read the generated StartupConfig table through IConfigService.");
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Code.StartsWith("gf.default_flow.config.", StringComparison.Ordinal) &&
                record.Severity == FrameworkDiagnosticSeverity.Error),
            "Valid generated startup config should not emit GF-DEFAULT-FLOW config errors.");
    }

    public static void ConfigPhaseRecordsGeneratedStartupSettingsState()
    {
        var config = TrackingConfigService.Loaded(CreateStartupConfig(
            loadingSceneKey: "scene.custom.loading",
            mainMenuSceneKey: "scene.custom.main_menu",
            loadingUiKey: "ui.custom.loading",
            localeKey: "locale.en_us",
            adapterProfile: "adapter.remote",
            startupProcedureId: "project.startup",
            useLoadingScene: false));
        var state = new DefaultStartupSettingsState();

        var result = RunConfigPhase(config, out _, state);

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.True(state.HasSettings, "Config phase should record generated startup settings for later default-flow phases.");
        TestAssert.True(state.Current is not null, "Recorded startup settings should be observable through the Project Default state service.");
        var current = state.Current!;
        TestAssert.Equal("scene.custom.main_menu", current.MainSceneKey);
        TestAssert.Equal("scene.custom.loading", current.LoadingSceneKey);
        TestAssert.Equal("ui.custom.loading", current.LoadingUiKey);
        TestAssert.Equal("locale.en_us", current.LocaleKey);
        TestAssert.Equal("adapter.remote", current.AdapterProfile);
        TestAssert.Equal("project.startup", current.StartupProcedureId);
        TestAssert.True(!current.UseLoadingScene, "Generated use_loading_scene=false should be preserved in startup state.");
    }

    public static void GeneratedStartupConfigValuesDriveDefaultFlowBoundary()
    {
        var config = TrackingConfigService.Loaded(CreateStartupConfig(
            loadingSceneKey: "scene.custom.loading",
            mainMenuSceneKey: "scene.custom.main_menu",
            loadingUiKey: "ui.custom.loading",
            localeKey: "locale.en_us",
            adapterProfile: "adapter.remote",
            startupProcedureId: "project.startup",
            useLoadingScene: false));
        var diagnostics = new BufferedFrameworkDiagnostics();

        var startup = DefaultStartupSettingsReader.Read(config, diagnostics);

        TestAssert.Equal("scene.custom.main_menu", startup.MainSceneKey);
        TestAssert.Equal("scene.custom.loading", startup.LoadingSceneKey);
        TestAssert.Equal("ui.custom.loading", startup.LoadingUiKey);
        TestAssert.Equal("locale.en_us", startup.LocaleKey);
        TestAssert.Equal("adapter.remote", startup.AdapterProfile);
        TestAssert.Equal("project.startup", startup.StartupProcedureId);
        TestAssert.True(!startup.UseLoadingScene, "Generated use_loading_scene=false should remain visible as a plain startup value.");
    }

    public static void DefaultStartupSettingsRejectsInvalidStartupProcedureId()
    {
        var exception = CaptureThrows<ArgumentException>(() => new DefaultStartupSettings(
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            DefaultStartupSettingsKeys.DefaultLoadingUiKey,
            DefaultStartupSettingsKeys.DefaultLocaleKey,
            DefaultStartupSettingsKeys.DefaultAdapterProfile,
            "Bad Procedure Id",
            useLoadingScene: true));

        TestAssert.Equal("startupProcedureId", exception.ParamName);
    }

    public static void MissingStartupConfigFailsProjectDefaultPathWithoutSettingsFallback()
    {
        var config = TrackingConfigService.LoadedWithoutStartupTable();

        var result = RunConfigPhase(config, out var diagnostics);

        TestAssert.True(!result.Succeeded, "Missing Project Default StartupConfig should fail the Project Default config phase.");
        TestAssert.Equal("gf.procedure.enter_failed", result.DiagnosticCode);
        var diagnostic = diagnostics.Records.Single(record => record.Code == DefaultStartupSettingsReader.MissingStartupConfigCode);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Project Default startup config failure must not claim Core-only boot is blocked.");
        TestAssert.Equal(DefaultStartupSettingsKeys.StartupTableKey, diagnostic.Context["table_key"]);
        TestAssert.Equal("cfg.ProjectDefault.StartupConfig", diagnostic.Context["table_type"]);
        TestAssert.True(diagnostic.Actions.Any(action => action.Command == "bash Luban/gen_client_bin.sh"), "Missing config diagnostic should point at Luban generation.");
    }

    public static void InvalidStartupConfigFailsWithActionableDiagnostics()
    {
        var config = TrackingConfigService.Loaded(CreateStartupConfig(
            mainMenuSceneKey: "res://unsafe/MainMenu.tscn",
            startupProcedureId: "Bad Procedure Id"));

        var result = RunConfigPhase(config, out var diagnostics);

        TestAssert.True(!result.Succeeded, "Invalid generated startup config should fail the Project Default config phase.");
        AssertInvalidDiagnostic(
            diagnostics.Records.Single(record => record.Code == DefaultStartupSettingsReader.InvalidMainMenuSceneKeyCode),
            "main_menu_scene_key",
            "[redacted]");
        AssertInvalidDiagnostic(
            diagnostics.Records.Single(record => record.Code == DefaultStartupSettingsReader.InvalidStartupProcedureIdCode),
            "startup_procedure_id",
            "Bad Procedure Id");
        TestAssert.True(
            !diagnostics.Records.Any(record => record.Context.Values.Any(value => value.Contains("/Users/", StringComparison.Ordinal))),
            "Invalid config diagnostics should not leak machine-local paths.");
    }

    public static void ProcedureAndDefaultFlowStayKeyBasedAndAvoidSettingsFallback()
    {
        foreach (var source in DefaultFlowRuntimeSources())
        {
            foreach (var token in ForbiddenDefaultFlowSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"Default Flow runtime should not contain forbidden token `{token}`.");
            }
        }

        var startup = DefaultStartupSettingsReader.Read(
            TrackingConfigService.Loaded(CreateStartupConfig()),
            new BufferedFrameworkDiagnostics());
        TestAssert.True(!startup.MainSceneKey.StartsWith("res://", StringComparison.Ordinal), "Generated startup main scene must remain a stable key, not a raw path.");
        TestAssert.True(!startup.LoadingSceneKey.StartsWith("res://", StringComparison.Ordinal), "Generated startup Loading scene must remain a stable key, not a raw path.");
    }

    public static void EvidenceDocumentsConfigRuntimeBridgeTruthfully()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-4-config-runtime-bridge.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 4 config runtime bridge evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "DefaultFlowConfigStartupTests.cs");
        RequireEvidence(evidence, "ProjectDefault.StartupConfig");
        RequireEvidence(evidence, "IConfigService");
        RequireEvidence(evidence, "ISettingsService");
        RequireEvidence(evidence, "without Settings JSON fallback");
        RequireEvidence(evidence, "| C# runner | PASS |");
        RequireEvidence(evidence, "| Godot editor | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Export | NOT RUN |");
        RequireEvidence(evidence, "S4-05");
        RequireEvidence(evidence, "S4-06");
        RequireEvidence(evidence, "S4-07");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "core-validate");
        RequireEvidence(evidence, "git diff --check");
    }

    private static ProcedureTransitionResult RunConfigPhase(
        IConfigService configService,
        out BufferedFrameworkDiagnostics diagnostics,
        IDefaultStartupSettingsState? startupState = null)
    {
        diagnostics = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        registry.Register<IConfigService>(configService);
        registry.Register<IDefaultStartupSettingsState>(
            startupState ?? new DefaultStartupSettingsState(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false));
        IProcedureService procedureService = new ProcedureService();
        procedureService.InitializeAsync(new FrameworkContext(registry, diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var registration = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
        TestAssert.True(registration.Succeeded, registration.Message);
        procedureService.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        return procedureService
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    private static cfg.ProjectDefault.StartupConfig CreateStartupConfig(
        string configId = "default",
        string loadingSceneKey = "scene.default.loading",
        string mainMenuSceneKey = "scene.default.main_menu",
        string loadingUiKey = "ui.default.loading",
        string localeKey = "locale.zh_cn",
        string adapterProfile = "adapter.local",
        string startupProcedureId = "default.bootstrap",
        bool useLoadingScene = true)
    {
        using var stream = new MemoryStream();
        WriteSize(stream, 1);
        WriteString(stream, configId);
        WriteString(stream, loadingSceneKey);
        WriteString(stream, mainMenuSceneKey);
        WriteString(stream, loadingUiKey);
        WriteString(stream, localeKey);
        WriteString(stream, adapterProfile);
        WriteString(stream, startupProcedureId);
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
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (value < 0x80)
        {
            stream.WriteByte((byte)value);
            return;
        }

        if (value < 0x4000)
        {
            stream.WriteByte((byte)(0x80 | (value >> 8)));
            stream.WriteByte((byte)value);
            return;
        }

        if (value < 0x200000)
        {
            stream.WriteByte((byte)(0xC0 | (value >> 16)));
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)value);
            return;
        }

        stream.WriteByte((byte)(0xE0 | (value >> 24)));
        stream.WriteByte((byte)(value >> 16));
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static IReadOnlyList<string> DefaultFlowRuntimeSources()
    {
        var runtimeRoot = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "packages",
            "project_default",
            "payload",
            "src",
            "GameFramework.ProjectDefault",
            "Runtime");

        return DefaultFlowRuntimeSourceFiles()
            .Select(fileName => Path.Combine(runtimeRoot, fileName))
            .Select(File.ReadAllText)
            .ToArray();
    }

    private static string[] DefaultFlowRuntimeSourceFiles()
    {
        return
        [
            "DefaultFlowProcedureIds.cs",
            "DefaultFlowProcedureStep.cs",
            "DefaultFlowProcedureGraph.cs",
            "DefaultFlowProcedureRegistrar.cs",
            "DefaultFlowProcedure.cs",
            "DefaultStartupSettingsKeys.cs",
            "DefaultStartupSettings.cs",
            "DefaultStartupSettingsReader.cs",
            "DefaultStartupSettingsProcedure.cs",
            "DefaultStartupSettingsState.cs"
        ];
    }

    private static void AssertInvalidDiagnostic(
        FrameworkDiagnosticRecord diagnostic,
        string fieldName,
        string expectedProvidedValue)
    {
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Invalid Project Default generated config must fail Project Default path without blocking Core-only boot.");
        TestAssert.Equal(DefaultFlowProcedureIds.ConfigSettings, diagnostic.Context["phase"]);
        TestAssert.Equal(DefaultStartupSettingsKeys.StartupTableKey, diagnostic.Context["table_key"]);
        TestAssert.Equal(fieldName, diagnostic.Context["field"]);
        TestAssert.Equal(expectedProvidedValue, diagnostic.Context["provided_value"]);
        TestAssert.True(diagnostic.Actions.Count > 0, "Invalid config diagnostic should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0006"), "Invalid config diagnostic should link ADR-0006.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "Invalid config diagnostic should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-006"), "Invalid config diagnostic should link config traceability.");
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

        throw new Exception($"Expected exception {typeof(TException).Name}.");
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should include: {expected}");
    }

    private sealed class TrackingConfigService : IConfigService
    {
        private readonly cfg.ProjectDefault.StartupConfig? _startupConfig;

        private TrackingConfigService(bool isLoaded, cfg.ProjectDefault.StartupConfig? startupConfig)
        {
            IsLoaded = isLoaded;
            _startupConfig = startupConfig;
            SnapshotInfo = isLoaded
                ? new ConfigSnapshotInfo(
                    "test",
                    "test",
                    DateTimeOffset.UnixEpoch,
                    [new ConfigTableDescriptor(DefaultStartupSettingsKeys.StartupTableKey, "cfg.ProjectDefault.StartupConfig", startupConfig is null ? 0 : 1, FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false)])
                : ConfigSnapshotInfo.Empty;
        }

        public string ServiceName => "GF-CONFIG";

        public IReadOnlyList<Type> RequiredServices => Array.Empty<Type>();

        public IReadOnlyList<Type> OptionalServices => Array.Empty<Type>();

        public bool IsLoaded { get; }

        public ConfigSnapshotInfo SnapshotInfo { get; }

        public List<Type> RequestedTableTypes { get; } = [];

        public static TrackingConfigService Loaded(cfg.ProjectDefault.StartupConfig startupConfig)
        {
            return new TrackingConfigService(isLoaded: true, startupConfig);
        }

        public static TrackingConfigService LoadedWithoutStartupTable()
        {
            return new TrackingConfigService(isLoaded: true, startupConfig: null);
        }

        public TTable GetTable<TTable>()
            where TTable : class
        {
            if (TryGetTable<TTable>(out var table))
            {
                return table;
            }

            throw IsLoaded
                ? new KeyNotFoundException("Config table is not loaded: " + typeof(TTable).FullName)
                : new InvalidOperationException("Generated config snapshot is not loaded.");
        }

        public bool TryGetTable<TTable>(out TTable table)
            where TTable : class
        {
            RequestedTableTypes.Add(typeof(TTable));
            if (IsLoaded &&
                _startupConfig is not null &&
                typeof(TTable) == typeof(cfg.ProjectDefault.StartupConfig))
            {
                table = (TTable)(object)_startupConfig;
                return true;
            }

            table = null!;
            return false;
        }

        public TRow GetRow<TRow>(string tableKey, string rowKey)
            where TRow : class
        {
            if (TryGetRow<TRow>(tableKey, rowKey, out var row))
            {
                return row;
            }

            throw new KeyNotFoundException("Config row is not loaded: " + tableKey + "/" + rowKey);
        }

        public bool TryGetRow<TRow>(string tableKey, string rowKey, out TRow row)
            where TRow : class
        {
            if (IsLoaded &&
                _startupConfig is not null &&
                tableKey == DefaultStartupSettingsKeys.StartupTableKey &&
                rowKey == DefaultStartupSettingsKeys.DefaultConfigId &&
                _startupConfig.Data is TRow typedRow)
            {
                row = typedRow;
                return true;
            }

            row = null!;
            return false;
        }

        public Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return IsLoaded
                ? Task.FromResult(ConfigReloadResult.Success(SnapshotInfo))
                : Task.FromResult(ConfigReloadResult.Failure(ConfigValidationReport.Failure(new ConfigValidationIssue(
                    ConfigValidationSeverity.Error,
                    "gf.config.test_unloaded",
                    "Test config service is unloaded."))));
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
