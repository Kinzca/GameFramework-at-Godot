using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkManager.Core.Services;

internal static class InputHelperOptionalGateTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-input-helper-optional-gate.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-input-contract-default-godot-adapter/story-005-input-helper-optional-adapter-gate-and-project-settings-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-input-contract-default-godot-adapter/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string ProjectRelativePath = "project.godot";
    private const string AddonId = "input_helper";
    private const string AddonTargetPath = "addons/input_helper";
    private const string PluginConfigPath = "addons/input_helper/plugin.cfg";
    private const string InputHelperAutoloadName = "InputHelper";
    private const string InputHelperSourcePath = "addons/input_helper/InputHelper.cs";

    public static void GateSeparatesManifestLockLocalEditorInputMapApiAndRuntimeStates()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var projectText = ReadRepositoryFile(ProjectRelativePath);
        var addon = manifest.Addons.Single(entry => entry.Id.Equals(AddonId, StringComparison.OrdinalIgnoreCase));
        var lockEntry = lockFile.Installed.SingleOrDefault(entry => entry.Id.Equals(AddonId, StringComparison.OrdinalIgnoreCase));
        var pluginConfig = ReadRepositoryFile(PluginConfigPath);
        var inputHelperSource = ReadRepositoryFile(InputHelperSourcePath);

        TestAssert.Equal("core", addon.Category);
        TestAssert.Equal("godot_addon", addon.Kind);
        TestAssert.Equal("zip", addon.SourceKind);
        TestAssert.Equal("addons/input_helper", addon.TargetPath);
        TestAssert.Equal("addons/input_helper", addon.ArchiveSubdir);
        TestAssert.Equal("input_helper", addon.PluginName);
        TestAssert.True(addon.EnablePlugin, "Input Helper manifest should declare editor plugin enablement intent.");
        TestAssert.True(addon.IsInstallable, "Input Helper should have a pinned zip install plan.");
        TestAssert.True(!addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase), "Input Helper source must not use a moving branch archive.");

        TestAssert.True(lockEntry is not null, "Input Helper should have a lock entry in the current checkout.");
        TestAssert.Equal(addon.Version, lockEntry!.Version);
        TestAssert.Equal(addon.SourceUrl, lockEntry.SourceUrl);
        TestAssert.Equal(addon.TargetPath, lockEntry.TargetPath);
        TestAssert.Equal(addon.EnablePlugin, lockEntry.Enabled);
        TestAssert.True(Directory.Exists(Path.Combine(root, AddonTargetPath)), "Input Helper local target should exist.");
        TestAssert.True(File.Exists(Path.Combine(root, PluginConfigPath)), "Input Helper plugin.cfg should exist.");
        RequireContains(pluginConfig, "name=\"Input Helper\"", "plugin.cfg should expose the Input Helper plugin name.");
        RequireContains(pluginConfig, "version=\"4.7.0\"", "plugin.cfg should expose the Godot 4.7 plugin version.");
        RequireContains(projectText, "res://addons/input_helper/plugin.cfg", "project.godot should record Input Helper editor plugin enablement.");
        RequireContains(projectText, InputHelperAutoloadName + "=", "project.godot should record the InputHelper autoload separately from runtime adapter readiness.");
        RequireContains(projectText, "[input]", "Project Default should install its owned InputMap baseline.");
        RequireContains(projectText, "gf_default_confirm", "Project Default should install stable input actions without treating Input Helper as the runtime adapter.");
        RequireContains(inputHelperSource, "namespace NathanHoad", "Input Helper C# source should expose the external namespace.");
        RequireContains(inputHelperSource, "public static class InputHelper", "Input Helper C# source should expose the static helper surface.");
    }

    public static void EvidenceRecordsPluginReadyStateWithoutFalseAdapterPass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `GF_INPUT_STORY_005_INPUT_HELPER_GATE_PLUGIN_READY_ADAPTER_DEFERRED`", "Evidence should record the current gate result.");
        RequireContains(evidence, "| Manifest installability | `INSTALL_PLAN_AVAILABLE` |", "Evidence should record manifest installability.");
        RequireContains(evidence, "| Lock state | `MATCHED` |", "Evidence should record lock state separately.");
        RequireContains(evidence, "| Local target files | `PRESENT` |", "Evidence should record local file state.");
        RequireContains(evidence, "| Editor plugin enablement | `ENABLED` |", "Evidence should record editor plugin enablement.");
        RequireContains(evidence, "| Autoload/project setting | `AUTOLOAD_PRESENT` |", "Evidence should record autoload/project setting state.");
        RequireContains(evidence, "| InputMap/project settings | `NO_PACKAGE_INPUTMAP_ACTIONS_DECLARED` |", "Evidence should record InputMap state separately.");
        RequireContains(evidence, "| API compatibility | `STATIC_SOURCE_PRESENT_RUNTIME_NOT_RUN` |", "Evidence should avoid runtime API claims.");
        RequireContains(evidence, "| Runtime adapter use | `NOT_IMPLEMENTED` |", "Evidence should avoid adapter claims.");
        RequireContains(evidence, "Selected input path: `GodotNativeInputAdapter` or `FallbackInputService`.", "Evidence should record selected path.");
        RequireContains(evidence, "First deferred stage: `runtime adapter implementation`", "Evidence should name the deferred stage.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep Core boot impact visible.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should keep Default Flow impact visible.");
        RejectContains(evidence, "| Input Helper runtime adapter | PASS |", "Evidence must not claim adapter success.");
        RejectContains(evidence, "| Input Helper runtime API compatibility | PASS |", "Evidence must not claim runtime API compatibility success.");
        RejectContains(evidence, "| Input Helper selected input path | PASS |", "Evidence must not claim Input Helper is selected.");
    }

    public static void CoreAndPublicInputContractsRemainInputHelperFree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        foreach (var file in Directory.EnumerateFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "InputHelper", "Core runtime must not reference Input Helper types: " + Path.GetFileName(file));
            RejectContains(content, "input_helper", "Core runtime must not reference Input Helper plugin ids: " + Path.GetFileName(file));
            RejectContains(content, "NathanHoad", "Core runtime must not reference Input Helper namespace: " + Path.GetFileName(file));
        }

        AssertPublicApiIsPlain(typeof(IInputService));
        AssertPublicApiIsPlain(typeof(InputActionState));
        AssertPublicApiIsPlain(typeof(InputProfileDescriptor));
        AssertPublicApiIsPlain(typeof(InputProfileApplyResult));
        AssertPublicApiIsPlain(typeof(InputValidationReport));
    }

    public static void CurrentInputPathStaysUsableWithoutInputHelperAdapter()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var input = root.GetService<IInputService>();
        var invalidAction = input.GetActionState("Default.Confirm");
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(input is FallbackInputService, "Core boot should expose fallback input when no concrete Project Default adapter is registered.");
        TestAssert.Equal(InputFallbackStatus.FallbackActive, input.FallbackStatus);
        TestAssert.Equal(InputActionStatus.InvalidKey, invalidAction.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-INPUT"),
            "Input Helper optional state must not create Core boot blockers.");
    }

    public static void InputHelperProjectStateDoesNotImplyRuntimeAdapterReadiness()
    {
        var root = TestRepository.FindRepositoryRoot();
        var projectText = ReadRepositoryFile(ProjectRelativePath);
        var projectDefaultRuntimePath = Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime");
        var projectDefaultRuntime = string.Join('\n', Directory.EnumerateFiles(projectDefaultRuntimePath, "*.cs", SearchOption.TopDirectoryOnly).Select(File.ReadAllText));

        RequireContains(projectText, "res://addons/input_helper/plugin.cfg", "Editor plugin enablement should be visible.");
        RequireContains(projectText, InputHelperAutoloadName + "=", "Input Helper autoload should be visible.");
        RejectContains(projectDefaultRuntime, "NathanHoad.InputHelper", "Project Default runtime should not select Input Helper helper API.");
        RejectContains(projectDefaultRuntime, "addons/input_helper", "Project Default runtime should not hard-code Input Helper plugin paths.");
        RejectContains(projectDefaultRuntime, "InputHelperInputAdapter", "No production Input Helper-backed adapter should be claimed by this story.");
    }

    public static void StoryAndEpicReferenceInputHelperGateEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite Input Helper gate evidence.");
        RequireContains(story, "tests/integration/tools/InputHelperOptionalGateTests.cs", "Story should cite Input Helper optional gate tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `GF_INPUT_STORY_005_INPUT_HELPER_GATE_PLUGIN_READY_ADAPTER_DEFERRED`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-input-helper-optional-adapter-gate-and-project-settings-evidence.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(!fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase), $"{type.Name} should not expose Input Helper type {fullName}.");
            TestAssert.True(!fullName.Contains("NathanHoad", StringComparison.OrdinalIgnoreCase), $"{type.Name} should not expose Input Helper namespace {fullName}.");
            TestAssert.True(!IsGodotEngineTypeName(fullName), $"{type.Name} should not expose Godot engine type {fullName}.");
        }
    }

    private static bool IsGodotEngineTypeName(string fullName)
    {
        return fullName.StartsWith("Godot.", StringComparison.Ordinal)
               || fullName.Contains("[[Godot.", StringComparison.Ordinal)
               || fullName.Contains("GodotSharp", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            yield return property.PropertyType;
        }

        foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public))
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

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }
}
