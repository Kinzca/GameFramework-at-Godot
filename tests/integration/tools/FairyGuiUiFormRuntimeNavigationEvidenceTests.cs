internal static class FairyGuiUiFormRuntimeNavigationEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-navigation.md";
    private const string StackEvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-runtime-stack.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/fairygui-uiform-runtime-stack-and-navigation/story-005-runtime-navigation-smoke-and-fallback-gate.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/fairygui-uiform-runtime-stack-and-navigation/EPIC.md";

    public static void EvidenceMatrixSeparatesAutomatedManualHeadlessAndNotRunStates()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `FAIRYGUI_UIFORM_RUNTIME_NAVIGATION_STORY_005_VISUAL_PASS`", "Evidence should record the Story 005 result marker.");
        RequireContains(evidence, "| Automated C# stack/navigation route | PASS |", "Evidence should record C# route coverage as PASS.");
        RequireContains(evidence, "| Godot editor/user-assisted visual walkthrough after Story 004 stack-route refactor | PASS |", "Evidence should record the user-assisted editor visual status.");
        RequireContains(evidence, "| Godot non-headless automated UIForm walkthrough | PASS |", "Evidence should record the non-headless automated walkthrough status.");
        RequireContains(evidence, "| Godot headless UIForm walkthrough | PASS WITH WARNINGS |", "Evidence should keep headless UIForm status separate.");
        RequireContains(evidence, "| GdUnit UIForm walkthrough | PASS WITH WARNINGS |", "Evidence should keep GdUnit status separate.");
        RequireContains(evidence, "| Export/CI UIForm route proof | PASS WITH WARNINGS |", "Evidence should keep export/CI status separate.");
        RequireContains(evidence, "--gf-uiform-auto-walkthrough", "Evidence should cite the explicit automation switch.");
        RequireContains(evidence, "GF_GDUNIT_UIFORM_WALKTHROUGH", "Evidence should cite the GdUnit walkthrough probe marker.");
        RequireContains(evidence, "Godot editor visual PASS is based on the user-assisted walkthrough recorded above.", "Evidence should separate C# proof from manual visual proof.");
        RejectContains(evidence, "| Godot editor/user-assisted visual walkthrough after Story 004 stack-route refactor | NOT RUN |", "Fresh editor visual should no longer be marked NOT RUN.");
        RejectContains(evidence, "| Godot headless UIForm walkthrough | PASS |", "Headless should not be marked visual PASS.");
    }

    public static void RuntimeVisualSmokeRecordsFirstBlockerInsteadOfFalsePass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Target visual route: `Loading -> Home -> Guide -> Home`.", "Evidence should name the target visual route.");
        RequireContains(evidence, "| Loading | PASS |", "Loading should be marked PASS after the user-assisted rerun.");
        RequireContains(evidence, "| Home | PASS |", "Home should be marked PASS after the user-assisted rerun.");
        RequireContains(evidence, "| Guide | PASS |", "Guide should be marked PASS after the user-assisted rerun.");
        RequireContains(evidence, "| Guide back to Home | PASS |", "Back navigation should be marked PASS after the user-assisted rerun.");
        RequireContains(evidence, "First incomplete stage: `none`.", "Evidence should state that no editor visual stage remains incomplete.");
        RequireContains(evidence, "Blocker: `none_for_godot_editor_visual_walkthrough`.", "Evidence should clear the editor visual blocker.");
        RequireContains(evidence, "Runtime observability: Godot Output prints `GF_UIFORM_ROUTE` and `GF_UIFORM_NAV`", "Evidence should tie visual success to the route probes.");
    }

    public static void FailureDiagnosticsAndFallbackDecisionsAreExplicit()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Missing FairyGUI plugin | `gf.ui.fairygui.plugin_missing` | ProjectDefault/FairyGUI adapter | DEGRADED | `USE_GODOT_NATIVE_FALLBACK_CORE_BOOT_UNBLOCKED` |", "Missing plugin diagnostics should be explicit.");
        RequireContains(evidence, "| Disabled FairyGUI plugin | `gf.ui.fairygui.plugin_disabled` | ProjectDefault/FairyGUI adapter | DEGRADED | `USE_GODOT_NATIVE_FALLBACK_CORE_BOOT_UNBLOCKED` |", "Disabled plugin diagnostics should be explicit.");
        RequireContains(evidence, "| Missing package/resource | `gf.ui.fairygui.route.resource_unresolved` | GF-RESOURCE / ProjectDefault UIForm catalog | DEGRADED | `PRESERVE_CURRENT_ROUTE_OR_USE_GODOT_NATIVE_FALLBACK` |", "Missing package diagnostics should be explicit.");
        RequireContains(evidence, "| Missing generated binding/navigation target | `gf.ui.fairygui.uiform.navigation_target_missing` | ProjectDefault generated binding host | DEGRADED | `ROLL_BACK_HALF_OPEN_SURFACE_KEEP_PRIOR_ROUTE` |", "Missing binding diagnostics should be explicit.");
        RequireContains(evidence, "| Route failure | `gf.ui.fairygui.route.stack_open_failed` | ProjectDefault screen router / UIForm stack | DEGRADED | `PRESERVE_CURRENT_ROUTE_OR_USE_GODOT_NATIVE_FALLBACK` |", "Route failure diagnostics should be explicit.");
        RequireContains(evidence, "| Modal/stack failure | `gf.ui.fairygui.popup_modal.host_close_failed` | ProjectDefault popup/modal controller | DEGRADED | `KEEP_HANDLE_FOR_RETRY_CORE_BOOT_UNBLOCKED` |", "Modal/stack diagnostics should be explicit.");
        RequireContains(evidence, "Every listed failure path has `BlocksCoreBoot=false`.", "Evidence should preserve Core boot across failure paths.");
    }

    public static void CoreFallbackAndInstallerStateRemainHonest()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Core-only boot: `NON_BLOCKED`.", "Evidence should keep Core-only boot non-blocked.");
        RequireContains(evidence, "Godot-native fallback route: `NON_BLOCKED`.", "Evidence should keep native fallback non-blocked.");
        RequireContains(evidence, "FairyGUI local/manual/plugin state: `LOCAL_PLUGIN_AVAILABLE_MANUAL_STATE_SEPARATE_FROM_INSTALLER`.", "Evidence should separate local plugin state.");
        RequireContains(evidence, "Automatic one-click FairyGUI installer claim: `NOT CLAIMED`.", "Evidence should reject one-click installer completion.");
        RequireContains(evidence, "No automatic plugin install, download, enablement, export, signing, CDN, platform SDK, localization refresh, HUD, audio/input/camera, or gameplay claim is introduced by this Story.", "Evidence should keep scope tight.");
        RejectContains(evidence, "Automatic one-click FairyGUI installer claim: `PASS`.", "Evidence must not claim automatic install completion.");
    }

    public static void StoryEpicAndStackEvidenceAreSynchronized()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var stackEvidence = ReadRepositoryFile(StackEvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, StackEvidenceRelativePath, "Runtime navigation evidence should cite the stack evidence.");
        RequireContains(stackEvidence, "FAIRYGUI_UIFORM_RUNTIME_STACK_STORY_005_VISUAL_PASS", "Stack evidence should include the Story 005 visual pass marker.");
        RequireContains(stackEvidence, "Manual/Godot visual walkthrough after Story 004 stack-route integration: PASS", "Stack evidence should record the fresh visual pass.");
        RequireContains(story, EvidenceRelativePath, "Story should cite runtime navigation evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiUiFormRuntimeNavigationEvidenceTests.cs", "Story should cite the evidence-matrix test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created after implementation.");
        RequireContains(story, "Current implementation result: `FAIRYGUI_UIFORM_RUNTIME_NAVIGATION_STORY_005_VISUAL_PASS`", "Story should record the implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-runtime-navigation-smoke-and-fallback-gate.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(row!.Contains("| Complete |", StringComparison.Ordinal), "Epic should mirror Story 005 as complete: " + row);
        RequireContains(epic, "status: \"Complete\"", "Epic frontmatter should be complete after the visual route proof.");
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message + " Unexpected: " + unexpected);
    }
}
