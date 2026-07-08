using GameFrameworkAtGodot.Core;

internal static class ConfigServiceLifecycleDiagnosticsTests
{
    private const string CoreTableKey = "common_config";
    private const string ProjectDefaultTableKey = "projectdefault_startupconfig";
    private const string CoreBytesPath = ConfigGeneratedTableDefinition.GeneratedConfigBinDirectory + CoreTableKey + ".bytes";
    private const string ProjectDefaultBytesPath = ConfigGeneratedTableDefinition.GeneratedConfigBinDirectory + ProjectDefaultTableKey + ".bytes";

    public static void RootRegistersConfigServiceAsRequiredCoreLifecycleService()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var descriptor = Descriptor(root, typeof(IConfigService));
        var config = root.GetService<IConfigService>();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(typeof(ConfigService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "GF-CONFIG should be registered as a required Core lifecycle service.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "GF-CONFIG should initialize after diagnostics is available.");
        TestAssert.True(!descriptor.ReplaceableAdapterSlot, "GF-CONFIG should not be an adapter replacement slot in the root boot path.");
        TestAssert.True(!descriptor.EditorOnly, "GF-CONFIG should be runtime Core, not editor-only.");
        TestAssert.True(config.IsLoaded, "GF-CONFIG should expose a loaded snapshot after successful Core boot.");
    }

    public static void SuccessfulCoreBootExposesGeneratedConfigSnapshot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var config = root.GetService<IConfigService>();
        var startup = config.GetTable<cfg.ProjectDefault.StartupConfig>();
        var startupRow = config.GetRow<cfg.ProjectDefault.DefaultStartupConfig>(ProjectDefaultTableKey, "default");
        var coreDescriptor = config.SnapshotInfo.TableDescriptors.Single(descriptor => descriptor.TableKey == CoreTableKey);
        var projectDefaultDescriptor = config.SnapshotInfo.TableDescriptors.Single(descriptor => descriptor.TableKey == ProjectDefaultTableKey);

        TestAssert.True(config.IsLoaded, "Successful Core boot should keep generated config loaded.");
        TestAssert.Equal("sprint-4.generated-config.v1", config.SnapshotInfo.SchemaVersion);
        TestAssert.Equal(9, config.SnapshotInfo.TableDescriptors.Count);
        TestAssert.Equal(ConfigTableLoadStatus.Loaded, coreDescriptor.LoadStatus);
        TestAssert.Equal(FrameworkPackageCategory.Core, coreDescriptor.Category);
        TestAssert.True(coreDescriptor.RequiredForCoreBoot, "common_config should be the required Core GF-CONFIG boot table.");
        TestAssert.Equal(ConfigTableLoadStatus.Loaded, projectDefaultDescriptor.LoadStatus);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, projectDefaultDescriptor.Category);
        TestAssert.True(!projectDefaultDescriptor.RequiredForCoreBoot, "Project Default startup config must not become a Core-only boot blocker.");
        TestAssert.Equal("default", startup.ConfigId);
        TestAssert.Equal("scene.default.loading", startup.LoadingSceneKey);
        TestAssert.Equal("scene.default.main_menu", startup.MainMenuSceneKey);
        TestAssert.Equal("scene.default.main_menu", startupRow.MainMenuSceneKey);
        TestAssert.True(config.Validate().Succeeded, "Loaded generated config snapshot should validate successfully.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.ShutDown, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IConfigService)).State);
        TestAssert.True(!config.IsLoaded, "Framework shutdown should clear the active generated config snapshot.");
        TestAssert.True(!config.TryGetTable<cfg.ProjectDefault.StartupConfig>(out _), "Shutdown config should not expose generated tables.");
    }

