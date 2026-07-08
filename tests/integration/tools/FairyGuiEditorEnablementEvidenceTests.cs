internal static class FairyGuiEditorEnablementEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-editor-enable-import.md";
    private const string StoryThreeEvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-panel-installability.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/story-004-godot-editor-enablement-import-and-recovery-diagnostics.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/EPIC.md";

    public static void StoryThreePanelBlockerIsConsumedBeforeEditorAttempt()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var storyThreeEvidence = ReadRepositoryFile(StoryThreeEvidenceRelativePath);

        RequireContains(storyThreeEvidence, "Current implementation result: `S4_09_FIX_02_STORY_003_FAIRYGUI_PANEL_INSTALLABILITY_MANUAL_BLOCKER`", "Story 003 evidence should expose the manual blocker source.");
        RequireContains(storyThreeEvidence, "Story 004 handoff: `EDITOR_ENABLEMENT_READY_FOR_IMPORT_CHECK`.", "Story 003 should hand off editor enablement after descriptor staging.");
        RequireContains(evidence, "Source handoff: `ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-panel-installability.md`.", "Story 004 evidence should cite Story 003 handoff.");
        RequireContains(evidence, "Story 003 installability state: `CONSUMED`.", "Story 004 should consume Story 003 before editor validation.");
        RequireContains(evidence, "Current implementation result: `S4_09_FIX_02_STORY_004_EDITOR_ENABLEMENT_LOAD_PASS_VISUAL_NOT_RUN`", "Evidence should name Story 004 result.");
    }

    public static void EditorEnablementEvidenceUsesApprovedStateVocabulary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Approved editor/import states: `ENABLED`, `NOT_ENABLED`, `FAILED`, `NOT RUN`, `BLOCKED/NOT RUN`, `EDITOR_LOAD_PASS`.", "Evidence should declare the approved states.");
        RequireContains(evidence, "| FairyGUI editor plugin state | `ENABLED` |", "Editor plugin state should be explicit.");
        RequireContains(evidence, "| FairyGUI import state | `EDITOR_LOAD_PASS` |", "Import state should be explicit.");
        RequireContains(evidence, "| FairyGUI project setting side effects | `ENABLED_BY_DIRECT_FIX` |", "Project setting side effects should be recorded.");
        RejectContains(evidence, "| FairyGUI editor enablement | `PASS` |", "Evidence must not claim editor enablement pass.");
        RejectContains(evidence, "| FairyGUI import | `PASS` |", "Evidence must not claim import pass.");
    }

    public static void FailureDiagnosticsNameFirstFailingStageAndRecoveryBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "First incomplete stage: `visual walkthrough`.", "Evidence should name the remaining incomplete stage.");
        RequireContains(evidence, "| Install files | `LOCAL_STAGED` |", "Evidence should include install files stage.");
        RequireContains(evidence, "| `plugin.cfg` | `PRESENT` |", "Evidence should include plugin.cfg stage.");
        RequireContains(evidence, "| Editor enablement | `EDITOR_LOAD_PASS` |", "Evidence should include editor enablement stage.");
        RequireContains(evidence, "| Import | `EDITOR_LOAD_PASS` |", "Evidence should include import stage.");
        RequireContains(evidence, "| Project setting side effect | `ENABLED_BY_DIRECT_FIX` |", "Evidence should include project-setting side-effect stage.");
        RequireContains(evidence, "| Recovery required | `NOT RUN` |", "Evidence should include recovery stage.");
        RequireContains(evidence, "Next action: rerun the FairyGUI Loading -> Start/Home -> Game/Guide walkthrough as user-assisted runtime validation.", "Evidence should state the exact next action.");
    }

    public static void CoreDefaultAndFallbackRemainSafeWhenEnablementIsBlocked()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should preserve Core boot.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should preserve Default Flow.");
        RequireContains(evidence, "Godot-native Loading UI fallback remains active.", "Evidence should preserve fallback UI.");
        RequireContains(evidence, "| Core-only boot | `UNAFFECTED` |", "Evidence should keep Core unaffected.");
        RequireContains(evidence, "| Godot-native Loading UI fallback | `UNAFFECTED` |", "Evidence should keep fallback UI unaffected.");
        RejectContains(evidence, "Core-only boot | `BLOCKED`", "Evidence must not block Core boot.");
        RejectContains(evidence, "Godot-native Loading UI fallback | `BLOCKED`", "Evidence must not block fallback UI.");
    }

    public static void StoryFiveHandoffRequiresRuntimeObservation()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Story 005 handoff: `RUNTIME_WALKTHROUGH_READY_FOR_USER_ASSISTED_RERUN`.", "Evidence should define Story 005 handoff.");
        RequireContains(evidence, "Condition 1: local plugin descriptor exists at `addons/fairygui/plugin.cfg`.", "Evidence should record descriptor availability.");
        RequireContains(evidence, "Condition 2: Godot editor enablement/import is observed as `EDITOR_LOAD_PASS`.", "Evidence should require editor/import observation.");
        RequireContains(evidence, "Until runtime observation exists, visual walkthrough remains `BLOCKED/NOT RUN`.", "Evidence should keep runtime walkthrough blocked.");
        RejectContains(evidence, "| FairyGUI visual runtime walkthrough | `PASS` |", "Evidence must not claim runtime visual pass.");
    }

    public static void StoryEpicAndEvidenceAreActiveAndScoped()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite editor enablement evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiEditorEnablementEvidenceTests.cs", "Story should cite editor enablement tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_STORY_004_EDITOR_ENABLEMENT_LOAD_PASS_VISUAL_NOT_RUN`", "Story should record implementation result.");
        RequireContains(evidence, "This Story does not claim FairyGUI visual runtime walkthrough success.", "Evidence should keep scope explicit.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-godot-editor-enablement-import-and-recovery-diagnostics.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);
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
