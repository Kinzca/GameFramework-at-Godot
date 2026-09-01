using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotRuntimeEntryBootstrapTests
{
    public static void RuntimeReadyTriggersCoreBootWithoutManualBootCall()
    {
        var source = RuntimeSource("GameFrameworkRoot.cs");
        var runtimeBootTask = typeof(GameFrameworkRoot).GetProperty(nameof(GameFrameworkRoot.RuntimeBootTask));

        TestAssert.True(source.Contains("public override void _Ready()", StringComparison.Ordinal), "GameFrameworkRoot should own the Godot runtime _Ready entry.");
        TestAssert.True(source.Contains("Instance = this;", StringComparison.Ordinal), "_Ready should assign the active root instance.");
        TestAssert.True(source.Contains("_runtimeBootTask ??= BootRuntimeEntryAsync();", StringComparison.Ordinal), "_Ready should start the Godot runtime entry without requiring a manual test-only BootAsync call.");
        TestAssert.True(source.Contains("RunPostBootRuntimeDriversAsync", StringComparison.Ordinal), "_Ready runtime entry should continue into post-boot startup drivers after Core boot.");
        TestAssert.True(source.Contains("GodotResourceLoadAdapter", StringComparison.Ordinal), "_Ready should configure the Godot resource adapter for live scene loading.");
        TestAssert.True(source.Contains("GodotSceneTransitionAdapter", StringComparison.Ordinal), "_Ready should configure the Godot scene transition adapter for live SceneTree changes.");
        TestAssert.True(source.Contains("CreateStartupExtensions()", StringComparison.Ordinal), "The Godot Autoload constructor should use the startup extension hook.");
        TestAssert.True(source.Contains("FrameworkStartupExtensionDiscovery.Discover(type =>", StringComparison.Ordinal), "Project Default wiring should be discovered through the Core startup extension contract with pre-construction package filtering.");
        TestAssert.True(runtimeBootTask is not null, "Runtime entry boot task should be observable for tests and diagnostics.");
        TestAssert.Equal(typeof(Task), runtimeBootTask!.PropertyType);

        var runtime = new FrameworkRootRuntime();
        runtime.BootAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == "gf.boot.booted"),
            "Runtime-entry boot should leave readable boot diagnostics.");
    }

    public static void ProjectDefaultStartupCanBeEnabledThroughCoreExtensionContract()
    {
        var context = new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
        var runtime = new FrameworkRootRuntime(
            context,
            startupExtensions:
            [
                new DefaultFlowStartupExtension(
                    loadingUiObservability: null,
                    loadingVisibilityDelay: null,
                    runtimeComposition: ProjectDefaultCompositionTestFactory.Create())
            ]);

        runtime.BootAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();
        var startupState = runtime.GetService<IDefaultStartupSettingsState>();
        var defaultDescriptors = procedure.Procedures
            .Where(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault)
            .ToArray();

        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, procedure.CurrentProcedureId);
        TestAssert.True(!startupState.HasSettings, "Project Default startup state should exist before ConfigSettings records generated config.");
        TestAssert.Equal(4, defaultDescriptors.Length);
        foreach (var descriptor in defaultDescriptors)
        {
            TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default procedures must not become Core boot requirements.");
        }

        TestAssert.True(
            !diagnostics.Recent().Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Enabled Project Default startup should avoid Core-only missing-default diagnostics.");
        AssertProjectDefaultStartupExtensionIsDiscoverableThroughCoreContract();
        AssertCoreRuntimeDoesNotImportProjectDefaultImplementation();
    }

    public static void CoreOnlyRuntimeEntryRemainsIdleWhenDefaultStartupIsAbsent()
    {
        var runtime = new FrameworkRootRuntime();

        runtime.BootAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.True(
            !procedure.Procedures.Any(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            "Core-only runtime entry should not register Project Default procedures.");

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.procedure.default_start_absent");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing Project Default startup must not block Core boot.");
    }

    public static void BootSceneAndProjectSettingsDoNotCreateDuplicateFrameworkRoot()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var projectText = File.ReadAllText(Path.Combine(repositoryRoot, "project.godot"));
        var bootstrapSceneText = File.ReadAllText(Path.Combine(repositoryRoot, "scenes", "core", "CoreBootstrap.tscn"));
        var autoloads = ParseAutoloads(projectText);

        TestAssert.True(autoloads.TryGetValue("GameFrameworkRoot", out var rootAutoload), "GameFrameworkRoot Autoload should exist.");
        TestAssert.True(rootAutoload?.Contains("GameFrameworkRoot.cs", StringComparison.Ordinal) == true, "Autoload should point to the Core root script.");
        TestAssert.Equal(1, autoloads.Keys.Count(name => name == "GameFrameworkRoot"));
        TestAssert.True(projectText.Contains("run/main_scene=\"res://scenes/core/CoreBootstrap.tscn\"", StringComparison.Ordinal), "A removable template should start from the Core-owned bootstrap scene.");
        TestAssert.True(bootstrapSceneText.Contains("[node name=\"CoreBootstrap\" type=\"Node\"", StringComparison.Ordinal), "CoreBootstrap should remain a normal scene root.");
        TestAssert.True(!bootstrapSceneText.Contains("GameFrameworkRoot", StringComparison.Ordinal), "CoreBootstrap must not instance an additional framework root.");
        TestAssert.True(!bootstrapSceneText.Contains("script =", StringComparison.Ordinal), "CoreBootstrap should not duplicate Autoload bootstrap state.");
    }

    public static void DuplicateBootAndFailedDefaultRegistrationEmitNonBlockingDiagnostics()
    {
        var runtime = new FrameworkRootRuntime();
        runtime.BootAsync().GetAwaiter().GetResult();

        runtime.BootAsync().GetAwaiter().GetResult();

        var duplicateBoot = runtime.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == "gf.boot.duplicate_boot");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, duplicateBoot.Severity);
        TestAssert.True(!duplicateBoot.BlocksBoot, "Duplicate boot after runtime entry should remain non-blocking.");
        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);

        var failingRuntime = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            startupExtensions: [new FailingStartupExtension()]);

        failingRuntime.BootAsync().GetAwaiter().GetResult();

        var procedure = failingRuntime.GetService<IProcedureService>();
        var failureDiagnostic = failingRuntime.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == FailingStartupExtension.DiagnosticCode);

        TestAssert.Equal(FrameworkBootState.Booted, failingRuntime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, failureDiagnostic.Severity);
        TestAssert.True(!failureDiagnostic.BlocksBoot, "Default startup registration failure should not block Core boot.");
        TestAssert.Equal(FailingStartupExtension.Extension, failureDiagnostic.Context["extension_id"]);
    }

    private static void AssertCoreRuntimeDoesNotImportProjectDefaultImplementation()
    {
        foreach (var source in CoreRuntimeSources())
        {
            TestAssert.True(
                !source.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal),
                "Core runtime must not import the Project Default namespace.");
            TestAssert.True(
                !source.Contains("DefaultFlowStartupExtension", StringComparison.Ordinal) &&
                !source.Contains("DefaultFlowProcedureRegistrar", StringComparison.Ordinal),
                "Core runtime must not reference Project Default implementation types.");
        }
    }

    private static void AssertProjectDefaultStartupExtensionIsDiscoverableThroughCoreContract()
    {
        var extensions = FrameworkStartupExtensionDiscovery
            .Discover([typeof(DefaultFlowStartupExtension).Assembly])
            .ToArray();

        TestAssert.True(
            extensions.Any(extension => extension.ExtensionId == DefaultFlowProcedureRegistrar.ExtensionId),
            "Project Default should expose its startup extension through the Core discovery contract.");
        TestAssert.True(
            extensions.All(extension => extension.Category != FrameworkPackageCategory.Core),
            "Discovered startup extensions must not pretend to be Core boot requirements.");
    }

    private static IEnumerable<string> CoreRuntimeSources()
    {
        var runtimeRoot = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime");

        return Directory.EnumerateFiles(runtimeRoot, "*.cs", SearchOption.TopDirectoryOnly)
            .Select(File.ReadAllText);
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

    private static string RuntimeSource(string fileName)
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

    private sealed class FailingStartupExtension : IFrameworkStartupExtension
    {
        public const string Extension = "gf-test-failing-default-flow";
        public const string DiagnosticCode = "gf.test.default_registration_failed";

        public string ExtensionId => Extension;

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            ArgumentNullException.ThrowIfNull(procedureService);
            return FrameworkExtensionRegistrationResult.Failure(
                Extension,
                [DefaultFlowProcedureIds.Bootstrap],
                DiagnosticCode,
                "planned Project Default registration failure");
        }
    }
}
