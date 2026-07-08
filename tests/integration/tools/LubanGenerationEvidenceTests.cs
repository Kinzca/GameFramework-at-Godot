internal static class LubanGenerationEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-004-luban-generation-evidence-and-tooling-diagnostics.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/EPIC.md";

    public static void EvidenceRecordsExactGenerationCommandAndOutputBoundary()
    {
        RequireEvidenceStoryOrder();
        var section = ReadStoryFourEvidenceSection();

        RequireContains(section, "Story 004: Luban Generation Evidence And Tooling Diagnostics", "Evidence should include the Story 004 section.");
        RequireContains(section, "| Working directory | `.` |", "Evidence should record the repository-root working directory without an absolute user path.");
        RequireContains(section, "| Generation command | `bash Luban/gen_client_bin.sh` | PASS |", "Evidence should record the exact generation command and result.");
        RequireContains(section, "| Generated C# output | `addons/game_framework/generated/config` | `res://addons/game_framework/generated/config/` | PASS |", "Evidence should record generated C# output boundary.");
        RequireContains(section, "| Generated binary output | `addons/game_framework/generated/config/bin` | `res://addons/game_framework/generated/config/bin/` | PASS |", "Evidence should record generated binary output boundary.");
        RequireContains(section, "| Exit result | `0` | PASS |", "Evidence should record the generation command exit result.");
    }

    public static void EvidenceSeparatesToolingStatesAndStatusVocabulary()
    {
        var section = ReadStoryFourEvidenceSection();

        foreach (var status in new[] { "PASS", "FAIL", "NOT RUN", "UNAVAILABLE", "DEGRADED" })
        {
            RequireContains(section, $"| {status} |", "Evidence should define status vocabulary entry: " + status);
        }

        RequireContains(section, "| Manifest validity | PASS |", "Manifest validity should be a separate state.");
        RequireContains(section, "| Luban lock entry | PASS |", "Luban lock entry should be a separate state.");
        RequireContains(section, "| Luban local target | PASS |", "Luban local target should be a separate state.");
        RequireContains(section, "| Remaining local-tool drift | DEGRADED |", "Non-Luban local-tool drift should be visible.");
        RequireContains(section, "| Target | Status | Evidence | Observed state | Impact |", "Tooling matrix should expose observed state as its own column.");
        RequireContains(section, "| Luban local target | PASS | `.godot/gfg_tools/luban` | PRESENT_LOCAL_IGNORED |", "Luban local target row should keep observed state in a stable column.");
        RequireContains(section, "| Remaining local-tool drift | DEGRADED | `gdscript_toolkit` | MISSING_LOCAL_TARGET |", "Remaining drift row should keep observed state in a stable column.");
        RequireContains(section, "| Generation command | PASS |", "Generation command should be a separate state.");
        RequireContains(section, "| Generated files | PASS |", "Generated file presence should be a separate state.");
        RequireContains(section, "| C# compile | PASS |", "C# compile state should be a separate state.");
        RequireContains(section, "| Godot CLI binary | UNAVAILABLE |", "Unavailable Godot CLI should not be flattened into PASS.");
        RequireContains(section, "| Godot editor manual play | NOT RUN |", "Manual editor play should be marked NOT RUN.");
        RequireContains(section, "| Godot headless | NOT RUN |", "Godot headless should be marked NOT RUN.");
        RequireContains(section, "| Godot export | NOT RUN |", "Godot export should be marked NOT RUN.");
        RequireContains(section, "| S4-04 runtime consumption | NOT RUN |", "Runtime config bridge should be marked NOT RUN.");
    }

    public static void EvidenceReportsLocalToolDriftAndImpact()
    {
        var section = ReadStoryFourEvidenceSection();

        RequireContains(section, "`framework.addons.json` contains `luban`", "Evidence should mention manifest-side Luban entry.");
        RequireContains(section, "`framework.addons.lock.json` contains `luban`", "Evidence should mention lock-side Luban entry.");
        RequireContains(section, "`.godot/gfg_tools/luban` | PRESENT_LOCAL_IGNORED |", "Evidence should record the local Luban target state.");
        RequireContains(section, "`gdscript_toolkit` | MISSING_LOCAL_TARGET | DEGRADED |", "Evidence should record the remaining drift source.");
        RequireContains(section, "Blocks Core Boot: no", "Evidence should state the drift does not block Core boot.");
        RequireContains(section, "Blocks S4-03: no", "Evidence should state the drift does not block S4-03.");
        RequireContains(section, "Blocks S4-04: no for Luban runtime bridge readiness", "Evidence should state S4-04 impact.");
        RequireContains(section, "Next action: reinstall `gdscript_toolkit` or remove the stale lock entry after confirming it is not needed.", "Evidence should include an actionable next step.");
    }

    public static void EvidenceDocumentsOutOfScopeRuntimeAndOptionalSystems()
    {
        var section = ReadStoryFourEvidenceSection();

        foreach (var deferred in new[]
        {
            "IConfigService",
            "runtime config snapshots",
            "GF-RESOURCE",
            "Loading UI",
            "FairyGUI",
            "Protobuf",
            "GeekServer",
            "export",
            "CI"
        })
        {
            RequireContains(section, deferred, "Evidence should explicitly keep this out of S4-03: " + deferred);
        }

        RequireContains(section, "Story 004 does not implement runtime config lookup, table snapshots, resource loading, UI adapters, network/protocol generation, export packaging, or CI.", "Evidence should state this story remains evidence-only.");
    }

    public static void EvidenceRejectsFalsePassClaimsForUnrunCoverage()
    {
        var section = ReadStoryFourEvidenceSection();

        RejectFalsePass(section, "Godot CLI binary");
        RejectFalsePass(section, "Godot editor manual play");
        RejectFalsePass(section, "Godot headless");
        RejectFalsePass(section, "GdUnit");
        RejectFalsePass(section, "Godot export");
        RejectFalsePass(section, "Export presets");
        RejectFalsePass(section, "S4-04 runtime consumption");
        RequireContains(section, "C# runner success is not counted as Godot editor, headless, GdUnit, export, or S4-04 runtime consumption coverage.", "Evidence should warn against false PASS claims.");
        TestAssert.True(!section.Contains("/Users/", StringComparison.Ordinal), "Story 004 evidence should avoid unnecessary user-home absolute paths.");
        TestAssert.True(!section.Contains("credential", StringComparison.OrdinalIgnoreCase), "Story 004 evidence should not expose credentials.");
        TestAssert.True(!section.Contains("token=", StringComparison.OrdinalIgnoreCase), "Story 004 evidence should not expose token payloads.");
    }

    public static void EvidenceDocumentsClosureCommandsAndEpicHandoff()
    {
        var section = ReadStoryFourEvidenceSection();
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(section, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-001-luban-reference-inventory-and-import-boundary.md story", "Evidence should record Story 001 schema validation.");
        RequireContains(section, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-002-godot-output-path-rewrite-and-generation-script-boundary.md story", "Evidence should record Story 002 schema validation.");
        RequireContains(section, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-003-minimal-defaultstartupconfig-source-and-generated-artifacts.md story", "Evidence should record Story 003 schema validation.");
        RequireContains(section, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/story-004-luban-generation-evidence-and-tooling-diagnostics.md story", "Evidence should record Story 004 schema validation.");
        RequireContains(section, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-luban-baseline-godot-output-paths/EPIC.md epic", "Evidence should record Epic schema validation.");
        RequireContains(section, "git diff --check", "Evidence should record whitespace gate command.");
        RequireContains(section, "S4-04 GF-CONFIG / Luban Runtime Bridge", "Evidence should state the next handoff target.");
        RequireContains(story, "tests/integration/tools/LubanGenerationEvidenceTests.cs", "Story should name the required evidence test.");
        RequireContains(epic, "| 004 | [Luban Generation Evidence And Tooling Diagnostics](story-004-luban-generation-evidence-and-tooling-diagnostics.md) | Integration | Complete |", "Epic should mirror Story 004 completion status after story-done.");
    }

    private static string ReadStoryFourEvidenceSection()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        const string marker = "## Story 004: Luban Generation Evidence And Tooling Diagnostics";
        var start = evidence.IndexOf(marker, StringComparison.Ordinal);
        TestAssert.True(start >= 0, "Evidence should contain Story 004 section.");

        var searchStart = start + marker.Length;
        var nextStory = System.Text.RegularExpressions.Regex.Match(evidence[searchStart..], @"\n## Story \d{3}: ");
        if (!nextStory.Success)
        {
            return evidence[start..];
        }

        return evidence[start..(searchStart + nextStory.Index)];
    }

    private static void RequireEvidenceStoryOrder()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var storyOne = evidence.IndexOf("## Story 001:", StringComparison.Ordinal);
        var storyTwo = evidence.IndexOf("## Story 002:", StringComparison.Ordinal);
        var storyThree = evidence.IndexOf("## Story 003:", StringComparison.Ordinal);
        var storyFour = evidence.IndexOf("## Story 004:", StringComparison.Ordinal);

        TestAssert.True(storyOne >= 0 && storyTwo > storyOne && storyThree > storyTwo && storyFour > storyThree, "Evidence should list S4-03 stories in chronological order.");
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

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }
}
