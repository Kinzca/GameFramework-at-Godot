internal static class FairyGuiRuntimeWalkthroughRerunTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-runtime-walkthrough.md";
    private const string StoryFourEvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-editor-enable-import.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/story-005-runtime-walkthrough-rerun-and-production-uiform-gate-decision.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/EPIC.md";

    public static void StoryFourEditorHandoffIsConsumedBeforeRuntimeDecision()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var storyFourEvidence = ReadRepositoryFile(StoryFourEvidenceRelativePath);

        RequireContains(storyFourEvidence, "Current implementation result: `S4_09_FIX_02_STORY_004_EDITOR_ENABLEMENT_LOAD_PASS_VISUAL_NOT_RUN`", "Story 004 evidence should expose editor/import load result.");
        RequireContains(storyFourEvidence, "Story 005 handoff: `RUNTIME_WALKTHROUGH_READY_FOR_USER_ASSISTED_RERUN`.", "Story 004 should define Story 005 handoff.");
        RequireContains(evidence, "Source handoff: `ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-editor-enable-import.md`.", "Story 005 evidence should cite Story 004 handoff.");
        RequireContains(evidence, "Story 004 editor/import state: `CONSUMED`.", "Story 005 should consume Story 004 before runtime decision.");
        RequireContains(evidence, "Current implementation result: `S4_09_FIX_02_STORY_005_RUNTIME_WALKTHROUGH_PASS_USER_ASSISTED`", "Evidence should name Story 005 result.");
    }

    public static void RuntimeWalkthroughUsesApprovedStageVocabulary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Approved runtime stage states: `PASS`, `FAIL`, `NOT RUN`, `BLOCKED/NOT RUN`.", "Evidence should declare approved stage states.");
        RequireContains(evidence, "| Plugin descriptor | `PASS` |", "Plugin descriptor stage should be explicit.");
        RequireContains(evidence, "| Editor enable/import | `PASS` |", "Editor enable/import stage should be explicit.");
        RequireContains(evidence, "| Loading | `PASS` |", "Loading stage should be explicit.");
        RequireContains(evidence, "| Home | `PASS` |", "Home stage should be explicit.");
        RequireContains(evidence, "| Guide | `PASS` |", "Guide stage should be explicit.");
        RequireContains(evidence, "| Guide back to Home | `PASS` |", "Guide back stage should be explicit.");
        RequireContains(evidence, "| FairyGUI visual runtime walkthrough | `PASS` |", "Evidence should claim runtime visual pass only after user-assisted observation.");
    }

    public static void RuntimeWalkthroughOnlyAttemptsVisualFlowWhenPluginIsReady()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Visual runtime attempt policy: `USER_ASSISTED_RECORDED`.", "Evidence should record user-assisted observation.");
        RequireContains(evidence, "Loading -> Home -> Guide", "Evidence should name the target visual flow.");
        RequireContains(evidence, "Legacy planning labels map as follows: `Start/Home` means the current `Home` package", "Evidence should map legacy planning labels to current UI names.");
        RequireContains(evidence, "| Loading | `ui.fairygui.loading` |", "Evidence should include the loading key.");
        RequireContains(evidence, "| Home | `ui.fairygui.start` |", "Evidence should include the home key.");
        RequireContains(evidence, "| Guide | `ui.fairygui.game` |", "Evidence should include the guide key.");
        RequireContains(evidence, "| Godot editor/runtime/manual walkthrough | `PASS` |", "Manual walkthrough should be recorded as pass.");
        RequireContains(evidence, "No row relies only on assumed runtime behavior", "Evidence should reject assumed visual state.");
    }

    public static void FinalDecisionAndProductionUiFormGateAreExplicit()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Final runtime decision: `PASS`", "Evidence should record final runtime decision.");
        RequireContains(evidence, "Allowed final runtime decision values are exactly: `PASS`, `FAIL`, `BLOCKED/NOT RUN`.", "Evidence should define final decision vocabulary.");
        RequireContains(evidence, "Production FairyGUI UIForm Epic gate: `ALLOWED`.", "Production UIForm gate should be explicit.");
        RequireContains(evidence, "First incomplete stage: `none`.", "Evidence should name that no walkthrough stage remains incomplete.");
        RequireContains(evidence, "Next action: start `FairyGUI UIForm Lifecycle And Generated Binding` stories from this PASS gate.", "Evidence should state the exact next action.");
        RejectContains(evidence, "Production FairyGUI UIForm Epic gate: `BLOCKED`.", "Production UIForm should not remain blocked after runtime PASS.");
    }

    public static void CoreFallbackAndContractsRemainFairyGuiFree()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should preserve Core boot.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should preserve Default Flow.");
        RequireContains(evidence, "Godot-native Loading UI fallback remains available.", "Evidence should preserve fallback UI.");
        RequireContains(evidence, "Core UI service contract remains FairyGUI-free.", "Evidence should keep Core contracts clean.");
        RequireContains(evidence, "| Core-only boot | `UNAFFECTED` |", "Evidence should keep Core unaffected.");
        RequireContains(evidence, "| Godot-native Loading UI fallback | `UNAFFECTED` |", "Evidence should keep fallback UI unaffected.");
        RejectContains(evidence, "Core-only boot | `BLOCKED`", "Evidence must not block Core boot.");
    }

    public static void StoryEpicAndEvidenceAreActiveAndScoped()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite runtime walkthrough rerun evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiRuntimeWalkthroughRerunTests.cs", "Story should cite runtime walkthrough rerun tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_STORY_005_RUNTIME_WALKTHROUGH_PASS_USER_ASSISTED`", "Story should record implementation result.");
        RequireContains(evidence, "This Story does not implement production FairyGUI UIForm lifecycle.", "Evidence should keep scope explicit.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-runtime-walkthrough-rerun-and-production-uiform-gate-decision.md", StringComparison.Ordinal));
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
