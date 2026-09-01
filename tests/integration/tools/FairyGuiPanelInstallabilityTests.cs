using GameFrameworkManager.Core.Services;

internal static class FairyGuiPanelInstallabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-panel-installability.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/story-003-manifest-and-panel-installability-upgrade-or-blocker.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/EPIC.md";
    private const string StoryTwoEvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-addon-layout.md";

    public static void StoryTwoLayoutProofIsConsumedBeforeManifestDecision()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var storyTwoEvidence = ReadRepositoryFile(StoryTwoEvidenceRelativePath);

        RequireContains(storyTwoEvidence, "Live `framework.addons.json` fairygui state | `MANUAL_ONLY`", "Story 002 should leave live FairyGUI manifest manual.");
        RequireContains(storyTwoEvidence, "Story 003 may upgrade `framework.addons.json` or keep FairyGUI blocked", "Story 002 should hand the manifest decision to Story 003.");
        RequireContains(evidence, "Story 002 package layout proof: `CONSUMED`.", "Story 003 evidence should consume Story 002.");
        RequireContains(evidence, "Manifest decision: `REMAIN_MANUAL`.", "Story 003 should record the selected manifest path.");
        RequireContains(evidence, "No fixed reproducible FairyGUI zip source currently produces final `addons/fairygui/plugin.cfg` in the live checkout.", "Evidence should state why the manifest is not upgraded.");
    }

    public static void ManifestKeepsFairyGuiManualWithPreciseBlocker()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, "framework.addons.json"));
        var addon = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));
        var report = ProjectDefaultMiddlewarePanelPresenter.Present(root);
        var row = report.Rows.SingleOrDefault(item => item.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));

        TestAssert.True(addon is not null, "framework.addons.json should contain fairygui.");
        TestAssert.Equal("local_directory", addon!.SourceKind);
        TestAssert.Equal("0.2.4-framework-pin", addon.Version);
        TestAssert.Equal(string.Empty, addon.SourceUrl);
        TestAssert.Equal("packages/fairygui/payload", addon.SourcePath);
        TestAssert.Equal("addons/fairygui", addon.TargetPath);
        TestAssert.Equal(string.Empty, addon.ArchiveSubdir);
        TestAssert.True(addon.EnablePlugin, "FairyGUI should preserve plugin enablement intent for later adapter work.");
        TestAssert.Equal("fairygui", addon.PluginName);
        TestAssert.True(addon.IsInstallable, "The repository-owned FairyGUI payload should be one-click installable.");

        TestAssert.True(row is not null, "Panel report should contain the FairyGUI row.");
        TestAssert.Equal("LOCAL_DIRECTORY", row!.SourceState);
        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", row.Installability);
        TestAssert.True(row.CanInstallFromPanel, "Panel should expose a one-click install button for the repository package.");
        TestAssert.Equal(string.Empty, row.ManualBlocker);
        RequireContains(row.InstallCommand, "install-addon fairygui", "Panel should expose the deterministic install command.");
    }

    public static void PanelReportSeparatesManualInstallPlanLocalLockEditorAndReadiness()
    {
        var report = ProjectDefaultMiddlewarePanelPresenter.Present(TestRepository.FindRepositoryRoot());
        var fairyGui = Row(report, "fairygui");

        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", fairyGui.Installability);
        TestAssert.Equal("ABSENT", fairyGui.LockState);
        TestAssert.Equal("TARGET_MISSING", fairyGui.LocalFilePresence);
        TestAssert.Equal("NOT_ENABLED", fairyGui.EditorPluginEnablement);
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", fairyGui.ProjectReadiness);

        using var temp = new TempProject();
        CopyRepositoryFile("framework.addons.json", temp.Root);
        File.WriteAllText(Path.Combine(temp.Root, "project.godot"), "");

        var installPlanReport = ProjectDefaultMiddlewarePanelPresenter.Present(temp.Root);
        var soundManager = Row(installPlanReport, "sound_manager");

        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", soundManager.Installability);
        TestAssert.Equal("ABSENT", soundManager.LockState);
        TestAssert.Equal("TARGET_MISSING", soundManager.LocalFilePresence);
        TestAssert.Equal("NOT_ENABLED", soundManager.EditorPluginEnablement);
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", soundManager.ProjectReadiness);
        TestAssert.True(soundManager.ProjectReadiness != "READY", "Install plan availability must remain separate from project readiness.");

        RequireContains(string.Join('\n', report.EvidenceBoundaries), "CLI file installation:", "Report should separate CLI file installation.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Local file presence:", "Report should separate local file presence.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Godot editor plugin enablement:", "Report should separate editor enablement.");
        RequireContains(string.Join('\n', report.EvidenceBoundaries), "Project readiness:", "Report should separate project readiness.");
    }

    public static void FalseReadyClaimsAreRejectedForFairyGuiRuntime()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var project = ReadRepositoryFile("project.godot");
        var lockFile = new LockFileService().Load(Path.Combine(root, "framework.addons.lock.json"));

        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "fairygui"), "FairyGUI lock entry must remain absent for this Story.");
        TestAssert.True(project.Contains("res://addons/fairygui/plugin.cfg", StringComparison.OrdinalIgnoreCase), "Current direct fix should enable FairyGUI in project.godot.");

        RequireContains(evidence, "| FairyGUI panel installability | `MANUAL_ONLY` |", "Evidence should record the panel state.");
        RequireContains(evidence, "| FairyGUI project readiness | `LOCAL_PLUGIN_READY_MANUAL` |", "Evidence should record local manual readiness.");
        RequireContains(evidence, "| FairyGUI visual runtime walkthrough | `BLOCKED/NOT RUN` |", "Evidence should keep visual runtime blocked.");
        RejectContains(evidence, "| FairyGUI automatic install | `PASS` |", "Evidence must not claim automatic install success.");
        RejectContains(evidence, "| FairyGUI editor enablement | `PASS` |", "Evidence must not claim editor enablement success.");
        RejectContains(evidence, "| FairyGUI visual runtime walkthrough | `PASS` |", "Evidence must not claim runtime visual success.");
    }

    public static void EvidenceDocumentsStoryFourHandoffAndCoreFallback()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_FIX_02_STORY_003_FAIRYGUI_PANEL_INSTALLABILITY_MANUAL_BLOCKER`", "Evidence should record Story 003 result.");
        RequireContains(evidence, "Story 004 handoff: `EDITOR_ENABLEMENT_READY_FOR_IMPORT_CHECK`.", "Evidence should define Story 004 handoff.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep Core boot non-blocked.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should keep Default Flow fallback non-blocked.");
        RequireContains(evidence, "Godot-native Loading UI remains the active fallback.", "Evidence should preserve fallback UI.");
        RequireContains(evidence, "tests/integration/tools/FairyGuiPanelInstallabilityTests.cs", "Evidence should cite the targeted test.");
    }

    public static void StoryAndEpicReferencePanelInstallabilityEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite FairyGUI panel installability evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiPanelInstallabilityTests.cs", "Story should cite the targeted test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_STORY_003_FAIRYGUI_PANEL_INSTALLABILITY_MANUAL_BLOCKER`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-003-manifest-and-panel-installability-upgrade-or-blocker.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 003 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 003 as active or complete: " + row);
    }

    private static GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelRow Row(
        GameFrameworkManager.Core.Models.ProjectDefaultMiddlewarePanelReport report,
        string id)
    {
        var row = report.Rows.SingleOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        TestAssert.True(row is not null, "Expected middleware row: " + id);
        return row!;
    }

    private static void CopyRepositoryFile(string relativePath, string destinationRoot)
    {
        var source = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        var target = Path.Combine(destinationRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: true);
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
