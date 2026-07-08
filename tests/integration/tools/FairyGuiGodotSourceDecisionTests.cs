internal static class FairyGuiGodotSourceDecisionTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-source-decision.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/story-001-fairygui-candidate-source-and-godot-47-compatibility-decision.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/EPIC.md";
    private const string SagasarateCommit = "faa7c9ee723b99f0f14e349707c6daa28f18af01";
    private const string MkdevkitCommit = "64f3994d281165cbe92f4e42017a7ee9ea00ffd3";

    public static void CandidateInventoryRecordsConcreteSourceFacts()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Observation date: `2026-07-01`", "Evidence should record source observation date.");
        RequireContains(evidence, "git ls-remote https://github.com/sagasarate/FairyGUI-godot.git HEAD refs/heads/master", "Evidence should record sagasarate verification command.");
        RequireContains(evidence, "git ls-remote https://github.com/mkdevkit/FairyGUI-Godot.git HEAD refs/heads/master", "Evidence should record mkdevkit verification command.");

        RequireContains(evidence, "https://github.com/sagasarate/FairyGUI-godot", "Evidence should cite sagasarate repo.");
        RequireContains(evidence, "`" + SagasarateCommit + "`", "Evidence should record sagasarate observed commit.");
        RequireContains(evidence, "https://github.com/sagasarate/FairyGUI-godot/archive/" + SagasarateCommit + ".zip", "Evidence should record sagasarate fixed archive URL.");
        RequireContains(evidence, "`Examples/`, `UIProject/`, `fgui/`, `FairyGUI-godot.csproj`, `FairyGUI-godot.sln`, `LICENSE`, `README.md`, `project.godot`", "Evidence should record sagasarate archive shape.");
        RequireContains(evidence, "MIT license", "Evidence should include sagasarate license signal.");
        RequireContains(evidence, "developed on Godot 4.4; Godot 4.5 can run but editor import may crash", "Evidence should include upstream compatibility warning.");

        RequireContains(evidence, "https://github.com/mkdevkit/FairyGUI-Godot", "Evidence should cite mkdevkit repo.");
        RequireContains(evidence, "`" + MkdevkitCommit + "`", "Evidence should record mkdevkit observed commit.");
        RequireContains(evidence, "https://github.com/mkdevkit/FairyGUI-Godot/archive/" + MkdevkitCommit + ".zip", "Evidence should record mkdevkit fixed archive URL.");
        RequireContains(evidence, "`SCsub`, `config.py`, `register_types.cpp`, `register_types.h`, `src/`, `spine/`, `examples/`, `README.md`, `README.zh.md`, `LICENSE`", "Evidence should record mkdevkit archive shape.");
        RequireContains(evidence, "README states: \"FairyGUI runtime for Godot Engine, built-in C++ module.\"", "Evidence should include mkdevkit readme signal.");
    }

    public static void SagasarateIsPackagingRequiredAndUnlocksRestrictedStoryTwoAttempt()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Candidate classification: `PACKAGING_REQUIRED`", "sagasarate should be classified as packaging required.");
        RequireContains(evidence, "| Godot 4.7 compatibility | `UNVERIFIED` |", "Godot 4.7 compatibility should remain unverified.");
        RequireContains(evidence, "| Final `addons/fairygui/plugin.cfg` in source archive | `MISSING_AS_STANDARD_ADDON_ROOT` |", "Source archive should not be treated as standard addon root.");
        RequireContains(evidence, "| May Story 002 attempt standard `addons/fairygui/plugin.cfg` packaging? | `YES_WITH_RESTRICTION` |", "Story 002 should be unlocked only with restriction.");
        RequireContains(evidence, "Only `sagasarate/FairyGUI-godot` may be attempted", "Evidence should name the only eligible packaging candidate.");
        RequireContains(evidence, "| May Story 002 mark FairyGUI panel-installable immediately? | `NO` |", "Evidence should forbid immediate installability promotion.");
        RequireContains(evidence, "No validated fixed archive currently produces final `addons/fairygui/plugin.cfg`.", "Evidence should state why installability is blocked.");

        RejectContains(evidence, "Candidate classification: `STANDARD_ADDON_CANDIDATE`", "Evidence must not over-promote sagasarate as standard addon ready.");
        RejectContains(evidence, "| FairyGUI automatic install | PASS |", "Evidence must not claim automatic install pass.");
    }

    public static void MkdevkitIsModuleOnlyAndRejectedForStandardAddonPackaging()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Candidate classification: `MODULE_ONLY`", "mkdevkit should be classified as module-only.");
        RequireContains(evidence, "built-in Godot C++ module compiled with Godot via SCons", "Evidence should explain module-only reason.");
        RequireContains(evidence, "| Godot 4.7 compatibility | `MODULE_BUILD_REQUIRED / UNVERIFIED_FOR_CURRENT_CSHARP_PROJECT` |", "Evidence should keep mkdevkit compatibility scoped.");
        RequireContains(evidence, "| May Story 002 use `mkdevkit/FairyGUI-Godot` for standard addon packaging? | `NO_MODULE_ONLY` |", "Story 002 should reject mkdevkit for standard addon packaging.");
        RequireContains(evidence, "would require a separate Godot module/GDExtension style investigation", "Evidence should define the required separate path.");

        RejectContains(evidence, "mkdevkit/FairyGUI-Godot` is `STANDARD_ADDON_CANDIDATE`", "Evidence must not mark mkdevkit as a standard addon candidate.");
        RejectContains(evidence, "| May Story 002 use `mkdevkit/FairyGUI-Godot` for standard addon packaging? | `YES", "Evidence must not allow mkdevkit standard addon packaging.");
    }

    public static void EvidenceSeparatesSourceDecisionFromInstallRuntimeClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| `framework.addons.json` | NOT MODIFIED |", "Story should record no manifest mutation.");
        RequireContains(evidence, "| `framework.addons.lock.json` | NOT MODIFIED |", "Story should record no lock mutation.");
        RequireContains(evidence, "| `project.godot` | NOT MODIFIED |", "Story should record no project mutation.");
        RequireContains(evidence, "| `addons/fairygui` | NOT CREATED_OR_OVERWRITTEN |", "Story should record no local addon mutation.");
        RequireContains(evidence, "| FairyGUI download/install | NOT RUN |", "Story should not claim install.");
        RequireContains(evidence, "| FairyGUI editor enablement/import | NOT RUN |", "Story should not claim editor import.");
        RequireContains(evidence, "| FairyGUI runtime visual walkthrough | BLOCKED/NOT RUN |", "Story should not claim runtime walkthrough.");
        RequireContains(evidence, "This evidence does not make FairyGUI a Core boot dependency.", "Evidence should preserve Core boundary.");

        RejectContains(evidence, "| FairyGUI download/install | PASS |", "Evidence must not claim install pass.");
        RejectContains(evidence, "| FairyGUI editor enablement/import | PASS |", "Evidence must not claim editor pass.");
        RejectContains(evidence, "| FairyGUI runtime visual walkthrough | PASS |", "Evidence must not claim runtime pass.");
    }

    public static void StoryAndEpicReferenceSourceDecisionEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite source decision evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiGodotSourceDecisionTests.cs", "Story should cite source decision tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_STORY_001_FAIRYGUI_SOURCE_DECISION_PACKAGING_REQUIRED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-09-FIX-02 stories are in progress or complete after closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-fairygui-candidate-source-and-godot-47-compatibility-decision.md", StringComparison.Ordinal));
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
