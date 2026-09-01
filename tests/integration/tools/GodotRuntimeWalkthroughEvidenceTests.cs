internal static class GodotRuntimeWalkthroughEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-walkthrough.md";
    private const string SummaryEvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-end-to-end-runtime-smoke-evidence/story-003-godot-mcp-editor-headless-runtime-walkthrough-evidence.md";

    public static void EvidenceFileExistsAndDeclaresWalkthroughScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Sprint 4 Godot Runtime Walkthrough Evidence", "Evidence should declare Story 003 scope.");
        RequireContains(evidence, "Story 003: Godot MCP Editor Headless Runtime Walkthrough Evidence", "Evidence should name Story 003.");
        RequireContains(evidence, "`Autoload -> ProjectDefault -> Luban Config -> Resource -> Scene -> Loading UI -> MainMenu`", "Evidence should include the S4-07 runtime chain.");
        RequireContains(evidence, "Current result: `GODOT RUNTIME ATTEMPTED / HEADLESS FAIL`", "Evidence should record the current runtime attempt result.");
        RequireContains(evidence, "This evidence does not convert C# integration PASS into Godot runtime PASS.", "Evidence should preserve the false-positive boundary.");
    }

    public static void EvidenceRecordsMcpUnavailableWithExactPrimaryServerFailure()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Godot MCP configuration | PASS |", "Evidence should record that the MCP server is configured.");
        RequireContains(evidence, "`codex mcp list` shows `godot` enabled with `npx -y godot-mcp-server`", "Evidence should cite the MCP configuration proof.");
        RequireContains(evidence, "| Godot MCP editor status | UNAVAILABLE |", "Evidence should mark the editor-side MCP server unavailable.");
        RequireContains(evidence, "`mcp__godot.get_godot_status` returned `Failed to reach primary server: connect ECONNREFUSED 127.0.0.1:6506`", "Evidence should record the exact MCP status failure.");
        RequireContains(evidence, "| Godot MCP runtime status | UNAVAILABLE |", "Evidence should mark runtime helper status unavailable.");
        RequireContains(evidence, "| Godot MCP scene tree/resource inspection | UNAVAILABLE |", "Evidence should not claim MCP scene inspection when the server is unavailable.");
        RejectFalsePass(evidence, "Godot MCP editor status");
        RejectFalsePass(evidence, "Godot MCP runtime status");
        RejectFalsePass(evidence, "Godot MCP scene tree/resource inspection");
    }

    public static void EvidenceRecordsGodotCliHeadlessAndGdUnitAttempts()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Godot CLI version | PASS |", "Evidence should record the Godot binary version check.");
        RequireContains(evidence, "`~/Downloads/Godot.app/Contents/MacOS/Godot --version`", "Evidence should cite the Godot version command.");
        RequireContains(evidence, "`4.7.stable.official.5b4e0cb0f`", "Evidence should record the observed Godot version.");
        RequireContains(evidence, "| Godot headless project start | FAIL |", "Evidence should mark the headless project run failed.");
        RequireContains(evidence, "`~/Downloads/Godot.app/Contents/MacOS/Godot --headless --path . --quit`", "Evidence should cite the headless command.");
        RequireContains(evidence, "`No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs`", "Evidence should record the failed C# autoload loader.");
        RequireContains(evidence, "| GdUnit CLI run | FAIL |", "Evidence should mark GdUnit run as failed for usable project coverage.");
        RequireContains(evidence, "`GdUnit4 6.2.0-rc1`", "Evidence should record that the GdUnit tool was reached.");
        RequireContains(evidence, "`No test cases found, abort test run!`", "Evidence should record why GdUnit did not prove project runtime coverage.");
    }

    public static void EvidenceRecordsMainMenuReachabilityAndFailedPhase()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "MainMenu Reachability", "Evidence should include a MainMenu reachability section.");
        RequireContains(evidence, "| Runtime reached `MainMenu.tscn` | FAIL |", "Evidence should not claim MainMenu was reached.");
        RequireContains(evidence, "Failed phase: `Autoload/Core boot`", "Evidence should identify the failed phase.");
        RequireContains(evidence, "The Godot CLI run failed before `GameFrameworkRoot` could instantiate", "Evidence should explain why scene transition did not start.");
        RequireContains(evidence, "| Actual `.tscn` transition observation | FAIL |", "Summary matrix should treat the live transition as failed after the headless attempt.");
        RejectFalsePass(evidence, "Runtime reached `MainMenu.tscn`");
        RejectFalsePass(evidence, "Actual `.tscn` transition observation");
    }

    public static void EvidenceKeepsVisualScreenshotExportAndManualClaimsHonest()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Godot editor manual play | NOT RUN |", "Manual editor play should remain unclaimed.");
        RequireContains(evidence, "| Loading UI visual/status observation | NOT RUN |", "Loading UI visual proof should remain unclaimed.");
        RequireContains(evidence, "| Screenshot | NOT RUN |", "Screenshot should remain unclaimed.");
        RequireContains(evidence, "| Export presets | MISSING |", "Missing export presets should be recorded.");
        RequireContains(evidence, "| CI workflows | MISSING |", "Missing CI workflows should be recorded.");
        RequireContains(evidence, "No screenshot file was captured in this Story run.", "Evidence should explain screenshot status.");
        RequireContains(evidence, "No manual editor playthrough was executed in this Story run.", "Evidence should explain manual status.");
        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
        RejectFalsePass(evidence, "Screenshot");
        RejectFalsePass(evidence, "Export presets");
        RejectFalsePass(evidence, "CI workflows");
    }

    public static void SummaryEvidenceConsumesStoryThreeStatesAndStoryReferencesTest()
    {
        var summary = ReadRepositoryFile(SummaryEvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(summary, "Current verdict: `FINAL S4-07: C# INTEGRATION PASS / LIVE GODOT RUNTIME FAILS AT AUTOLOAD CORE BOOT`", "S4-07 summary should include the final Story 004 verdict.");
        RequireContains(summary, "| Godot MCP scene/resource inspection for S4-07 | UNAVAILABLE | Story 003 |", "Summary should consume the MCP unavailable state.");
        RequireContains(summary, "| Godot headless | FAIL | Story 003 |", "Summary should consume the headless failure state.");
        RequireContains(summary, "| GdUnit | FAIL | Story 003 |", "Summary should consume the GdUnit failure state.");
        RequireContains(summary, "| Actual `.tscn` transition observation | FAIL | Story 003 |", "Summary should consume the transition failure state.");
        RequireContains(summary, "| Export/CI coverage | MISSING | Story 003 or S4-08/S4-11 |", "Summary should consume missing export/CI state.");
        RequireContains(summary, "| Story 003: Godot MCP Editor Headless Runtime Walkthrough Evidence | PASS |", "Summary should mark the Story 003 evidence story complete without claiming runtime PASS.");
        RequireContains(summary, "Run S4-08 after Story 004 code review and story completion", "Summary should advance the handoff from Story 004 to S4-08.");
        RequireContains(summary, "tests/integration/tools/GodotRuntimeWalkthroughEvidenceTests.cs", "Summary should cite the Story 003 evidence test.");
        RequireContains(story, "tests/integration/tools/GodotRuntimeWalkthroughEvidenceTests.cs", "Story should cite the automated evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story test evidence status should be updated after implementation.");
    }

    public static void EvidenceAvoidsLocalLeaksAndUnapprovedRuntimePasses()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should avoid absolute local user paths.");
        TestAssert.True(!evidence.Contains("| Godot editor manual play | PASS |", StringComparison.Ordinal), "Manual editor play should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| Godot headless | PASS |", StringComparison.Ordinal), "Headless should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| GdUnit | PASS |", StringComparison.Ordinal), "GdUnit should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| Actual `.tscn` transition observation | PASS |", StringComparison.Ordinal), "Live transition should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| Loading UI visual/status observation | PASS |", StringComparison.Ordinal), "Loading UI visual proof should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| Screenshot | PASS |", StringComparison.Ordinal), "Screenshot should not be a false PASS.");
        TestAssert.True(!evidence.Contains("| Export/CI coverage | PASS |", StringComparison.Ordinal), "Export/CI should not be a false PASS.");
        RequireContains(evidence, "no credentials", "Evidence should include sanitized diagnostics guidance.");
        RequireContains(evidence, "no tokens", "Evidence should include token redaction guidance.");
        RequireContains(evidence, "no local AI state", "Evidence should include local AI state guidance.");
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
}
