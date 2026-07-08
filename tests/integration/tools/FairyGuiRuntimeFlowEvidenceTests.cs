internal static class FairyGuiRuntimeFlowEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-fairygui-runtime-flow.md";
    private const string HandoffRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-runtime-handoff.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-005-runtime-flow-walkthrough-and-spike-verdict.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/EPIC.md";

    public static void FinalVerdictIsBlockedNotRunAndUsesApprovedVocabulary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_STORY_005_FAIRYGUI_RUNTIME_FLOW_BLOCKED_NOT_RUN`", "Evidence should name the Story 005 result.");
        RequireContains(evidence, "Final Spike verdict: `BLOCKED/NOT RUN`", "Evidence should record the final Spike verdict.");
        RequireContains(evidence, "Allowed final verdict values for this Spike are exactly: `PASS`, `FAIL`, `BLOCKED/NOT RUN`.", "Evidence should define approved verdict vocabulary.");
        RejectContains(evidence, "Final Spike verdict: `PASS`", "Evidence must not claim PASS without runtime observation.");
        RejectContains(evidence, "Final Spike verdict: `READY`", "Evidence must not use non-story verdict vocabulary.");
    }

    public static void EvidenceConsumesHandoffAndNamesUserAssistedRerunBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var handoff = ReadRepositoryFile(HandoffRelativePath);

        RequireContains(handoff, "| FairyGUI execution condition for S4-09 Story 005 | `USER_ASSISTED_RUNTIME_RERUN_READY` |", "Handoff should classify FairyGUI as ready for user-assisted rerun.");
        RequireContains(handoff, "| S4-09 runtime walkthrough | `READY_FOR_USER_ASSISTED_RERUN` |", "Handoff should unblock runtime walkthrough rerun after local staging.");
        RequireContains(evidence, "Source handoff: `ccgs-data/production/qa/evidence/s4-09-fix-runtime-handoff.md`", "Evidence should cite the handoff file.");
        RequireContains(evidence, "Current direct fix provides a local FairyGUI editor/runtime plugin descriptor at `addons/fairygui/plugin.cfg`", "Evidence should frame the descriptor as current local staging.");
        RequireContains(evidence, "| FairyGUI execution condition for S4-09 Story 005 | `USER_ASSISTED_RUNTIME_RERUN_READY` |", "Evidence should consume user-assisted rerun state.");
        RequireContains(evidence, "| FairyGUI local plugin descriptor | `PRESENT` |", "Evidence should record present plugin descriptor.");
        RequireContains(evidence, "`addons/fairygui/plugin.cfg`", "Evidence should name the exact descriptor path.");
    }

    public static void EvidenceRecordsTargetFlowAndUserAssistedStepsAsNotRun()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Loading -> Start/Home -> Game/Guide", "Evidence should name the target visual flow.");
        RequireContains(evidence, "| Loading | `ui.fairygui.loading` |", "Evidence should include the loading key.");
        RequireContains(evidence, "| Start/Home | `ui.fairygui.start` |", "Evidence should include the start/home key.");
        RequireContains(evidence, "| Game/Guide | `ui.fairygui.game` |", "Evidence should include the game/guide key.");
        RequireContains(evidence, "| Godot editor/runtime/manual walkthrough | `USER-ASSISTED REQUIRED` |", "Manual walkthrough should require user-assisted runtime validation.");
        RequireContains(evidence, "| Loading visible | `NOT RUN` |", "Loading visibility should not be claimed.");
        RequireContains(evidence, "| Start/Home visible | `NOT RUN` |", "Start/Home visibility should not be claimed.");
        RequireContains(evidence, "| Game/Guide visible | `NOT RUN` |", "Game/Guide visibility should not be claimed.");
        RequireContains(evidence, "| Interactions/transitions respond | `NOT RUN` |", "Interactions should not be claimed.");
    }

    public static void EvidenceIdentifiesFirstFailingStageAndNextAction()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "First incomplete stage: `user-assisted visual walkthrough`.", "Evidence should identify the remaining incomplete stage.");
        RequireContains(evidence, "Keep one-click install blocked until a fixed zip source exists", "Evidence should preserve the packaging next action.");
        RequireContains(evidence, "user manually runs and records the FairyGUI walkthrough", "Evidence should provide the manual-assisted next action.");
        RequireContains(evidence, "| Godot FairyGUI plugin descriptor exists | `PASS / LOCAL_STAGED` |", "Runtime boundary should pass at the descriptor check.");
        RequireContains(evidence, "| FairyGUI visual `Loading -> Start/Home -> Game/Guide` flow | `BLOCKED/NOT RUN` |", "Runtime boundary should keep visual flow blocked.");
    }

    public static void EvidenceRejectsFalseRuntimePassAndCSharpSubstitution()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "C# tests validating evidence structure.", "Evidence should reject C# tests as visual proof.");
        RequireContains(evidence, "Migrated `_fui.bytes` files.", "Evidence should reject migrated bytes as visual proof.");
        RequireContains(evidence, "`FairyGuiAdapterProofPath` open/close plans.", "Evidence should reject adapter plans as visual proof.");
        RequireContains(evidence, "| FairyGUI visual runtime proof | `REJECTED` |", "Evidence should reject visual proof claims.");
        RequireContains(evidence, "| C# runner substitutes for visual proof | `REJECTED` |", "Evidence should reject source-level substitution.");
        RequireContains(evidence, "| Template bytes prove runtime success | `REJECTED` |", "Evidence should reject package-byte runtime proof.");
        RejectContains(evidence, "| FairyGUI visual runtime proof | `PASS` |", "Evidence must not claim visual runtime pass.");
        RejectContains(evidence, "C# runner substitutes for visual proof | `PASS`", "Evidence must not use C# runner as visual proof.");
    }

    public static void StoryEpicAndEvidenceAreActiveAndScoped()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite runtime flow evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiRuntimeFlowEvidenceTests.cs", "Story should cite runtime flow tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_STORY_005_FAIRYGUI_RUNTIME_FLOW_BLOCKED_NOT_RUN`", "Story should record implementation result.");
        RequireContains(evidence, "This Story consumes that handoff as the current runtime truth.", "Evidence should keep handoff ownership explicit.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-runtime-flow-walkthrough-and-spike-verdict.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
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
