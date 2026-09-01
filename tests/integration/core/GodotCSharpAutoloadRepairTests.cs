using GameFrameworkAtGodot.Core;

internal static class GodotCSharpAutoloadRepairTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-autoload-loader-diagnosis.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/story-002-godot-csharp-autoload-registration-and-loader-repair.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/EPIC.md";

    public static void ProjectKeepsSingleCoreAutoloadAndApprovedPath()
    {
        var project = ReadRepositoryFile("project.godot");
        var autoloads = ParseAutoloads(project);

        TestAssert.Equal(1, CountAutoloadEntries(project, "GameFrameworkRoot"));
        TestAssert.True(autoloads.TryGetValue("GameFrameworkRoot", out var rootAutoload), "project.godot should keep the mandatory GameFrameworkRoot Autoload.");
        TestAssert.Equal("*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs", rootAutoload);
        TestAssert.True(!project.Contains("BootScene=\"*res://", StringComparison.Ordinal), "BootScene must not become a mandatory Core Autoload workaround.");
        TestAssert.True(!project.Contains("ProjectDefaultRoot", StringComparison.Ordinal), "Project Default must not be introduced as a mandatory Core root.");
    }

    public static void ProjectAutoloadEntryCounterDetectsDuplicateCoreRoots()
    {
        var project = """
config_version=5

[autoload]

GameFrameworkRoot="*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs"
GameFrameworkRoot="*res://addons/project_default/GameFrameworkRoot.cs"
""";

        TestAssert.Equal(2, CountAutoloadEntries(project, "GameFrameworkRoot"));
    }

    public static void CoreOnlyBootStillWorksWithoutProjectDefaultRepair()
    {
        var runtime = new FrameworkRootRuntime();

        runtime.BootAsync().GetAwaiter().GetResult();

        var procedure = runtime.GetService<IProcedureService>();
        var diagnostics = runtime.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, runtime.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.True(
            !procedure.Procedures.Any(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            "Story 002 must not make Project Default procedures required for Core-only boot.");
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == "gf.procedure.default_start_absent" && !record.BlocksBoot),
            "Missing Project Default should remain a non-blocking diagnostic.");
    }

    public static void CoreRuntimeDoesNotImportDeferredPackagesForRepair()
    {
        var forbidden = new[]
        {
            "GameFrameworkAtGodot.ProjectDefault",
            "FairyGUI",
            "SoundManager",
            "InputHelper",
            "PhantomCamera",
            "GameFrameworkAtGodot.Platform",
            "Steamworks",
            "GooglePlay",
            "GameCenter",
            "Sample"
        };

        foreach (var path in Directory.EnumerateFiles(RuntimeRoot(), "*.cs", SearchOption.TopDirectoryOnly))
        {
            var source = File.ReadAllText(path);
            foreach (var token in forbidden)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"Core runtime repair must not import deferred package token `{token}` in {Path.GetFileName(path)}.");
            }
        }
    }

    public static void EvidenceIdentifiesSelectedDotnetRunnerRepair()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Story 002 Repair Probe", "Evidence should record Story 002 repair probe results.");
        RequireContains(evidence, "Current Story 002 outcome: `REPAIR VERIFIED / GODOT 4.7 .NET RUNNER SELECTED`", "Evidence should state that the loader repair is verified with the selected .NET runner.");
        RequireContains(evidence, "Bundle inspection found no `Contents/Resources/GodotSharp` support directory in the active `Godot.app` bundle.", "Evidence should record the missing GodotSharp support directory.");
        RequireContains(evidence, "The root assembly contains `GameFrameworkAtGodot.Core.GameFrameworkRoot` and the `res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs` dependency mapping.", "Evidence should distinguish compile inclusion from loader availability.");
        RequireContains(evidence, "Official .NET runner acquisition | PASS", "Evidence should record the completed .NET runner acquisition.");
        RequireContains(evidence, "/Users/chengyibo/Downloads/Godot_mono_4.7.app/Contents/MacOS/Godot", "Evidence should point Story 003 at the migrated Downloads runner.");
        RequireContains(evidence, "4.7.stable.mono.official.5b4e0cb0f", "Evidence should record the selected Godot .NET runner version.");
        RequireContains(evidence, "previous `No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs` signature is absent", "Evidence should prove the old loader signature is absent with the selected .NET runner.");
    }

    public static void EvidenceRejectsExitCodeOnlyAutoloadRepairPass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "ERROR: No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs (expected type: unknown)", "Evidence should preserve the known loader failure signature.");
        RequireContains(evidence, "The original standard Godot runner exit code is not accepted as runtime success while the historical loader signature is present.", "Evidence should reject standard-runner exit-code-only success.");
        TestAssert.True(!evidence.Contains("Current Story 002 outcome: `REPAIR BLOCKED", StringComparison.Ordinal), "Evidence should not leave Story 002 in the old blocked state after selecting the .NET runner.");
        TestAssert.True(!evidence.Contains("Current verdict: `LIVE GODOT RUNTIME PASS", StringComparison.Ordinal), "Evidence must not claim live runtime PASS.");
        TestAssert.True(!evidence.Contains("GameFrameworkRoot instantiated in live Godot runtime | PASS", StringComparison.Ordinal), "Evidence must not claim live Autoload instantiation.");
    }

    public static void StoryAndEpicRecordRepairVerifiedBoundary()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, "**Status**: [x] Regression/evidence guard created; live loader repair verified with selected Godot 4.7 .NET runner", "Story should record the repair verification boundary.");
        RequireContains(story, "Current implementation result: `REPAIR_VERIFIED_WITH_GODOT_DOTNET_RUNNER`", "Story should record the current implementation result.");
        RequireContains(story, "/Users/chengyibo/Downloads/Godot_mono_4.7.app/Contents/MacOS/Godot", "Story should record the migrated selected runner path.");
        RequireContains(story, "tests/integration/core/GodotCSharpAutoloadRepairTests.cs", "Story should cite the Story 002 regression test.");
        RequireContains(story, "ccgs-data/production/qa/evidence/s4-fix-autoload-loader-diagnosis.md", "Story should cite the updated evidence.");
        RequireEpicStoryStatusIsActiveOrComplete(epic);
    }

    private static string RuntimeRoot()
    {
        return Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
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

            entries[line[..separator].Trim().Trim('"')] = line[(separator + 1)..].Trim().Trim('"');
        }

        return entries;
    }

    private static int CountAutoloadEntries(string projectText, string autoloadName)
    {
        var count = 0;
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
            if (name.Equals(autoloadName, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    private static void RequireEpicStoryStatusIsActiveOrComplete(string epic)
    {
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-002-godot-csharp-autoload-registration-and-loader-repair.md", StringComparison.Ordinal));

        TestAssert.True(row is not null, "Epic should include the Story 002 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 002 as active or complete after the .NET Godot runner repair is verified: " + row);
    }
}
