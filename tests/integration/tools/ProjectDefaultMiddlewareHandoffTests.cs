using GameFrameworkManager.Core.Services;

internal static class ProjectDefaultMiddlewareHandoffTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-runtime-handoff.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/story-005-runtime-spike-handoff-and-middleware-boundary-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/EPIC.md";
    private const string FairyGuiRuntimeSpikeStoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-005-runtime-flow-walkthrough-and-spike-verdict.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string ProjectRelativePath = "project.godot";

    public static void FairyGuiRuntimeSpikeHandoffRecordsPackagingRequiredState()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var fairyGui = manifest.Addons.Single(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));
        var panelReport = ProjectDefaultMiddlewarePanelPresenter.Present(root);
        var fairyGuiRow = panelReport.Rows.Single(row => row.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));

        TestAssert.Equal("manual", fairyGui.SourceKind);
        TestAssert.True(!fairyGui.IsInstallable, "FairyGUI must remain non-installable until a standard addon payload is validated.");
        TestAssert.Equal("MANUAL_ONLY", fairyGuiRow.Installability);
        TestAssert.Equal("LOCAL_PLUGIN_READY_MANUAL", fairyGuiRow.ProjectReadiness);

        RequireContains(evidence, "| FairyGUI execution condition for S4-09 Story 005 | `USER_ASSISTED_RUNTIME_RERUN_READY` |", "Handoff should classify FairyGUI as ready for user-assisted rerun.");
        RequireContains(evidence, "| FairyGUI panel installability | `MANUAL_ONLY` |", "Handoff should keep FairyGUI manual-only.");
        RequireContains(evidence, "| S4-09 runtime walkthrough | `READY_FOR_USER_ASSISTED_RERUN` |", "Handoff should unblock runtime walkthrough rerun after local staging.");
        RequireContains(evidence, "`addons/fairygui/plugin.cfg` exists and is enabled", "Handoff should name the local plugin descriptor state.");
        RejectContains(evidence, "| FairyGUI execution condition for S4-09 Story 005 | `PINNED_INSTALLABLE` |", "Handoff must not promote FairyGUI to pinned installable.");
    }

    public static void SoundManagerAudioAdapterHandoffSeparatesInstallPlanFromRuntimeAdapter()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var soundManager = manifest.Addons.Single(entry => entry.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var panelReport = ProjectDefaultMiddlewarePanelPresenter.Present(root);
        var soundManagerRow = panelReport.Rows.Single(row => row.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));

        TestAssert.True(soundManager.IsInstallable, "SoundManager should have a pinned file-install plan.");
        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "sound_manager"), "SoundManager must not be treated as installed before lock evidence exists.");
        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", soundManagerRow.Installability);
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", soundManagerRow.ProjectReadiness);

        RequireContains(evidence, "| SoundManager panel installability | `INSTALL_PLAN_AVAILABLE` |", "Handoff should record file-install plan availability.");
        RequireContains(evidence, "| SoundManager local install state | `NOT_INSTALLED` |", "Handoff should not claim local install.");
        RequireContains(evidence, "| SoundManager editor enablement | `NOT_ENABLED / NOT RUN` |", "Handoff should not claim editor enablement.");
        RequireContains(evidence, "| Formal audio adapter Epic needed | `YES` |", "Handoff should require a later audio adapter Epic.");
        RequireContains(evidence, "`IAudioService` / SoundManager adapter is not implemented", "Handoff should separate plugin installability from runtime audio integration.");
        RejectContains(evidence, "| SoundManager audio adapter | PASS |", "Handoff must not claim audio adapter success.");
    }

    public static void HandoffPreservesCoreDefaultFlowAndNativeLoadingFallback()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Core-only boot | `AVAILABLE` / `BlocksCoreBoot=no` |", "Handoff should preserve Core-only boot.");
        RequireContains(evidence, "| Default Flow | `AVAILABLE` / `BlocksDefaultFlow=no` |", "Handoff should preserve Default Flow fallback.");
        RequireContains(evidence, "| Godot-native Loading UI fallback | `AVAILABLE` |", "Handoff should preserve Godot-native Loading UI fallback.");
        RequireContains(evidence, "No middleware state in this handoff blocks Core boot or the current Default Flow fallback.", "Handoff should make non-blocking boundary explicit.");
        RejectContains(evidence, "| Core-only boot | `BLOCKED` |", "Core boot must not be blocked by middleware absence.");
        RejectContains(evidence, "| Godot-native Loading UI fallback | `REPLACED_BY_FAIRYGUI` |", "Fallback must not be silently replaced by FairyGUI.");
    }

    public static void HandoffRejectsFalseRuntimeProofFromTemplateManifestLockOrInstallPlan()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "FairyGUI template bytes are proof inputs only, not runtime proof.", "Handoff should reject template bytes as runtime proof.");
        RequireContains(evidence, "SoundManager manifest pin is an install plan, not install/runtime/audio proof.", "Handoff should reject manifest pin as runtime proof.");
        RequireContains(evidence, "A lock record alone is not runtime proof and does not prove editor plugin enablement.", "Handoff should reject lock-only proof.");
        RequireContains(evidence, "C# tests cannot substitute for FairyGUI visual walkthrough evidence.", "Handoff should reject C# source-level substitution for visual runtime proof.");
        RejectContains(evidence, "| FairyGUI visual runtime proof | PASS |", "Handoff must not claim visual runtime proof.");
        RejectContains(evidence, "| SoundManager audio playback proof | PASS |", "Handoff must not claim audio playback proof.");
        RejectContains(evidence, "template bytes prove runtime success", "Handoff must not use template bytes as runtime success evidence.");
    }

    public static void HandoffListsExecutableNextStepsAndManualVerificationBoundaries()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj -- \"<project-root>\" install-addon sound_manager", "Handoff should include executable SoundManager install command.");
        RequireContains(evidence, "Open the Godot editor, enable/validate `sound_manager`, then refresh panel validation.", "Handoff should include manual editor validation for SoundManager.");
        RequireContains(evidence, "Rerun the FairyGUI Loading -> Start/Home -> Game/Guide walkthrough as USER-ASSISTED REQUIRED", "Handoff should define the user-assisted runtime path.");
        RequireContains(evidence, "Do not mark the FairyGUI visual walkthrough as PASS until runtime observation exists.", "Handoff should prevent premature visual pass.");
    }

    public static void StoryEpicAndRuntimeSpikeReferencesHandoffEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var runtimeSpikeStory = ReadRepositoryFile(FairyGuiRuntimeSpikeStoryRelativePath);
        var project = ReadRepositoryFile(ProjectRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite runtime handoff evidence.");
        RequireContains(story, "tests/integration/tools/ProjectDefaultMiddlewareHandoffTests.cs", "Story should cite handoff tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_05_RUNTIME_HANDOFF_READY`", "Story should record implementation result.");
        RequireContains(runtimeSpikeStory, EvidenceRelativePath, "S4-09 FairyGUI runtime spike Story 005 should reference the handoff evidence.");
        RequireContains(runtimeSpikeStory, "Current handoff: `USER-ASSISTED REQUIRED` until FairyGUI runtime observation is recorded.", "Runtime spike should consume the refreshed handoff condition.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-runtime-spike-handoff-and-middleware-boundary-evidence.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
        TestAssert.True(project.Contains("res://addons/fairygui/plugin.cfg", StringComparison.OrdinalIgnoreCase), "Current direct fix enables FairyGUI in project.godot.");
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
