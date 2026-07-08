internal static class Sprint4BuildTestGateEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-build-test-evidence.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-build-test-gate/story-001-sprint-4-build-test-smoke-gate-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-build-test-gate/EPIC.md";
    private const string SprintStatusRelativePath = "ccgs-data/production/sprint-status.yaml";
    private const string S407EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md";

    public static void EvidenceRecordsCurrentCommandGateResults()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Sprint 4 Build/Test/Smoke Gate Evidence", "Evidence should declare the S4-08 gate scope.");
        RequireContains(evidence, "Current verdict: `C# COMMAND GATE PASS / LIVE GODOT RUNTIME GATE BLOCKED`", "Evidence should keep the mixed gate verdict explicit.");
        RequireContains(evidence, "`dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Evidence should record the current root build result.");
        RequireContains(evidence, "`dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Evidence should record the current test build result.");
        RequireContains(evidence, "`dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build` | PASS | 403 registered C# runner checks passed", "Evidence should record the current C# runner count.");
        RequireContains(evidence, "`dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate` | PASS | Exit code 0; Core Bootable: `yes`; Overall Status: `Degraded`", "Evidence should record the current core-validate result.");
        RequireContains(evidence, "30 findings, 1 error, 0 warnings, 29 info", "Evidence should record current core-validate finding counts.");
        RequireContains(evidence, "BlocksCoreBoot=`no`", "Evidence should separate degraded local-tool drift from Core boot.");
        RequireContains(evidence, "`git diff --check` | PASS | No whitespace errors", "Evidence should record the whitespace gate.");
    }

    public static void EvidenceLinksSprintFourPrerequisitesAndStatus()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var sprintStatus = ReadRepositoryFile(SprintStatusRelativePath);

        RequireContains(evidence, "Sprint 4 Prerequisite Evidence", "Evidence should link Sprint 4 prerequisites.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-readiness-toolchain-sync.md", "Evidence should link S4-01 readiness evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-entry-smoke.md", "Evidence should link S4-02 runtime entry evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-scenes-mcp.md", "Evidence should link S4-02 scene MCP evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md", "Evidence should link S4-03 Luban evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-config-runtime-bridge.md", "Evidence should link S4-04 config evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-resource-catalog-load.md", "Evidence should link S4-05 resource evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-loading-ui-adapter.md", "Evidence should link S4-06 loading UI evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md", "Evidence should link S4-07 smoke evidence.");

        for (var index = 1; index <= 7; index++)
        {
            var id = "S4-0" + index;
            RequireContains(evidence, "| " + id + " | done |", "Evidence should record " + id + " as done.");
            RequireSprintStatusDone(sprintStatus, id);
        }

        RequireContains(evidence, "S4-08 current sprint-status state is `ready-for-dev` before this story is closed", "Evidence should record current S4-08 status before story-done updates it.");
    }

    public static void EvidencePreservesS407LiveRuntimeBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var s407Evidence = ReadRepositoryFile(S407EvidenceRelativePath);

        RequireContains(evidence, "Live Runtime Boundary From S4-07", "Evidence should include the S4-07 runtime boundary.");
        RequireContains(evidence, "C# integration PASS, live Godot runtime FAIL at `Autoload/Core boot`, no confirmed transition to `MainMenu.tscn`", "Evidence should preserve the S4-07 mixed result.");
        RequireContains(evidence, "C# runner PASS does not prove live Godot editor play, headless startup, GdUnit, screenshot, export, or actual SceneTree transition.", "Evidence should reject false live-runtime proof.");
        RequireContains(s407Evidence, "Current verdict: `FINAL S4-07: C# INTEGRATION PASS / LIVE GODOT RUNTIME FAILS AT AUTOLOAD CORE BOOT`", "S4-07 evidence should still carry the failed runtime verdict.");
        RequireContains(s407Evidence, "Runtime stopped at failed phase `Autoload/Core boot`", "S4-07 evidence should still identify the failed phase.");

        RejectFalsePass(evidence, "Godot headless runtime start");
        RejectFalsePass(evidence, "Actual `.tscn` transition to `MainMenu.tscn`");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
    }

    public static void EvidenceRecordsGodotToolchainStatesHonestly()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Godot / Editor / Export State Matrix", "Evidence should include the Godot state matrix.");
        RequireContains(evidence, "| Godot MCP scene/resource inspection | UNAVAILABLE |", "MCP should remain unavailable unless a real run proves otherwise.");
        RequireContains(evidence, "| Godot editor manual play | NOT RUN |", "Manual editor play should remain not run.");
        RequireContains(evidence, "| Godot headless runtime start | FAIL |", "Headless should keep the S4-07 failure.");
        RequireContains(evidence, "| GdUnit project coverage | FAIL |", "GdUnit should keep the S4-07 failure.");
        RequireContains(evidence, "| Actual `.tscn` transition to `MainMenu.tscn` | FAIL |", "Live transition should remain failed.");
        RequireContains(evidence, "| Loading UI visual/status observation | NOT RUN |", "Loading UI visual proof should remain not run.");
        RequireContains(evidence, "| Screenshot evidence | NOT RUN |", "Screenshot should remain not run.");
        RequireContains(evidence, "| Export preset | MISSING |", "Export preset should be marked missing.");
        RequireContains(evidence, "| CI workflow | MISSING |", "CI workflow should be marked missing.");

        RejectFalsePass(evidence, "Godot MCP scene/resource inspection");
        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Godot headless runtime start");
        RejectFalsePass(evidence, "GdUnit project coverage");
        RejectFalsePass(evidence, "Actual `.tscn` transition to `MainMenu.tscn`");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
        RejectFalsePass(evidence, "Screenshot evidence");
        RejectFalsePass(evidence, "Export preset");
        RejectFalsePass(evidence, "CI workflow");
    }

    public static void EvidenceDefinesGateVerdictAndFollowUp()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Gate Verdict", "Evidence should include a gate verdict section.");
        RequireContains(evidence, "Command gate status: `PASS`", "Evidence should separate command gate success.");
        RequireContains(evidence, "Sprint 4 live runtime gate: `BLOCKED`", "Evidence should keep the live runtime gate blocked.");
        RequireContains(evidence, "Follow-up story required before unconditional Sprint 4 runtime approval: `S4-FIX-01 Godot C# Autoload Loader And Headless Runtime Boot Repair`", "Evidence should name the runtime blocker story.");
        RequireContains(evidence, "S4-11 owns export preset and CI preflight skeleton if those checks are not explicitly deferred", "Evidence should route export/CI follow-up to S4-11.");
        RequireContains(evidence, "Do not run `/smoke-check sprint`, `/team-qa sprint`, or `/gate-check` as an unconditional approval while the live runtime blocker remains open.", "Evidence should make post-gate workflow conditions explicit.");
    }

    public static void EvidenceStaysSanitizedAndInScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Safety And Scope Boundary", "Evidence should include safety and scope boundaries.");
        RequireContains(evidence, "No signing secrets, account tokens, credentials, or local AI state are recorded.", "Evidence should state secret redaction.");
        RequireContains(evidence, "This story does not implement GF-BUILD BuildCLI, export profiles, release signing, CDN upload, platform SDK automation, FairyGUI/UIForm, audio/input/camera, localization, gameplay, resource version manifests, patch catalogs, or the Godot runtime repair itself.", "Evidence should keep deferred systems out of scope.");
        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should avoid unnecessary machine-local absolute paths.");
        TestAssert.True(!evidence.Contains("| OK |", StringComparison.Ordinal), "Evidence should not use OK as a gate state.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not use TBD as a gate state.");
        TestAssert.True(!evidence.Contains("| PASS_WITH", StringComparison.Ordinal), "Evidence should not invent non-approved PASS states.");
    }

    public static void StoryAndEpicReferenceEvidenceAndTest()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, "ccgs-data/production/qa/evidence/sprint-4-build-test-evidence.md", "Story should cite the required evidence file.");
        RequireContains(story, "tests/integration/tools/Sprint4BuildTestGateEvidenceTests.cs", "Story should cite the evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark local evidence as created after implementation.");
        RequireEpicStoryStatusIsActiveOrComplete(epic);
        RequireContains(epic, "Sprint 4 gate evidence exists under `ccgs-data/production/qa/evidence/`", "Epic should define evidence as the gate artifact.");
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
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun or failed coverage passed: " + label);
    }

    private static void RequireSprintStatusDone(string sprintStatus, string id)
    {
        var marker = "  - id: \"" + id + "\"";
        var start = sprintStatus.IndexOf(marker, StringComparison.Ordinal);
        TestAssert.True(start >= 0, "sprint-status should include " + id);

        var next = sprintStatus.IndexOf("\n  - id:", start + marker.Length, StringComparison.Ordinal);
        var block = next >= 0 ? sprintStatus[start..next] : sprintStatus[start..];
        RequireContains(block, "status: done", "sprint-status should mark " + id + " done.");
    }

    private static void RequireEpicStoryStatusIsActiveOrComplete(string epic)
    {
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-sprint-4-build-test-smoke-gate-evidence.md", StringComparison.Ordinal));

        TestAssert.True(row is not null, "Epic should include the Story 001 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 001 as active or complete, not Todo or missing: " + row);
    }
}
