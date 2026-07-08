internal static class FairyGuiUiFormEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-default-flow.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-005-default-flow-uiform-integration-evidence-and-fallback-gate.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/EPIC.md";

    public static void EvidenceRecordsDefaultFlowUiFormRouteCoverage()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `FAIRYGUI_UIFORM_STORY_005_DEFAULT_FLOW_ROUTE_READY`", "Evidence should record the Story 005 result marker.");
        RequireContains(evidence, "Expected UIForm visual path: `Loading -> Home -> Guide -> Home`.", "Evidence should record the expected visual path.");
        RequireContains(evidence, "`DefaultFlowUiFormRouteOptions`", "Evidence should document the route selection option.");
        RequireContains(evidence, "`DefaultFlowUiFormRouteController`", "Evidence should document the route controller.");
        RequireContains(evidence, "`GodotFairyGuiUiFormSurfaceHost`", "Evidence should document the production host boundary.");
        RequireContains(evidence, "`FairyGuiUiFormResourceCatalog`", "Evidence should document ProjectDefault catalog ownership.");
        RequireContains(evidence, "Godot-native fallback route remains available", "Evidence should explicitly preserve fallback.");
    }

    public static void EvidenceDistinguishesAutomatedManualHeadlessAndNotRunStates()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Automated C# integration | PASS |", "Evidence should record automated integration as PASS.");
        RequireContains(evidence, "| Godot editor visual UIForm walkthrough | PASS |", "Evidence should record the user-assisted editor visual PASS.");
        RequireContains(evidence, "| Godot headless UIForm walkthrough | NOT RUN |", "Evidence should distinguish headless status.");
        RequireContains(evidence, "| User-assisted Story 005 visual refresh | PASS |", "Evidence should record manual refresh as PASS after user verification.");
        RequireContains(evidence, "Story 005 now also has a fresh user-assisted visual refresh PASS recorded on 2026-07-02", "Evidence should separate prior gate proof from current production route proof.");
    }

    public static void EvidenceListsFailureDiagnosticsAndFallbackDecision()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Missing plugin | `gf.ui.fairygui.plugin_missing` |", "Evidence should list missing plugin diagnostics.");
        RequireContains(evidence, "| Disabled plugin | `gf.ui.fairygui.plugin_disabled` |", "Evidence should list disabled plugin diagnostics.");
        RequireContains(evidence, "| Missing package | `gf.ui.fairygui.package_missing` |", "Evidence should list missing package diagnostics.");
        RequireContains(evidence, "| Missing binding/navigation | `gf.ui.fairygui.uiform.navigation_target_missing` |", "Evidence should list missing binding diagnostics.");
        RequireContains(evidence, "| Runtime open failure | `gf.ui.fairygui.host_open_failed.test` |", "Evidence should list runtime open failure diagnostics.");
        RequireContains(evidence, "`DEGRADED_KEEP_MAIN_SCENE_AND_KEEP_GODOT_NATIVE_FALLBACK_AVAILABLE`", "Evidence should include the explicit degraded fallback decision.");
    }

    public static void EvidencePreservesInstallerAndFallbackHonesty()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "No automatic FairyGUI plugin installer PASS is claimed.", "Evidence should not claim one-click installer completion.");
        RequireContains(evidence, "Core-only boot: `PASS`.", "Evidence should record Core-only boot status.");
        RequireContains(evidence, "Godot-native Loading UI fallback: `PASS_WITH_NON_BLOCKING_DIAGNOSTIC`.", "Evidence should record fallback status precisely.");
        RequireContains(story, EvidenceRelativePath, "Story should cite Story 005 evidence.");
        RequireContains(epic, "005 | [Default Flow UIForm Integration Evidence And Fallback Gate]", "Epic should list Story 005.");
    }

    public static void EvidenceAndSourcesKeepCoreFairyGuiFree()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var coreRuntimeText = string.Join(
            "\n",
            Directory.GetFiles(
                    Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime"),
                    "*.cs",
                    SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));

        RequireContains(evidence, "Core leakage check: `PASS`.", "Evidence should record Core leakage status.");
        TestAssert.True(!coreRuntimeText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime must not depend on ProjectDefault.");
        TestAssert.True(!coreRuntimeText.Contains("FairyGUI", StringComparison.Ordinal), "Core runtime must not import FairyGUI symbols.");
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string text, string expected, string message)
    {
        TestAssert.True(text.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }
}
