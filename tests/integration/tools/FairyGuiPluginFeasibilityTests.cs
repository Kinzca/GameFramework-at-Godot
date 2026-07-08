using GameFrameworkManager.Core.Services;

internal static class FairyGuiPluginFeasibilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-fairygui-plugin-feasibility.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-002-godot-fairygui-plugin-manifest-and-local-runtime-preflight.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string ProjectRelativePath = "project.godot";

    public static void ManifestClassifiesFairyGuiAsManualProjectDefaultMiddleware()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var addon = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));

        TestAssert.True(addon is not null, "framework.addons.json should contain fairygui.");
        TestAssert.Equal("project_default", addon!.Category);
        TestAssert.Equal("ui_middleware", addon.Kind);
        TestAssert.Equal("manual", addon.SourceKind);
        TestAssert.Equal("manual", addon.Version);
        TestAssert.Equal("addons/fairygui", addon.TargetPath);
        TestAssert.True(addon.EnablePlugin, "FairyGUI manifest entry should declare plugin enablement intent.");
        TestAssert.Equal("fairygui", addon.PluginName);
        TestAssert.True(!addon.IsInstallable, "Manual FairyGUI entries must not be treated as one-click installable.");

        RequireContains(evidence, "| Source kind | `manual` |", "Evidence should record manual source kind.");
        RequireContains(evidence, "| Version | `manual` |", "Evidence should record manual version.");
        RequireContains(evidence, "| Category | `project_default` |", "Evidence should record project_default category.");
        RequireContains(evidence, "| Kind | `ui_middleware` |", "Evidence should record ui_middleware kind.");
        RequireContains(evidence, "| Target path | `addons/fairygui` |", "Evidence should record target path.");
        RequireContains(evidence, "| Plugin name | `fairygui` |", "Evidence should record plugin name.");
        RequireContains(evidence, "| ADR-0010 automatic install eligibility | `NO` |", "Evidence should reject automatic install eligibility.");
        RequireContains(evidence, "`source_kind: manual` is not installable by the manifest installer.", "Evidence should state manual entries are not installer-ready.");
    }

    public static void LocalFairyGuiStateIsStagedAndSeparatedFromAutomaticInstall()
    {
        var root = TestRepository.FindRepositoryRoot();
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var project = ReadRepositoryFile(ProjectRelativePath);

        TestAssert.True(Directory.Exists(Path.Combine(root, "addons", "fairygui")), "addons/fairygui should be present after direct local staging.");
        TestAssert.True(File.Exists(Path.Combine(root, "addons", "fairygui", "plugin.cfg")), "addons/fairygui/plugin.cfg should be present after direct local staging.");
        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "fairygui"), "framework.addons.lock.json should not contain fairygui.");
        TestAssert.True(project.Contains("res://addons/fairygui/plugin.cfg", StringComparison.OrdinalIgnoreCase), "project.godot should enable locally staged FairyGUI.");

        RequireContains(evidence, "| `addons/fairygui` | PRESENT |", "Evidence should record local plugin directory.");
        RequireContains(evidence, "| `addons/fairygui/plugin.cfg` | PRESENT |", "Evidence should record local plugin descriptor.");
        RequireContains(evidence, "| `framework.addons.lock.json` fairygui entry | ABSENT |", "Evidence should record absent lock entry.");
        RequireContains(evidence, "| `project.godot` enabled plugin | PRESENT |", "Evidence should record enabled local plugin.");
        RequireContains(evidence, "Local staging is not automatic install readiness.", "Evidence should separate local staging from automatic install readiness.");
    }

    public static void EvidenceRecordsManualMissingBlockerAndFallbackBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Overall classification: `manual local enabled`", "Evidence should classify current state as manually staged and enabled.");
        RequireContains(evidence, "Remaining blocker: FairyGUI visual runtime walkthrough is still not proven", "Evidence should record remaining runtime proof blocker.");
        RequireContains(evidence, "Story 004 editor enablement prerequisite is now satisfied by local staging", "Evidence should unblock editor enablement while preserving runtime proof boundary.");
        RequireContains(evidence, "Core boot impact: `none`", "Evidence should record no Core boot impact.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should preserve Core boot non-blocking state.");
        RequireContains(evidence, "Godot-native Loading UI fallback remains the current baseline until FairyGUI visual walkthrough passes.", "Evidence should preserve existing fallback baseline.");
        RequireContains(evidence, "FairyGUI is Project Default middleware, not a Core dependency.", "Evidence should keep package boundary clear.");
    }

    public static void EvidenceRejectsFalseInstallImportAndRuntimeClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var combined = evidence + "\n" + story;

        RequireContains(evidence, "No automatic download or lock-file install was performed.", "Evidence should preserve automatic install boundary.");
        RequireContains(evidence, "| Godot FairyGUI plugin import | EDITOR_LOAD_PASS |", "Evidence should record editor load pass.");
        RequireContains(evidence, "| FairyGUI runtime adapter proof | NOT RUN |", "Evidence should not claim adapter proof.");
        RequireContains(evidence, "| Loading -> Start/Home -> Game/Guide visual flow | NOT RUN |", "Evidence should not claim visual runtime flow.");
        RequireContains(story, "does not download, install, enable, disable, or remove FairyGUI", "Original Story should keep historical scope boundary visible.");

        RejectContains(combined, "Overall classification: `pinned automatic`", "Manual missing should not be reported as pinned automatic.");
        RejectContains(combined, "Overall classification: `pinned automatic`", "Manual local staging should not be reported as pinned automatic.");
        RejectContains(combined, "| FairyGUI runtime adapter proof | PASS |", "Runtime adapter proof must not be marked pass.");
        RejectContains(combined, "| Loading -> Start/Home -> Game/Guide visual flow | PASS |", "Visual flow must not be marked pass.");
        RejectContains(combined, "| `framework.addons.json` | MODIFIED |", "Story 002 must not mutate the manifest.");
    }

    public static void StoryAndEpicReferencePluginFeasibilityEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the plugin feasibility evidence file.");
        RequireContains(story, "tests/integration/tools/FairyGuiPluginFeasibilityTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created.");
        RequireContains(story, "Current implementation result: `S4_09_STORY_002_FAIRYGUI_PLUGIN_PREFLIGHT_MANUAL_MISSING`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-09 stories are in progress or complete after closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-002-godot-fairygui-plugin-manifest-and-local-runtime-preflight.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 002 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 002 as active or complete: " + row);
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
