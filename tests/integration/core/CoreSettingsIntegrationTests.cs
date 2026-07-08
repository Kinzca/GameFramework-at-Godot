using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class CoreSettingsIntegrationTests
{
    private static readonly string[] DeferredCoreBootTokens =
    [
        "FairyGUI",
        "SoundManager",
        "GameFrameworkAtGodot.ProjectDefault",
        "GameFrameworkAtGodot.Optional",
        "GameFrameworkAtGodot.PlatformSdk",
        "UiService",
        "AudioService",
        "InputService",
        "CameraService",
        "Cloud",
        "Http",
        "Network"
    ];

    public static void RootBootRegistersSettingsServiceAsRequiredCoreService()
    {
        var root = BootRoot();
        var settings = root.GetService<ISettingsService>();
        var descriptor = RequiredDescriptor(root.Context.Services, typeof(ISettingsService));
        var diagnostics = root.GetService<IDiagnosticsService>();
        var health = SettingsHealthResult(diagnostics);
        var snapshot = settings.GetHealthSnapshot();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(settings is SettingsService, "Root should register the pure C# SettingsService implementation.");
        TestAssert.True(ReferenceEquals(settings, root.Context.Services.Get<ISettingsService>()), "ISettingsService should resolve through the framework context.");
        TestAssert.True(ReferenceEquals(settings, root.GetService<IServiceRegistry>().Get<ISettingsService>()), "ISettingsService should resolve through IServiceRegistry.");
        TestAssert.Equal(typeof(SettingsService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "ISettingsService should be required for Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "ISettingsService must be a runtime Core service.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(
            IndexOf(root.Context.Services, typeof(ISettingsService)) > IndexOf(root.Context.Services, typeof(IDiagnosticsService)),
            "Settings should initialize after the diagnostics service is registered.");
        TestAssert.Equal("gf.settings.health", health.ReporterId);
        TestAssert.Equal("GF-SETTINGS", health.SystemId);
        TestAssert.Equal(HealthStatus.Healthy, health.Status);
        TestAssert.True(snapshot.Ready, "Settings health snapshot should report ready after root boot.");
    }

    public static void CoreOnlyBootLoadsDefaultSettingsWithoutDeferredPackages()
    {
        var root = BootRoot();
        var settings = root.GetService<ISettingsService>();
        var snapshot = settings.GetHealthSnapshot();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(0.8d, settings.Get("audio.master_volume", 0.8d));
        TestAssert.True(snapshot.Ready, "Settings should be ready after Core-only boot.");
        TestAssert.True(snapshot.LoadedDefaults, "Default root settings should use in-memory defaults until a store is configured.");
        TestAssert.True(!snapshot.UsesPersistenceStore, "Default root boot should not attach a platform or file store in this slice.");
        TestAssert.Equal(SettingsOperationStatus.Succeeded, snapshot.LastLoadStatus);
        TestAssert.True(snapshot.LastLoadErrorCode is null, "Default in-memory load should not have an error code.");
        TestAssert.True(
            !root.GetService<IDiagnosticsService>().Recent().Any(record => record.SystemId == "GF-SETTINGS" && record.Severity == FrameworkDiagnosticSeverity.Error),
            "Default settings boot should not emit GF-SETTINGS errors.");

        foreach (var descriptor in root.Context.Services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
            TestAssert.True(!descriptor.EditorOnly, "Core boot descriptors must not be editor-only.");

            var identity = $"{descriptor.ServiceType.FullName} {descriptor.ImplementationType.FullName}";
            foreach (var token in DeferredCoreBootTokens)
            {
                TestAssert.True(!identity.Contains(token, StringComparison.Ordinal), $"Core boot descriptor should not require {token}.");
            }
        }
    }

    public static void SettingsLoadAndSaveFailuresStayDiagnosable()
    {
        var store = new FailingSettingsStore();
        var settingsService = new SettingsService(store);
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService);

        root.BootAsync().GetAwaiter().GetResult();

        var settings = root.GetService<ISettingsService>();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var loadDiagnostic = diagnostics.Recent().Single(record => record.Code == FailingSettingsStore.LoadFailureCode);
        var loadHealth = SettingsHealthResult(diagnostics);
        var save = settings.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        var saveDiagnostic = diagnostics.Recent().Single(record => record.Code == FailingSettingsStore.SaveFailureCode);
        var saveHealth = SettingsHealthResult(diagnostics);
        var snapshot = settings.GetHealthSnapshot();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Ready, RequiredDescriptor(root.Context.Services, typeof(ISettingsService)).State);
        AssertSettingsDiagnostic(loadDiagnostic, FailingSettingsStore.LoadFailureCode);
        TestAssert.True(loadHealth.Diagnostics.Any(record => record.Code == "gf.settings.health.load_failed"), "Health report should explain the failed load.");
        TestAssert.Equal(HealthStatus.Degraded, loadHealth.Status);
        TestAssert.True(!save.Succeeded, "Failing store should return a failed save result.");
        AssertSettingsDiagnostic(saveDiagnostic, FailingSettingsStore.SaveFailureCode);
        TestAssert.True(saveHealth.Diagnostics.Any(record => record.Code == "gf.settings.health.save_failed"), "Health report should explain the failed save.");
        TestAssert.Equal(SettingsOperationStatus.Failed, snapshot.LastLoadStatus);
        TestAssert.Equal(SettingsOperationStatus.Failed, snapshot.LastSaveStatus);
        TestAssert.Equal(FailingSettingsStore.LoadFailureCode, snapshot.LastLoadErrorCode);
        TestAssert.Equal(FailingSettingsStore.SaveFailureCode, snapshot.LastSaveErrorCode);
    }

    public static void SettingsHealthReportIsPlainAndSanitized()
    {
        var root = BootRoot();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var health = SettingsHealthResult(diagnostics);
        var summary = health.Summary;

        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.Ready), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.UsesPersistenceStore), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LoadedDefaults), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastLoadStatus), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastLoadErrorCode), typeof(string));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastSaveStatus), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastSaveErrorCode), typeof(string));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.ValueCount), typeof(int));
        TestAssert.True(summary.Contains("ready=True", StringComparison.Ordinal), "Settings health summary should include readiness.");
        TestAssert.True(summary.Contains("loaded_defaults=True", StringComparison.Ordinal), "Settings health summary should include default/load state.");
        TestAssert.True(summary.Contains("last_load=Succeeded", StringComparison.Ordinal), "Settings health summary should include last load status.");
        TestAssert.True(summary.Contains("last_save=NotRun", StringComparison.Ordinal), "Settings health summary should include last save status.");
        AssertSanitized(summary);

        foreach (var type in new[] { typeof(SettingsHealthSnapshot), typeof(ISettingsService), typeof(SettingsService) })
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(!IsForbiddenPayloadType(memberType), $"{type.Name} should not expose forbidden runtime object type {memberType.FullName}.");
            }
        }
    }

    public static void RootSettingsIntegrationDoesNotMutateRealProjectConfiguration()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var watchedFiles = new[]
            {
                "project.godot",
                "framework.addons.json",
                "framework.addons.lock.json",
                "framework.ai.json"
            }
            .Select(path => Path.Combine(repositoryRoot, path))
            .Where(File.Exists)
            .ToDictionary(path => path, File.ReadAllText, StringComparer.Ordinal);

        var root = BootRoot();

        root.GetService<ISettingsService>().Get("audio.master_volume", 1.0d);
        root.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        foreach (var (path, before) in watchedFiles)
        {
            TestAssert.Equal(before, File.ReadAllText(path));
        }

        var runtimeSource = RuntimeSource("FrameworkRootRuntime.cs");
        TestAssert.True(!runtimeSource.Contains("LocalJsonSettingsStore", StringComparison.Ordinal), "Root integration should not bind the default runtime to local JSON storage.");
        TestAssert.True(!runtimeSource.Contains("project.godot", StringComparison.Ordinal), "Root integration should not write project configuration.");
        TestAssert.True(!runtimeSource.Contains(".godot", StringComparison.Ordinal), "Root integration should not target editor cache directories.");
        TestAssert.True(!runtimeSource.Contains("ccgs-data", StringComparison.Ordinal), "Root integration should not write authoring data.");
    }

    public static void SprintEvidenceDocumentsSettingsRootIntegration()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-2-settings-local-json.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint settings evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "ISettingsService");
        RequireEvidence(evidence, "SettingsHealthSnapshot");
        RequireEvidence(evidence, "gf.settings.health");
        RequireEvidence(evidence, "Godot Editor/headless Godot");
        RequireEvidence(evidence, "user://");
        RequireEvidence(evidence, "Residual risks");
    }

    private static FrameworkRootRuntime BootRoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static HealthCheckResult SettingsHealthResult(IDiagnosticsService diagnostics)
    {
        return diagnostics
            .GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
            .Results
            .Single(result => result.ReporterId == "gf.settings.health");
    }

    private static ServiceDescriptor RequiredDescriptor(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static int IndexOf(IServiceRegistry registry, Type serviceType)
    {
        var descriptors = registry.Descriptors;
        for (var index = 0; index < descriptors.Count; index++)
        {
            if (descriptors[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        throw new InvalidOperationException($"Service descriptor not found: {serviceType.FullName}");
    }

    private static string RuntimeSource(string fileName)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime",
            fileName));
    }

    private static void AssertSettingsDiagnostic(FrameworkDiagnosticRecord diagnostic, string expectedCode)
    {
        TestAssert.Equal(expectedCode, diagnostic.Code);
        TestAssert.Equal("GF-SETTINGS", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{expectedCode} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{expectedCode} should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0008"), $"{expectedCode} should link ADR-0008.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), $"{expectedCode} should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-009"), $"{expectedCode} should link GF-SETTINGS traceability.");

        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void RequireEvidence(string evidence, string needle)
    {
        TestAssert.True(evidence.Contains(needle, StringComparison.Ordinal), $"Evidence should include: {needle}");
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return property.PropertyType;
        }

        foreach (var method in payloadType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.DeclaringType == typeof(object))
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

    private static bool IsForbiddenPayloadType(Type type)
    {
        return typeof(Godot.GodotObject).IsAssignableFrom(type) ||
            ContainsForbiddenText(type.FullName ?? type.Name);
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !ContainsForbiddenText(value) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Object(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-upstream", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase),
            $"Value should remain sanitized plain data, got: {value}");
    }

    private static bool ContainsForbiddenText(string value)
    {
        return value.Contains("GodotObject", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("PackedScene", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("SceneTree", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
            value.Contains("PlatformSdk", StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FailingSettingsStore : ISettingsPersistenceStore
    {
        public const string LoadFailureCode = "gf.settings.test.load_failed";

        public const string SaveFailureCode = "gf.settings.test.save_failed";

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostic = CreateDiagnostic(
                LoadFailureCode,
                "Settings fixture load failed.");

            return Task.FromResult(new SettingsStoreLoadResult(
                SettingsLoadResult.Failure(
                    diagnostic.Message,
                    diagnostic.Code,
                    [diagnostic],
                    TimeSpan.Zero),
                missingFile: false));
        }

        public Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(values);
            cancellationToken.ThrowIfCancellationRequested();
            var diagnostic = CreateDiagnostic(
                SaveFailureCode,
                "Settings fixture save failed.");

            return Task.FromResult(SettingsSaveResult.Failure(
                diagnostic.Message,
                diagnostic.Code,
                [diagnostic],
                TimeSpan.Zero));
        }

        private static SettingsValidationDiagnostic CreateDiagnostic(string code, string message)
        {
            return new SettingsValidationDiagnostic(
                code,
                message,
                FrameworkDiagnosticSeverity.Error,
                FrameworkDiagnosticAudience.Developer,
                new FrameworkDiagnosticAction(
                    "Inspect settings fixture",
                    "Inspect the configured settings persistence store and rerun the Core settings integration tests.",
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md"),
                new Dictionary<string, string>
                {
                    ["store"] = "failing-settings-store"
                });
        }
    }
}
