internal static class S4Fix02FinalGateHandoffTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-final-gate-handoff.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-007-final-smoke-qa-gate-handoff-and-stage-source-policy.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";
    private const string SmokeRelativePath = "ccgs-data/production/qa/smoke/smoke-sprint-4-2026-07-01.md";
    private const string QaSignoffRelativePath = "ccgs-data/production/qa/signoffs/qa-signoff-sprint-4-2026-07-01.md";

    public static void EvidenceDeclaresFinalHandoffScopeAndResult()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-02 Story 007：Final Smoke QA Gate Handoff And Stage Source Policy 证据", "Evidence should declare Story 007 scope.");
        RequireContains(evidence, "当前结果：`S4_FIX_02_FINAL_GATE_HANDOFF_READY_WITH_CONDITIONS`", "Evidence should record the implementation result.");
        RequireContains(evidence, "Handoff verdict：`READY_FOR_GATE_CHECK_RERUN_WITH_CONDITIONS`", "Evidence should record a conditional handoff verdict.");
        RequireContains(evidence, "ccgs-data/production/gate-checks/gate-production-to-polish-sprint-4-2026-07-01.md", "Evidence should cite the failed gate report.");
        RequireContains(evidence, "This Story does not run or override the gate.", "Evidence should preserve gate ownership.");
        RejectContains(evidence, "| Production -> Polish gate | PASS |", "Evidence must not claim the gate passed.");
        RejectContains(evidence, "| Stage advancement to Polish | PASS |", "Evidence must not claim stage advancement.");
    }

    public static void PriorStoriesAreClosedOrAcceptedRisk()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var storyDirectory = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure";

        RequireContains(evidence, "## Prior Story Closure Matrix", "Evidence should include the prior story closure matrix.");

        for (var index = 1; index <= 6; index++)
        {
            RequireContains(evidence, "Story 00" + index + ":", "Evidence should include Story 00" + index + ".");
        }

        AssertStoryComplete(storyDirectory + "/story-001-gate-failure-matrix-and-evidence-baseline.md");
        AssertStoryComplete(storyDirectory + "/story-002-loading-ui-observability-and-minimum-visible-duration.md");
        AssertStoryComplete(storyDirectory + "/story-003-default-flow-ux-accessibility-and-art-baseline.md");
        AssertStoryComplete(storyDirectory + "/story-004-manifest-drift-and-core-validate-degraded-closure.md");
        AssertStoryComplete(storyDirectory + "/story-005-gdunit-ci-export-preflight-boundary.md");
        AssertStoryComplete(storyDirectory + "/story-006-runtime-performance-baseline-and-developer-usability-sessions.md");
    }

    public static void FinalBlockerMatrixSummarizesEveryOriginalGateBlocker()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Original Gate Blocker Handoff Matrix", "Evidence should include final blocker handoff matrix.");
        RequireContains(evidence, "| Gate blocker | Owner story | Current status | Evidence | Handoff decision |", "Matrix should include required columns.");
        RequireContains(evidence, "| No documented playtest or developer usability sessions | Story 006 | PASS WITH WARNINGS |", "Usability blocker should be summarized.");
        RequireContains(evidence, "| UX, accessibility, and visual source-of-truth artifacts are missing | Story 003 | PASS WITH WARNINGS |", "UX/art blocker should be summarized.");
        RequireContains(evidence, "| CI/export/GdUnit toolchain is incomplete | Story 005 | PASS WITH WARNINGS |", "Build preflight blocker should be summarized.");
        RequireContains(evidence, "| Performance readiness is not proven | Story 006 | PASS WITH WARNINGS |", "Performance blocker should be summarized.");
        RequireContains(evidence, "| Loading UI observability is incomplete | Story 002 | PASS WITH WARNINGS |", "Loading blocker should be summarized.");
        RequireContains(evidence, "| Core validation remains degraded | Story 004 | ACCEPTED RISK |", "Core validation blocker should be summarized.");
        RequireContains(evidence, "| Stage source is missing | Story 007 | PASS WITH WARNINGS |", "Stage-source blocker should be summarized.");

        var rows = ParseRowsBetween(evidence, "## Original Gate Blocker Handoff Matrix", "## Smoke And QA Refresh State")
            .Where(row => row.Count == 5 && row[0] != "Gate blocker")
            .ToList();
        TestAssert.True(rows.Count == 7, "Final handoff matrix should contain exactly 7 blocker rows.");
        foreach (var row in rows)
        {
            TestAssert.True(row[1].Contains("Story 00", StringComparison.Ordinal), "Each blocker row should name an owner story.");
            TestAssert.True(row[3].Contains("ccgs-data/", StringComparison.Ordinal) || row[3].Contains("tests/", StringComparison.Ordinal), "Each blocker row should include an evidence path.");
        }
    }

    public static void SmokeAndQaRefreshStateIsExplicit()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var smoke = ReadRepositoryFile(SmokeRelativePath);
        var qa = ReadRepositoryFile(QaSignoffRelativePath);

        RequireContains(evidence, "## Smoke And QA Refresh State", "Evidence should include smoke/QA refresh state.");
        RequireContains(evidence, "| `/smoke-check sprint` | NOT RUN |", "Evidence should record smoke-check not rerun.");
        RequireContains(evidence, "Reason: Story 007 updated final handoff evidence without invoking the smoke-check workflow.", "Evidence should state exact smoke not-rerun reason.");
        RequireContains(evidence, "| `/team-qa sprint` | NOT RUN |", "Evidence should record team-qa not rerun.");
        RequireContains(evidence, "Reason: Story 007 updated final handoff evidence without invoking the team-qa workflow.", "Evidence should state exact QA not-rerun reason.");
        RequireContains(smoke, "S4-FIX-02 Story 007 final handoff addendum", "Smoke report should contain the final handoff addendum.");
        RequireContains(smoke, "Smoke workflow was not rerun by Story 007.", "Smoke addendum should preserve not-rerun boundary.");
        RequireContains(qa, "S4-FIX-02 Story 007 final handoff addendum", "QA sign-off should contain the final handoff addendum.");
        RequireContains(qa, "Team QA workflow was not rerun by Story 007.", "QA addendum should preserve not-rerun boundary.");
    }

    public static void StageSourcePolicyPreventsPrematureAdvancement()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Stage Source Policy", "Evidence should include stage source policy.");
        RequireContains(evidence, "`ccgs-data/production/stage.txt` is the future stage source file for project phase advancement.", "Evidence should define the stage source file.");
        RequireContains(evidence, "Current working stage remains Production until a new `/gate-check` passes.", "Evidence should keep current stage as Production.");
        RequireContains(evidence, "`stage.txt` must not be created or updated by Story 007.", "Evidence should block premature stage writes.");
        RequireContains(evidence, "`stage.txt` may be created or updated only after `/gate-check` returns a passing Production -> Polish verdict and the user explicitly confirms advancement.", "Evidence should define advancement condition.");
        RequireContains(evidence, "Stage advancement to Polish：`NOT RUN`", "Evidence should mark stage advancement as not run.");
        RequireContains(evidence, "Evidence documents may record readiness and accepted risks, but evidence documents are not the stage source.", "Evidence should prevent evidence files from acting as the stage source.");
        RejectContains(evidence, "Stage advancement to Polish：`PASS`", "Evidence must not claim stage advancement passed.");
    }

    public static void NextCommandAndFalseReadyRejectionAreActionable()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## False-Ready Rejection", "Evidence should include false-ready rejection.");
        RequireContains(evidence, "| Missing blocker row | FAIL |", "Evidence should reject missing blocker rows.");
        RequireContains(evidence, "| Missing story link | FAIL |", "Evidence should reject missing story links.");
        RequireContains(evidence, "| Premature Polish stage claim | FAIL |", "Evidence should reject premature stage claims.");
        RequireContains(evidence, "| C# runner substitutes for Godot/GdUnit/CI/export/manual evidence | FAIL |", "Evidence should reject C# false substitution.");
        RequireContains(evidence, "Exact next command: `/gate-check`", "Evidence should name the exact next command.");
        RequireContains(evidence, "Do not create or update `ccgs-data/production/stage.txt` until `/gate-check` passes and the user confirms advancement.", "Evidence should preserve stage safety boundary.");
        RequireContains(evidence, "No signing secret, store token, CDN credential, platform SDK approval, release artifact, or upload claim is introduced by this Story.", "Evidence should record the credential and release boundary.");
        RejectContains(evidence, "APPLE_", "Evidence should not introduce Apple signing variables.");
        RejectContains(evidence, "ANDROID_KEYSTORE", "Evidence should not introduce Android signing variables.");
        RejectContains(evidence, "STEAM_", "Evidence should not introduce Steam SDK variables.");
        RejectContains(evidence, "CDN_UPLOAD", "Evidence should not introduce CDN upload variables.");
    }

    public static void StoryAndEpicReferenceFinalHandoffEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the final handoff evidence file.");
        RequireContains(story, "tests/integration/tools/S4Fix02FinalGateHandoffTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, SmokeRelativePath, "Story should cite the smoke addendum path.");
        RequireContains(story, QaSignoffRelativePath, "Story should cite the QA addendum path.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_FINAL_GATE_HANDOFF_READY_WITH_CONDITIONS`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active during implementation or complete after story-done closes Story 007.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-007-final-smoke-qa-gate-handoff-and-stage-source-policy.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 007 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 007 as active or complete: " + row);
    }

    private static void AssertStoryComplete(string relativePath)
    {
        var story = ReadRepositoryFile(relativePath);
        RequireContains(story, "status: \"Complete\"", "Dependency story should be complete: " + relativePath);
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
