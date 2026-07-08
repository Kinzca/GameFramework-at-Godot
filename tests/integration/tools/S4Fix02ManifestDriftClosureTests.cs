internal static class S4Fix02ManifestDriftClosureTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-manifest-drift-core-validate.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-004-manifest-drift-and-core-validate-degraded-closure.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string CoreValidateCommand = "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate";

    public static void EvidenceRecordsCurrentCoreValidateDrift()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-02 Story 004：Manifest Drift 与 Core Validate Degraded 关闭证据", "Evidence should declare Story 004 scope.");
        RequireContains(evidence, "当前结果：`S4_FIX_02_MANIFEST_DRIFT_ACCEPTED_NON_BLOCKING`", "Evidence should record implementation result.");
        RequireContains(evidence, "`" + CoreValidateCommand + "`", "Evidence should record the core-validate command.");
        RequireContains(evidence, "`Overall Status: Degraded`", "Evidence should preserve degraded status.");
        RequireContains(evidence, "`Core Bootable: yes`", "Evidence should preserve core bootable status.");
        RequireContains(evidence, "`Exit Code: 0`", "Evidence should record non-failing command exit.");
        RequireContains(evidence, "30 total, 1 error, 0 warning, 29 info", "Evidence should record the current finding summary.");
        RequireContains(evidence, "gf.local.target_missing", "Evidence should name the current drift diagnostic id.");
        RequireContains(evidence, "gdscript_toolkit", "Evidence should name the drifted package.");
        RequireContains(evidence, ".godot/gfg_tools/gdscript-toolkit", "Evidence should name the missing local target.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep the non-blocking Core boot impact visible.");
    }

    public static void EvidenceRecordsAcceptedRiskWithoutHidingDegradedStatus()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "处理策略：`ACCEPTED RISK`", "Evidence should record accepted-risk handling.");
        RequireContains(evidence, "这不是 `Overall Status: Healthy`，也不是 Production -> Polish clean gate pass。", "Evidence should reject a false healthy claim.");
        RequireContains(evidence, "Story 004 closes the S4-FIX-02 gate row `Core validation remains degraded` as `ACCEPTED RISK`, not `PASS`.", "Evidence should avoid converting the gate row into a pass.");
        RequireContains(evidence, "Production -> Polish gate remains `FAIL`", "Evidence should keep the full gate failed.");
        RequireContains(evidence, "`Overall Status` 仍然不能被宣称为 Healthy", "Evidence should state degraded status is still not healthy.");
        TestAssert.True(!evidence.Contains("| Production -> Polish gate | PASS |", StringComparison.Ordinal), "Evidence must not claim the full Production -> Polish gate passed.");
        TestAssert.True(!evidence.Contains("| Stage advancement to Polish | PASS |", StringComparison.Ordinal), "Evidence must not claim stage advancement passed.");
    }

    public static void EvidenceRecordsBeforeAndAfterCoreValidateSummaries()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Before core-validate", "Evidence should include before command summary.");
        RequireContains(evidence, "## After core-validate", "Evidence should include after command summary.");
        RequireContains(evidence, "| Before | `" + CoreValidateCommand + "` | 0 | yes | Degraded | 30 total, 1 error, 0 warning, 29 info |", "Evidence should record before result row.");
        RequireContains(evidence, "| After | `" + CoreValidateCommand + "` | 0 | yes | Degraded | 30 total, 1 error, 0 warning, 29 info |", "Evidence should record after result row.");
        RequireContains(evidence, "After 结果与 Before 相同是预期行为", "Evidence should explain why before and after are unchanged.");
    }

    public static void EvidenceSeparatesCoreBootFromLocalToolDrift()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Diagnostic Separation", "Evidence should include diagnostic separation.");
        RequireContains(evidence, "| Core installed state | PASS |", "Evidence should separate core installed state.");
        RequireContains(evidence, "| Autoload readiness | PASS |", "Evidence should separate autoload readiness.");
        RequireContains(evidence, "| Bootable preflight | PASS |", "Evidence should separate bootability.");
        RequireContains(evidence, "| Manifest validation | PASS |", "Evidence should separate manifest structure.");
        RequireContains(evidence, "| Local file presence | ACCEPTED RISK |", "Evidence should classify local drift as accepted risk.");
        RequireContains(evidence, "| Runtime Core boot impact | PASS | `BlocksCoreBoot=no`; exit code remains 0. |", "Evidence should preserve Core boot impact.");
        RequireContains(evidence, "| Production -> Polish gate | FAIL |", "Evidence should keep the full gate failed.");
        RequireContains(evidence, "| Stage advancement to Polish | NOT RUN |", "Evidence should avoid stage advancement.");
    }

    public static void EvidencePreservesPackageMutationBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var manifest = ReadRepositoryFile(ManifestRelativePath);
        var lockFile = ReadRepositoryFile(LockRelativePath);

        RequireContains(evidence, "No unrelated manifest package was installed, removed, or enabled by this Story.", "Evidence should preserve package mutation boundary.");
        RequireContains(evidence, "`framework.addons.json` remains the package source-of-truth for `gdscript_toolkit`.", "Evidence should cite manifest boundary.");
        RequireContains(evidence, "`framework.addons.lock.json` still contains `gdscript_toolkit`", "Evidence should cite lock boundary.");
        RequireContains(evidence, "No network download was run.", "Evidence should reject unapproved network download.");
        RequireContains(evidence, "No package enablement was changed.", "Evidence should reject plugin enablement changes.");
        RequireContains(manifest, "\"id\": \"gdscript_toolkit\"", "Manifest should still contain gdscript_toolkit.");
        RequireContains(lockFile, "\"id\": \"gdscript_toolkit\"", "Lock file should still contain gdscript_toolkit.");
        RequireContains(lockFile, "\"target_path\": \".godot/gfg_tools/gdscript-toolkit\"", "Lock file should preserve the local target path under discussion.");
    }

    public static void StoryAndEpicReferenceManifestDriftEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the manifest drift evidence file.");
        RequireContains(story, "tests/integration/tools/S4Fix02ManifestDriftClosureTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "core-validate` before/after command output summary", "Story should still require before/after command evidence.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_MANIFEST_DRIFT_ACCEPTED_NON_BLOCKING`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-FIX-02 stories are in progress or complete after final story closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-manifest-drift-and-core-validate-degraded-closure.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);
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
}
