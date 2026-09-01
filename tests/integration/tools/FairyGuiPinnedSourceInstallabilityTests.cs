using GameFrameworkManager.Core.Services;

internal static class FairyGuiPinnedSourceInstallabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-fairygui-pinned-source.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/story-003-fairygui-pinned-source-layout-and-installability-decision.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string ProjectRelativePath = "project.godot";
    private const string SagasarateCommit = "faa7c9ee723b99f0f14e349707c6daa28f18af01";
    private const string MkdevkitCommit = "64f3994d281165cbe92f4e42017a7ee9ea00ffd3";

    public static void ManifestKeepsFairyGuiManualUntilStandardAddonPayloadIsValidated()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var addon = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(addon is not null, "framework.addons.json should contain fairygui.");
        TestAssert.Equal("project_default", addon!.Category);
        TestAssert.Equal("ui_middleware", addon.Kind);
        TestAssert.Equal("manual", addon.SourceKind);
        TestAssert.Equal("manual", addon.Version);
        TestAssert.Equal(string.Empty, addon.SourceUrl);
        TestAssert.Equal("addons/fairygui", addon.TargetPath);
        TestAssert.Equal(string.Empty, addon.ArchiveSubdir);
        TestAssert.True(addon.EnablePlugin, "FairyGUI should retain plugin enablement intent.");
        TestAssert.Equal("fairygui", addon.PluginName);
        TestAssert.True(!addon.IsInstallable, "FairyGUI must remain non-installable until a standard addon payload is validated.");

        RequireContains(evidence, "| Manifest installability | `MANUAL_ONLY` |", "Evidence should record manual-only manifest state.");
        RequireContains(evidence, "| Manifest decision | REMAIN_MANUAL |", "Evidence should record remain-manual decision.");
        RequireContains(evidence, "`framework.addons.json` is not changed to a FairyGUI automatic install source.", "Evidence should state manifest is not auto-pinned.");
        RequireContains(evidence, "no validated fixed archive currently produces final `addons/fairygui/plugin.cfg`", "Evidence should name missing validated payload.");
        RejectContains(evidence, "| FairyGUI automatic install | PASS |", "Evidence must not claim automatic install pass.");
    }

    public static void CandidateInventoryRecordsPinnedCommitsLayoutLicenseAndCompatibilityRisk()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "https://github.com/sagasarate/FairyGUI-godot", "Evidence should cite sagasarate candidate.");
        RequireContains(evidence, "`" + SagasarateCommit + "`", "Evidence should record sagasarate observed commit.");
        RequireContains(evidence, "https://github.com/sagasarate/FairyGUI-godot/archive/" + SagasarateCommit + ".zip", "Evidence should record sagasarate pinned archive URL.");
        RequireContains(evidence, "| Release list | empty / no GitHub releases observed |", "Evidence should record lack of releases.");
        RequireContains(evidence, "| Language | `C#` |", "Evidence should record C# language.");
        RequireContains(evidence, "| License | MIT |", "Evidence should record MIT license.");
        RequireContains(evidence, "`Examples/`, `UIProject/`, `fgui/`, `FairyGUI-godot.csproj`, `FairyGUI-godot.sln`, `project.godot`", "Evidence should record sagasarate package layout.");
        RequireContains(evidence, "developed on Godot 4.4; Godot 4.5 can run but editor import may crash", "Evidence should record compatibility risk.");
        RequireContains(evidence, "| Godot 4.7 compatibility | `BUILD_PASS_LOCAL_STAGING` |", "Evidence should record local Godot 4.7 build proof.");
        RequireContains(evidence, "Candidate classification: `PACKAGING_REQUIRED`", "Evidence should classify sagasarate as packaging required.");

        RequireContains(evidence, "https://github.com/mkdevkit/FairyGUI-Godot", "Evidence should cite mkdevkit candidate.");
        RequireContains(evidence, "`" + MkdevkitCommit + "`", "Evidence should record mkdevkit observed commit.");
        RequireContains(evidence, "https://github.com/mkdevkit/FairyGUI-Godot/archive/" + MkdevkitCommit + ".zip", "Evidence should record mkdevkit pinned archive URL.");
        RequireContains(evidence, "FairyGUI runtime for Godot Engine, built-in C++ module.", "Evidence should record mkdevkit module description.");
        RequireContains(evidence, "| Language | `C++` |", "Evidence should record C++ language.");
        RequireContains(evidence, "`SCsub`, `config.py`, `register_types.cpp`, `register_types.h`, `src/`, `spine/`, `examples/`", "Evidence should record mkdevkit module layout.");
        RequireContains(evidence, "Candidate classification: `NOT_STANDARD_ADDON`", "Evidence should classify mkdevkit as not standard addon.");
    }

    public static void PayloadValidationRejectsStandardAddonFalsePositive()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Final `addons/fairygui/plugin.cfg` | FAIL / MISSING | FAIL / MISSING |", "Evidence should fail both candidates on plugin.cfg.");
        RequireContains(evidence, "| Valid `archive_subdir` | FAIL / `addons/fairygui` not present | FAIL / `addons/fairygui` not present |", "Evidence should fail both candidates on archive subdir.");
        RequireContains(evidence, "Current automatic-install blocker: no fixed source archive directly produces final `addons/fairygui/plugin.cfg`.", "Evidence should state the automatic install blocker.");
        RequireContains(evidence, "Do not mark FairyGUI as `PINNED_INSTALLABLE_CANDIDATE`", "Evidence should forbid installable-candidate promotion.");
        RequireContains(evidence, "REJECTED for one-click Godot addon install", "Evidence should reject mkdevkit one-click install.");

        RejectContains(evidence, "| Final `addons/fairygui/plugin.cfg` | PASS |", "Evidence must not mark plugin.cfg as pass.");
        RejectContains(evidence, "| FairyGUI automatic install | PASS |", "Evidence must not claim automatic install pass.");
        RejectContains(evidence, "Candidate classification: `PINNED_INSTALLABLE_CANDIDATE`", "Evidence must not classify FairyGUI as installable.");
    }

    public static void MigratedTemplateBytesRemainProofInputOnly()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var migratedFiles = new[]
        {
            "packages/project_default/payload/fairygui/FrameworkLoading/FrameworkLoading_fui.bytes",
            "packages/project_default/payload/fairygui/FrameworkHome/FrameworkHome_fui.bytes",
            "packages/project_default/payload/fairygui/FrameworkGuide/FrameworkGuide_fui.bytes"
        };

        foreach (var relativePath in migratedFiles)
        {
            TestAssert.True(File.Exists(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar))), "Expected migrated FairyGUI proof input: " + relativePath);
            RequireContains(evidence, "| `" + relativePath + "` | PRESENT | PROOF_INPUT_ONLY |", "Evidence should mark migrated byte as proof input only: " + relativePath);
        }

        RequireContains(evidence, "They are not visual runtime proof and do not prove the Loading -> Start/Home -> Game/Guide walkthrough.", "Evidence should prevent template bytes from being used as visual runtime proof.");
        RejectContains(evidence, "PROOF_INPUT_ONLY | RUNTIME_PLUGIN_INSTALLED", "Evidence must not promote copied bytes to runtime install evidence.");
    }

    public static void CoreDefaultFlowAndFallbackRemainFairyGuiFree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var project = ReadRepositoryFile(ProjectRelativePath);

        TestAssert.True(Directory.Exists(coreRuntimePath), "Core runtime path should exist.");
        foreach (var file in Directory.GetFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "FairyGUI", "Core runtime must not reference FairyGUI types: " + Path.GetFileName(file));
            RejectContains(content, "FairyGui", "Core runtime must not reference FairyGUI types: " + Path.GetFileName(file));
            RejectContains(content, "fairygui", "Core runtime must not reference FairyGUI plugin ids: " + Path.GetFileName(file));
        }

        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "fairygui"), "framework.addons.lock.json should not claim FairyGUI installed.");
        TestAssert.True(project.Contains("res://addons/fairygui/plugin.cfg", StringComparison.OrdinalIgnoreCase), "project.godot should enable locally staged FairyGUI.");

        RequireContains(evidence, "| Core-only boot | UNAFFECTED |", "Evidence should keep Core-only boot unaffected.");
        RequireContains(evidence, "| Default Flow | UNAFFECTED |", "Evidence should keep Default Flow unaffected.");
        RequireContains(evidence, "| Godot-native Loading UI fallback | UNAFFECTED |", "Evidence should keep fallback unaffected.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should record non-Core-blocking state.");
    }

    public static void EvidenceDocumentsStoryFiveHandoffAndManualAssistedOnlyState()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Panel automatic install for FairyGUI | BLOCKED_BY_PACKAGING |", "Evidence should block panel automatic install.");
        RequireContains(evidence, "| FairyGUI runtime walkthrough | MANUAL_ASSISTED_ONLY_OR_BLOCKED |", "Evidence should classify Story 005 handoff.");
        RequireContains(evidence, "`Strategy A`: package `sagasarate/FairyGUI-godot`", "Evidence should define packaging strategy.");
        RequireContains(evidence, "`Strategy B`: keep FairyGUI manual", "Evidence should define manual-assisted strategy.");
        RequireContains(evidence, "`Strategy C`: reject FairyGUI for the current default framework", "Evidence should define fallback strategy.");
        RequireContains(evidence, "| FairyGUI automatic download/install | NOT RUN |", "Evidence should not claim automatic install.");
        RequireContains(evidence, "| FairyGUI runtime plugin API access | NOT RUN |", "Evidence should not claim runtime API access.");
    }

    public static void StoryAndEpicReferenceFairyGuiPinnedSourceEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the FairyGUI pinned source evidence file.");
        RequireContains(story, "tests/integration/tools/FairyGuiPinnedSourceInstallabilityTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_03_FAIRYGUI_PINNED_SOURCE_DECISION_MANUAL_PACKAGING_REQUIRED`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-003-fairygui-pinned-source-layout-and-installability-decision.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 003 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 003 as active or complete: " + row);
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
