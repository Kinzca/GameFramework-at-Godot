internal static class S4FixAutoloadLoaderDiagnosisTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-autoload-loader-diagnosis.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/story-001-runtime-loader-failure-reproduction-and-diagnosis.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/EPIC.md";

    public static void EvidenceRecordsHeadlessFailureSignatureAndExitBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-01 Autoload Loader Diagnosis Evidence", "Evidence should declare the S4-FIX-01 diagnosis scope.");
        RequireContains(evidence, "Current verdict: `DIAGNOSIS COMPLETE / STORY 002 DOTNET RUNNER REPAIR VERIFIED`", "Evidence should state the current diagnosis and repair verdict.");
        RequireContains(evidence, "`~/Downloads/Godot.app/Contents/MacOS/Godot --headless --path . --quit` | FAIL | Process exit code `0`", "Evidence should record that the process can exit 0 while runtime still fails.");
        RequireContains(evidence, "ERROR: No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs (expected type: unknown)", "Evidence should preserve the known loader failure signature.");
        RequireContains(evidence, "ERROR: Failed to instantiate an autoload, can't load from path: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs.", "Evidence should preserve the Autoload instantiation failure.");
        RequireContains(evidence, "| Godot headless runtime start | FAIL |", "Evidence should mark headless runtime start as failed.");
        RequireContains(evidence, "| `GameFrameworkRoot` instantiated in live Godot runtime | FAIL |", "Evidence should mark Autoload instantiation as failed.");
    }

    public static void ProjectAutoloadRegistrationMatchesExpectedScriptPath()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var project = ReadRepositoryFile("project.godot");

        RequireContains(project, "[autoload]", "project.godot should contain an Autoload section.");
        RequireContains(project, "GameFrameworkRoot=\"*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs\"", "project.godot should contain the enabled GameFrameworkRoot Autoload script path.");
        RequireContains(evidence, "Autoload name | `GameFrameworkRoot`", "Evidence should record the Autoload name.");
        RequireContains(evidence, "Enabled state | `enabled` via `*` prefix", "Evidence should record enabled Autoload state.");
        RequireContains(evidence, "Script path | `res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs`", "Evidence should record the script path.");
        RequireContains(evidence, "BootScene ownership | Not used for framework root", "Evidence should preserve the ADR-0001 bootstrap boundary.");
    }

    public static void CSharpProjectAndScriptShapeAreRecorded()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var csproj = ReadRepositoryFile("GameFramework-at-Godot.csproj");
        var rootSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs");

        RequireContains(csproj, "<Project Sdk=\"Godot.NET.Sdk/4.7.0\">", "Root project should use the pinned Godot .NET SDK.");
        RequireContains(csproj, "<TargetFramework>net8.0</TargetFramework>", "Root project should target net8.0.");
        RequireContains(csproj, "<EnableDynamicLoading>true</EnableDynamicLoading>", "Root project should enable dynamic loading.");
        RequireContains(csproj, "<Compile Remove=\"tests/**/*.cs\" />", "Root project should exclude tests from runtime compilation.");
        TestAssert.True(!csproj.Contains("src/GameFramework.Runtime.Core/**/*.cs", StringComparison.Ordinal), "Root project should not remove Runtime Core sources from default compile items.");

        RequireContains(rootSource, "namespace GameFrameworkAtGodot.Core;", "GameFrameworkRoot namespace should be stable.");
        RequireContains(rootSource, "public partial class GameFrameworkRoot : Node", "GameFrameworkRoot should be a partial Godot Node.");
        RequireContains(rootSource, "public override void _Ready()", "GameFrameworkRoot should own the Godot runtime entry point.");

        RequireContains(evidence, "SDK | `Godot.NET.Sdk/4.7.0`", "Evidence should record Godot SDK.");
        RequireContains(evidence, "Target framework | `net8.0`", "Evidence should record target framework.");
        RequireContains(evidence, "Declaration | `public partial class GameFrameworkRoot : Node`", "Evidence should record script declaration shape.");
    }

    public static void BuildArtifactsAndCompileBoundaryAreRecorded()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var root = TestRepository.FindRepositoryRoot();
        var runtimeAssembly = Path.Combine(root, ".godot", "mono", "temp", "bin", "Debug", "GameFramework-at-Godot.dll");

        TestAssert.True(File.Exists(runtimeAssembly), "Root build should produce the Godot runtime assembly before evidence tests run.");
        RequireContains(evidence, "`dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Evidence should record root build success.");
        RequireContains(evidence, "`dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Evidence should record test build success.");
        RequireContains(evidence, ".godot/mono/temp/bin/Debug/GameFramework-at-Godot.dll", "Evidence should record the runtime assembly path.");
        RequireContains(evidence, "This distinguishes source compile success from standard-runner Godot loader availability", "Evidence should explicitly separate compile success from loader success.");
        RequireContains(evidence, "the assembly exists, but the original standard headless runtime still reports that no loader is available for the `.cs` resource path", "Evidence should preserve the loader boundary.");
    }

    public static void RankedHypothesesAreActionableAndEvidenceWeighted()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Ranked Root Cause Hypotheses", "Evidence should include ranked hypotheses.");
        RequireContains(evidence, "H1 - Active Godot invocation has no usable C# resource loader for `.cs` scripts.", "Evidence should rank C# loader unavailability first.");
        RequireContains(evidence, "Likelihood: `HIGH`", "Evidence should mark H1 as high likelihood.");
        RequireContains(evidence, "H2 - Godot C# script import or metadata state is stale or incomplete.", "Evidence should include metadata/import state as a secondary hypothesis.");
        RequireContains(evidence, "H3 - Autoload registration path or script shape drift.", "Evidence should consider path/script drift but rank it lower.");
        RequireContains(evidence, "H4 - Source compile failure or missing build artifact.", "Evidence should record compile failure as low likelihood.");
        RequireContains(evidence, "Story 002 repair action: verify the local Godot CLI/editor path is the .NET-capable Godot runtime", "Evidence should name an actionable Story 002 repair probe.");
    }

    public static void EvidenceRejectsFalseLiveRuntimePassFromCSharpSuccess()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## False-Positive Boundary", "Evidence should include false-positive boundaries.");
        RequireContains(evidence, "C# build PASS does not prove live Godot runtime PASS.", "Evidence should reject build pass as runtime proof.");
        RequireContains(evidence, "C# runner PASS does not prove the Godot resource loader can load", "Evidence should reject runner pass as loader proof.");
        RequireContains(evidence, "The original standard-runner headless process exits with code `0`, but the runtime status is still `FAIL`", "Evidence should reject exit-code-only success.");
        RejectFalsePass(evidence, "Godot headless runtime start");
        RejectFalsePass(evidence, "`GameFrameworkRoot` instantiated in live Godot runtime");
        RejectFalsePass(evidence, "Actual transition to `MainMenu.tscn`");
        TestAssert.True(!evidence.Contains("Current verdict: `LIVE GODOT RUNTIME PASS", StringComparison.Ordinal), "Evidence must not claim live Godot runtime pass as the current verdict.");
        TestAssert.True(!evidence.Contains("| MainMenu.tscn reached | PASS |", StringComparison.Ordinal), "Evidence must not claim MainMenu runtime reachability.");
    }

    public static void StoryAndEpicReferenceDiagnosisEvidenceAndScope()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, "ccgs-data/production/qa/evidence/s4-fix-autoload-loader-diagnosis.md", "Story should cite the diagnosis evidence file.");
        RequireContains(story, "tests/integration/tools/S4FixAutoloadLoaderDiagnosisTests.cs", "Story should cite the diagnosis evidence tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story evidence status should be updated after implementation.");
        RequireContains(story, "Story 002: Actual Autoload/project loader repair.", "Story should keep the repair out of scope.");
        RequireContains(epic, "S4-FIX-01 Godot C# Autoload Loader And Headless Runtime Boot Repair", "Epic should name the repair scope.");
        RequireEpicStoryStatusIsActiveOrComplete(epic);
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

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim failed or unrun runtime coverage passed: " + label);
    }

    private static void RequireEpicStoryStatusIsActiveOrComplete(string epic)
    {
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-runtime-loader-failure-reproduction-and-diagnosis.md", StringComparison.Ordinal));

        TestAssert.True(row is not null, "Epic should include the Story 001 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 001 as active or complete, not Todo or missing: " + row);
    }
}
