using GameFrameworkManager.Core.Services;

internal static class ProjectDefaultMiddlewareSourceInventoryTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-middleware-source-inventory.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/story-001-project-default-middleware-source-inventory-and-pinned-decision.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";

    public static void EvidenceRecordsManualManifestSnapshotWithoutInstallableFalsePositive()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var manifest = new ManifestService().Load(Path.Combine(TestRepository.FindRepositoryRoot(), ManifestRelativePath));

        RequireContains(evidence, "Story-time manifest snapshot", "Evidence should label the manifest state as a story-time snapshot.");
        RequireContains(evidence, "| `fairygui` | `project_default` | `ui_middleware` | `manual` | `manual` | empty | `addons/fairygui` | `fairygui` | MANUAL_ONLY |", "Evidence should record FairyGUI manual manifest state.");
        RequireContains(evidence, "| `sound_manager` | `project_default` | `audio_middleware` | `manual` | `manual` | empty | `addons/sound_manager` | `sound_manager` | MANUAL_ONLY |", "Evidence should record SoundManager manual manifest state.");
        RequireContains(evidence, "`source_kind: manual` is not a one-click install source.", "Evidence should reject manual source installability.");
        RequireContains(evidence, "This Story does not write pinned sources back to `framework.addons.json`.", "Evidence should keep Story 001 as inventory-only.");

        var fairyGui = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));
        TestAssert.True(fairyGui is not null, "framework.addons.json should contain fairygui.");
        TestAssert.Equal("project_default", fairyGui!.Category);
        TestAssert.Equal("ui_middleware", fairyGui.Kind);
        TestAssert.Equal("manual", fairyGui.SourceKind);
        TestAssert.Equal("manual", fairyGui.Version);
        TestAssert.Equal(string.Empty, fairyGui.SourceUrl);
        TestAssert.Equal("addons/fairygui", fairyGui.TargetPath);
        TestAssert.True(!fairyGui.IsInstallable, "Manual FairyGUI should not be installable.");

        var soundManager = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));
        TestAssert.True(soundManager is not null, "framework.addons.json should contain sound_manager.");
        TestAssert.Equal("project_default", soundManager!.Category);
        TestAssert.Equal("audio_middleware", soundManager.Kind);
        TestAssert.True(
            soundManager.SourceKind.Equals("manual", StringComparison.OrdinalIgnoreCase) ||
            soundManager.SourceKind.Equals("zip", StringComparison.OrdinalIgnoreCase),
            "Story 001 evidence is a snapshot; later stories may pin SoundManager.");
        TestAssert.Equal("addons/sound_manager", soundManager.TargetPath);
        if (soundManager.SourceKind.Equals("manual", StringComparison.OrdinalIgnoreCase))
        {
            TestAssert.True(!soundManager.IsInstallable, "Manual SoundManager should not be installable.");
        }
    }

    public static void SoundManagerCandidateRecordsPinnedReleaseAndAddonDescriptor()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "https://github.com/nathanhoad/godot_sound_manager", "Evidence should cite the SoundManager repository.");
        RequireContains(evidence, "https://github.com/nathanhoad/godot_sound_manager/releases/tag/v2.6.2", "Evidence should cite the fixed SoundManager release page.");
        RequireContains(evidence, "https://api.github.com/repos/nathanhoad/godot_sound_manager/zipball/v2.6.2", "Evidence should record the release zipball URL.");
        RequireContains(evidence, "`v2.6.2`", "Evidence should record the release tag.");
        RequireContains(evidence, "`v2.6.2 for Godot 4`", "Evidence should record the release name.");
        RequireContains(evidence, "`addons/sound_manager`", "Evidence should record the addon subdirectory.");
        RequireContains(evidence, "`addons/sound_manager/plugin.cfg`", "Evidence should record the expected plugin descriptor.");
        RequireContains(evidence, "`SoundManager`", "Evidence should record plugin name from plugin.cfg.");
        RequireContains(evidence, "`plugin.gd`", "Evidence should record plugin script from plugin.cfg.");
        RequireContains(evidence, "PINNED_CANDIDATE", "SoundManager should be a pinned candidate, not a completed install.");
        RequireContains(evidence, "Story 002 owns manifest mutation and install validation.", "Evidence should hand pinned candidate work to Story 002.");
    }

    public static void FairyGuiCandidatesAreClassifiedWithoutFalseAddonReadiness()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "https://github.com/sagasarate/FairyGUI-godot", "Evidence should cite sagasarate FairyGUI candidate.");
        RequireContains(evidence, "`C#`", "Evidence should record sagasarate language.");
        RequireContains(evidence, "`FairyGUI-godot.csproj`", "Evidence should record C# project package shape.");
        RequireContains(evidence, "`fgui/`", "Evidence should record non-addon root package shape.");
        RequireContains(evidence, "NO_STANDARD_ADDON_ROOT_CONFIRMED", "Evidence should not classify sagasarate as standard addon ready.");
        RequireContains(evidence, "UNVERIFIED", "Evidence should keep unproven FairyGUI compatibility explicit.");

        RequireContains(evidence, "https://github.com/mkdevkit/FairyGUI-Godot", "Evidence should cite mkdevkit FairyGUI candidate.");
        RequireContains(evidence, "built-in C++ module", "Evidence should record mkdevkit module shape.");
        RequireContains(evidence, "`C++`", "Evidence should record mkdevkit language.");
        RequireContains(evidence, "NOT_STANDARD_ADDON", "Evidence should classify the C++ module as not direct addon installable.");
        RequireContains(evidence, "REJECTED for one-click Godot addon install", "Evidence should reject standard addon install for mkdevkit candidate.");

        RejectContains(evidence, "| FairyGUI | PINNED_CANDIDATE | PASS |", "FairyGUI must not be reported as pinned-pass.");
        RejectContains(evidence, "| `addons/fairygui/plugin.cfg` | PRESENT |", "FairyGUI plugin descriptor must not be claimed present.");
        RejectContains(evidence, "| FairyGUI automatic install | PASS |", "Evidence must not claim FairyGUI automatic install passed.");
    }

    public static void EvidenceUsesApprovedStateVocabularyAndSeparatesRuntimeProof()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Approved decision states used: `PINNED_CANDIDATE`, `MANUAL_ONLY`, `NOT_STANDARD_ADDON`, `UNVERIFIED`, `REJECTED`.", "Evidence should list approved states.");
        RequireContains(evidence, "| `framework.addons.json` | NOT MODIFIED |", "Evidence should not claim manifest mutation.");
        RequireContains(evidence, "| `project.godot` | NOT MODIFIED |", "Evidence should not claim project mutation.");
        RequireContains(evidence, "| Middleware download/install | NOT RUN |", "Evidence should not claim middleware install.");
        RequireContains(evidence, "| Runtime plugin API access | NOT RUN |", "Evidence should not claim runtime API use.");
        RequireContains(evidence, "| Core-only boot | UNAFFECTED |", "Evidence should preserve Core boot boundary.");
        RequireContains(evidence, "| Default Flow | UNAFFECTED |", "Evidence should preserve Default Flow boundary.");
        RequireContains(evidence, "| Godot-native Loading UI fallback | UNAFFECTED |", "Evidence should preserve fallback boundary.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should record middleware absence as non-Core-blocking.");

        RejectContains(evidence, "| Middleware download/install | PASS |", "Evidence must not claim install pass.");
        RejectContains(evidence, "| runtime visible | PASS |", "Evidence must not claim runtime visual pass.");
        RejectContains(evidence, "| `framework.addons.json` | MODIFIED |", "Story 001 must not claim manifest mutation.");
        RejectContains(evidence, "| `project.godot` | MODIFIED |", "Story 001 must not claim project mutation.");
    }

    public static void CoreRuntimeDoesNotReferenceProjectDefaultMiddlewareTypes()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        TestAssert.True(Directory.Exists(coreRuntimePath), "Core runtime path should exist.");

        foreach (var file in Directory.GetFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "FairyGUI", "Core runtime must not reference FairyGUI types: " + Path.GetFileName(file));
            RejectContains(content, "FairyGui", "Core runtime must not reference FairyGUI types: " + Path.GetFileName(file));
            RejectContains(content, "SoundManager", "Core runtime must not reference SoundManager types: " + Path.GetFileName(file));
        }

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "Core runtime source scan remains middleware-free.", "Evidence should record Core boundary scan.");
    }

    public static void StoryAndEpicReferenceMiddlewareInventoryEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the middleware inventory evidence file.");
        RequireContains(story, "tests/integration/tools/ProjectDefaultMiddlewareSourceInventoryTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_01_MIDDLEWARE_SOURCE_INVENTORY_CREATED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-09-FIX stories are in progress or complete after closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-project-default-middleware-source-inventory-and-pinned-decision.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 001 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 001 as active or complete: " + row);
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