    public static void RequiredCoreConfigFailureBlocksBootAndEmitsDiagnostics()
    {
        using var fixture = GeneratedConfigFixture.Create();
        fixture.Delete(CoreBytesPath);
        var root = CreateRoot(fixture.Root, DefinitionsWithCoreConfigRequired());

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync(CancellationToken.None).GetAwaiter().GetResult());
        var descriptor = Descriptor(root, typeof(IConfigService));
        var config = root.GetService<IConfigService>();
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var configDiagnostic = diagnostics.Single(record => record.Code == "gf.config.generated_bytes_missing");
        var serviceDiagnostic = diagnostics.Single(record => record.Code == "gf.services.initialization_failed" &&
            record.Context["service_type"].Contains(nameof(IConfigService), StringComparison.Ordinal));

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Failed, descriptor.State);
        TestAssert.True(!config.IsLoaded, "Failed required config initialization must leave GF-CONFIG unloaded.");
        TestAssert.True(!config.TryGetTable<cfg.Common.Config>(out _), "Failed required config initialization must not expose partial core tables.");
        AssertConfigDiagnostic(
            configDiagnostic,
            CoreTableKey,
            CoreBytesPath,
            FrameworkPackageCategory.Core,
            FrameworkDiagnosticSeverity.Error,
            requiredForCoreBoot: true,
            blocksBoot: true);
        TestAssert.True(serviceDiagnostic.BlocksBoot, "Service initialization diagnostics should block boot for required GF-CONFIG failures.");
        TestAssert.True(diagnostics.Any(record => record.Code == "gf.boot.boot_failed" && record.BlocksBoot), "Root boot failure should remain visible after required config failure.");
    }

    public static void ProjectDefaultConfigFailureDoesNotBlockCoreOnlyBoot()
    {
        using var fixture = GeneratedConfigFixture.Create();
        fixture.Delete(ProjectDefaultBytesPath);
        var root = CreateRoot(fixture.Root, ConfigGeneratedTablesLoadOptions.DefaultTableDefinitions);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var config = root.GetService<IConfigService>();
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var diagnostic = diagnostics.Single(record => record.Code == "gf.config.generated_bytes_missing");
        var coreDescriptor = config.SnapshotInfo.TableDescriptors.Single(descriptor => descriptor.TableKey == CoreTableKey);
        var projectDefaultDescriptor = config.SnapshotInfo.TableDescriptors.Single(descriptor => descriptor.TableKey == ProjectDefaultTableKey);

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IConfigService)).State);
        TestAssert.True(config.IsLoaded, "Non-Core generated config failure should keep required Core config loaded.");
        TestAssert.True(config.TryGetTable<cfg.Common.Config>(out _), "Core common_config should stay available when only Project Default bytes are missing.");
        TestAssert.True(!config.TryGetTable<cfg.ProjectDefault.StartupConfig>(out _), "Missing Project Default bytes should not expose partial startup config.");
        TestAssert.Throws<KeyNotFoundException>(() => config.GetTable<cfg.ProjectDefault.StartupConfig>());
        TestAssert.Equal(ConfigTableLoadStatus.Loaded, coreDescriptor.LoadStatus);
        TestAssert.Equal(ConfigTableLoadStatus.Missing, projectDefaultDescriptor.LoadStatus);
        AssertConfigDiagnostic(
            diagnostic,
            ProjectDefaultTableKey,
            ProjectDefaultBytesPath,
            FrameworkPackageCategory.ProjectDefault,
            FrameworkDiagnosticSeverity.Warning,
            requiredForCoreBoot: false,
            blocksBoot: false);
        TestAssert.True(!diagnostics.Any(record => record.SystemId == "GF-CONFIG" && record.BlocksBoot), "Project Default config diagnostics must not accidentally block Core-only boot.");
        TestAssert.True(diagnostics.Any(record => record.Code == "gf.boot.booted"), "Core-only boot should still complete when only Project Default config bytes are missing.");
    }

    public static void DownstreamFailureRollsBackLoadedConfigSnapshot()
    {
        using var fixture = GeneratedConfigFixture.Create();
        var context = new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
        context.Services.Register<IAfterConfigFailureProbe>(
            new FailingAfterConfigService(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var config = CreateConfigService(fixture.Root, ConfigGeneratedTablesLoadOptions.DefaultTableDefinitions);
        var root = new FrameworkRootRuntime(context, configService: config);

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync(CancellationToken.None).GetAwaiter().GetResult());
        var configDescriptor = Descriptor(root, typeof(IConfigService));
        var failingDescriptor = Descriptor(root, typeof(IAfterConfigFailureProbe));
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var failureDiagnostic = diagnostics.Single(record => record.Code == "gf.services.initialization_failed" &&
            record.Context["service_name"] == "GF-CONFIG-ROLLBACK-PROBE");

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, configDescriptor.State);
        TestAssert.Equal(ServiceLifecycleState.Failed, failingDescriptor.State);
        TestAssert.True(!config.IsLoaded, "Rollback after a downstream Core failure should clear the generated config snapshot.");
        TestAssert.True(!config.TryGetTable<cfg.ProjectDefault.StartupConfig>(out _), "Rolled-back config should not expose Project Default startup tables.");
        TestAssert.True(failureDiagnostic.BlocksBoot, "Downstream required Core failure should remain boot-blocking.");
        TestAssert.True(!diagnostics.Any(record => record.Code == "gf.services.rollback_shutdown_failed"), "Rollback should shut down loaded config without cleanup errors.");
    }

    private static FrameworkRootRuntime CreateRoot(
        string projectRoot,
        IReadOnlyList<ConfigGeneratedTableDefinition> definitions)
    {
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            configService: CreateConfigService(projectRoot, definitions));
    }

    private static ConfigService CreateConfigService(
        string projectRoot,
        IReadOnlyList<ConfigGeneratedTableDefinition> definitions)
    {
        return new ConfigService(new GeneratedConfigTablesLoader(new ConfigGeneratedTablesLoadOptions(projectRoot, definitions)));
    }

    private static IReadOnlyList<ConfigGeneratedTableDefinition> DefinitionsWithCoreConfigRequired()
    {
        return ConfigGeneratedTablesLoadOptions.DefaultTableDefinitions
            .Select(definition => definition.TableKey == CoreTableKey
                ? new ConfigGeneratedTableDefinition(
                    definition.TableKey,
                    definition.TableTypeName,
                    definition.GeneratedBytePath,
                    definition.Category,
                    requiredForCoreBoot: true)
                : definition)
            .ToArray();
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static void AssertConfigDiagnostic(
        FrameworkDiagnosticRecord diagnostic,
        string tableKey,
        string generatedBytePath,
        FrameworkPackageCategory packageCategory,
        FrameworkDiagnosticSeverity severity,
        bool requiredForCoreBoot,
        bool blocksBoot)
    {
        TestAssert.Equal("gf.config.generated_bytes_missing", diagnostic.Code);
        TestAssert.Equal("GF-CONFIG", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.Equal(tableKey, diagnostic.Context["table_key"]);
        TestAssert.Equal(generatedBytePath, diagnostic.Context["generated_byte_path"]);
        TestAssert.Equal(packageCategory.ToString(), diagnostic.Context["package_category"]);
        TestAssert.Equal(requiredForCoreBoot ? "true" : "false", diagnostic.Context["required_for_core_boot"]);
        TestAssert.Equal("PRESENT_READABLE_GENERATED_BYTES", diagnostic.Context["expected_state"]);
        TestAssert.Equal("MISSING", diagnostic.Context["observed_state"]);
        TestAssert.True(diagnostic.Actions.Count > 0, "GF-CONFIG diagnostics should include remediation actions.");
        TestAssert.True(diagnostic.Actions.Any(action => action.Command == "bash Luban/gen_client_bin.sh"), "GF-CONFIG diagnostics should point at the Luban generation command.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0006"), "GF-CONFIG diagnostics should link ADR-0006.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "GF-CONFIG diagnostics should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-006"), "GF-CONFIG diagnostics should link config traceability.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "GF-CONFIG diagnostics should link diagnostics traceability.");
        AssertSanitized(diagnostic);
    }

    private static void AssertSanitized(FrameworkDiagnosticRecord diagnostic)
    {
        foreach (var value in diagnostic.Context.Values.Concat(diagnostic.Actions.SelectMany(action => new[] { action.Label, action.Description, action.Command ?? "", action.DocumentPath ?? "" })))
        {
            TestAssert.True(!value.Contains("/Users/", StringComparison.Ordinal), "GF-CONFIG diagnostics should not expose machine-local absolute user paths.");
            TestAssert.True(!value.Contains("Godot.Node", StringComparison.OrdinalIgnoreCase), "GF-CONFIG diagnostics should not expose Godot object values.");
            TestAssert.True(!value.Contains("Godot.Resource", StringComparison.OrdinalIgnoreCase), "GF-CONFIG diagnostics should not expose Godot resource values.");
            TestAssert.True(!value.Contains("PackedScene", StringComparison.OrdinalIgnoreCase), "GF-CONFIG diagnostics should not expose scene objects.");
        }
    }

    private sealed class GeneratedConfigFixture : IDisposable
    {
        private GeneratedConfigFixture(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public static GeneratedConfigFixture Create()
        {
            var root = Path.Combine(Path.GetTempPath(), "gf-config-lifecycle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "addons", "game_framework", "generated", "config", "bin"));
            foreach (var definition in ConfigGeneratedTablesLoadOptions.DefaultTableDefinitions)
            {
                var source = Path.Combine(TestRepository.FindRepositoryRoot(), ToSystemPath(definition.GeneratedBytePath));
                var destination = Path.Combine(root, ToSystemPath(definition.GeneratedBytePath));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(source, destination);
            }

            return new GeneratedConfigFixture(root);
        }

        public void Delete(string relativePath)
        {
            var path = Path.Combine(Root, ToSystemPath(relativePath));
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }

    private interface IAfterConfigFailureProbe : IFrameworkService
    {
    }

    private sealed class FailingAfterConfigService : IAfterConfigFailureProbe
    {
        public string ServiceName => "GF-CONFIG-ROLLBACK-PROBE";

        public IReadOnlyList<Type> RequiredServices => [typeof(IConfigService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Downstream config consumer failed after generated config loaded.");
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }
}
