internal static class S4Fix02GateEvidenceBaselineTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-gate-evidence-baseline.md";
    private const string GateReportRelativePath = "ccgs-data/production/gate-checks/gate-production-to-polish-sprint-4-2026-07-01.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-001-gate-failure-matrix-and-evidence-baseline.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";

    private static readonly HashSet<string> AllowedStates = new(StringComparer.Ordinal)
    {
        "PASS",
        "PASS WITH WARNINGS",
        "FAIL",
        "NOT RUN",
        "UNAVAILABLE",
        "MISSING",
        "ACCEPTED RISK",
    };

    public static void EvidenceDeclaresSourceGateAndMixedVerdict()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var gateReport = ReadRepositoryFile(GateReportRelativePath);

        RequireContains(evidence, "S4-FIX-02 Gate Evidence Baseline", "Evidence should declare the S4-FIX-02 baseline scope.");
        RequireContains(evidence, "ccgs-data/production/gate-checks/gate-production-to-polish-sprint-4-2026-07-01.md", "Evidence should cite the failed Production -> Polish gate report.");
        RequireContains(evidence, "Current verdict: `PRODUCTION TO POLISH GATE FAIL / SPRINT 4 RUNTIME CLOSURE PASS WITH WARNINGS`", "Evidence should preserve the mixed verdict.");
        RequireContains(evidence, "Sprint 4 runtime closure: `PASS WITH WARNINGS`", "Evidence should state the runtime closure status separately.");
        RequireContains(evidence, "Production -> Polish gate remains `FAIL`", "Evidence should state the gate remains failed.");
        RequireContains(gateReport, "**Verdict**: FAIL", "Source gate report should be a failed gate report.");
    }

    public static void FailureMatrixMapsAllGateBlockersToOwnerStories()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Gate Failure Matrix", "Evidence should include the blocker matrix.");
        RequireContains(evidence, "| Gate blocker | Owner story | Required evidence path | Current state | Target state | Allowed residual risk |", "Matrix should include required columns.");

        RequireContains(evidence, "| No documented playtest or developer usability sessions | Story 006:", "Usability blocker should map to Story 006.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-02-performance-usability.md", "Usability/performance evidence path should be listed.");
        RequireContains(evidence, "ccgs-data/production/playtests/", "Usability sessions path should be listed.");

        RequireContains(evidence, "| UX, accessibility, and visual source-of-truth artifacts are missing | Story 003:", "UX/art blocker should map to Story 003.");
        RequireContains(evidence, "ccgs-data/design/ux/default-flow-minimal-ux-accessibility.md", "UX spec path should be listed.");
        RequireContains(evidence, "ccgs-data/design/art/framework-whitebox-art-baseline.md", "Art baseline path should be listed.");

        RequireContains(evidence, "| CI/export/GdUnit toolchain is incomplete | Story 005:", "GdUnit/CI/export blocker should map to Story 005.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-02-gdunit-ci-export-preflight.md", "Build preflight evidence path should be listed.");

        RequireContains(evidence, "| Performance readiness is not proven | Story 006:", "Performance blocker should map to Story 006.");
        RequireContains(evidence, "| Loading UI observability is incomplete | Story 002:", "Loading blocker should map to Story 002.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-02-loading-ui-observability.md", "Loading evidence path should be listed.");
        RequireContains(evidence, "| Core validation remains degraded | Story 004:", "Core validate degraded blocker should map to Story 004.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-02-manifest-drift-core-validate.md", "Core validate evidence path should be listed.");
        RequireContains(evidence, "| Stage source is missing | Story 007:", "Stage source blocker should map to Story 007.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-02-final-gate-handoff.md", "Final handoff evidence path should be listed.");
    }

    public static void MatrixRowsUseApprovedStatesAndRequiredFields()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var matrixRows = ParseRowsBetween(evidence, "## Gate Failure Matrix", "## Runtime Closure Versus Gate Verdict");
        var dataRows = matrixRows.Where(row => row.Count == 6 && row[0] != "Gate blocker").ToList();

        TestAssert.True(dataRows.Count == 7, "Gate failure matrix should contain exactly 7 blocker rows.");

        foreach (var row in dataRows)
        {
            TestAssert.True(!string.IsNullOrWhiteSpace(row[0]), "Matrix row should include blocker text.");
            TestAssert.True(row[1].Contains("Story 00", StringComparison.Ordinal), "Matrix row should name an owner story: " + string.Join(" | ", row));
            TestAssert.True(row[2].Contains("ccgs-data/", StringComparison.Ordinal) || row[2].Contains("tests/", StringComparison.Ordinal), "Matrix row should include an evidence path: " + string.Join(" | ", row));
            AssertStateExpressionIsAllowed(row[3], "current state", row);
            AssertStateExpressionIsAllowed(row[4], "target state", row);
            TestAssert.True(!string.IsNullOrWhiteSpace(row[5]), "Matrix row should include allowed residual risk text.");
        }

        foreach (var state in AllowedStates)
        {
            RequireContains(evidence, "`" + state + "`", "Evidence should document allowed state: " + state);
        }

        TestAssert.True(!evidence.Contains("| OK |", StringComparison.Ordinal), "Evidence should not use OK as a state.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not use TBD as a state.");
        TestAssert.True(!evidence.Contains("| PASS_WITH", StringComparison.Ordinal), "Evidence should not invent underscore status states.");
    }

    public static void RuntimeClosureAndGateFailureStaySeparate()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Runtime Closure Versus Gate Verdict", "Evidence should include runtime-vs-gate section.");
        RequireContains(evidence, "| Real Godot runtime reaches MainMenu | PASS |", "MainMenu runtime proof should remain PASS.");
        RequireContains(evidence, "| Sprint 4 Must Have runtime closure | PASS WITH WARNINGS |", "Sprint 4 runtime closure should remain pass with warnings.");
        RequireContains(evidence, "| Production -> Polish gate | FAIL |", "Production -> Polish gate should remain failed.");
        RequireContains(evidence, "| Stage advancement to Polish | NOT RUN |", "Stage advancement should not run in this story.");
        RejectFalsePass(evidence, "Production -> Polish gate");
        RejectFalsePass(evidence, "Stage advancement to Polish");
    }

    public static void EvidenceRejectsCSharpRunnerFalseSubstitution()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "C# Runner False-Positive Boundary", "Evidence should include false-positive boundary.");
        RequireContains(evidence, "No C# runner result may substitute for Godot editor/headless, GdUnit, screenshot, export, CI, performance, UX/art, or developer usability evidence.", "Evidence should state the broad false-positive rule.");
        RequireContains(evidence, "| Loading visual proof | No | Story 002 |", "Loading visual proof should not be substituted.");
        RequireContains(evidence, "| GdUnit runner or accepted replacement strategy | No | Story 005 |", "GdUnit should not be substituted.");
        RequireContains(evidence, "| CI workflow evidence | No | Story 005 |", "CI should not be substituted.");
        RequireContains(evidence, "| Export preset/preflight evidence | No | Story 005 |", "Export should not be substituted.");
        RequireContains(evidence, "| Performance baseline | No | Story 006 |", "Performance should not be substituted.");
        RequireContains(evidence, "| UX/accessibility/art baseline | No | Story 003 |", "UX/art should not be substituted.");
        RequireContains(evidence, "| Developer usability sessions | No | Story 006 |", "Usability should not be substituted.");
    }

    public static void ScopeBoundaryExcludesDeferredFrameworkSystems()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Scope Boundary", "Evidence should include scope boundary.");
        RequireContains(evidence, "This S4-FIX-02 package is limited to Production -> Polish evidence closure.", "Evidence should define gate-fix scope.");
        RequireContains(evidence, "FairyGUI/UIForm production integration", "Evidence should defer FairyGUI/UIForm.");
        RequireContains(evidence, "audio/input/camera adapters", "Evidence should defer audio/input/camera adapters.");
        RequireContains(evidence, "save/load", "Evidence should defer save/load.");
        RequireContains(evidence, "platform SDKs", "Evidence should defer platform SDKs.");
        RequireContains(evidence, "CDN upload", "Evidence should defer CDN upload.");
        RequireContains(evidence, "hot update", "Evidence should defer hot update.");
        RequireContains(evidence, "complete GF-BUILD BuildCLI", "Evidence should defer complete BuildCLI.");
        RequireContains(evidence, "Network, Protobuf, GeekServer", "Evidence should defer networking/protocol/server work.");
        RequireContains(evidence, "Runtime Debugger Overlay completion", "Evidence should defer full runtime debugger overlay.");
    }

    public static void StoryAndEpicReferenceEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be marked active or complete after implementation.");
        RequireContains(story, "ccgs-data/production/qa/evidence/s4-fix-02-gate-evidence-baseline.md", "Story should cite required evidence file.");
        RequireContains(story, "tests/integration/tools/S4Fix02GateEvidenceBaselineTests.cs", "Story should cite required evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_GATE_BASELINE_CREATED`", "Story should record implementation result.");

        RequireEpicActiveOrComplete(epic);
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-001-gate-failure-matrix-and-evidence-baseline.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 001 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 001 as active or complete: " + row);
    }

    private static void RequireEpicActiveOrComplete(string epic)
    {
        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-FIX-02 stories are in progress or complete after final story closure.");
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
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unproven gate coverage passed: " + label);
    }

    private static void AssertStateExpressionIsAllowed(string value, string fieldName, IReadOnlyList<string> row)
    {
        var states = value.Split(" or ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        TestAssert.True(states.Length > 0, "Matrix row should include " + fieldName + ": " + string.Join(" | ", row));

        foreach (var state in states)
        {
            TestAssert.True(
                AllowedStates.Contains(state),
                "Unexpected " + fieldName + " '" + state + "' in row: " + string.Join(" | ", row));
        }
    }

    private static List<List<string>> ParseRowsBetween(string evidence, string startMarker, string endMarker)
    {
        var start = evidence.IndexOf(startMarker, StringComparison.Ordinal);
        TestAssert.True(start >= 0, "Expected section start: " + startMarker);
        var end = evidence.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
        TestAssert.True(end > start, "Expected section end: " + endMarker);
        var section = evidence[start..end];

        return section
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseMarkdownRow)
            .Where(row => row.Count > 0)
            .ToList();
    }

    private static List<string> ParseMarkdownRow(string line)
    {
        var trimmed = line.Trim();
        if (!trimmed.StartsWith("|", StringComparison.Ordinal) || !trimmed.EndsWith("|", StringComparison.Ordinal))
        {
            return new List<string>();
        }

        if (trimmed.Contains("---", StringComparison.Ordinal))
        {
            return new List<string>();
        }

        return trimmed
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }
}
