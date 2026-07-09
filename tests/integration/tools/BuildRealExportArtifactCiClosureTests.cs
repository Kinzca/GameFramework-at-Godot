using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildRealExportArtifactCiClosureTests
{
    private const string MatrixRelativePath = "profiles/export-matrix-debug.json";
    private const string WorkflowRelativePath = ".github/workflows/export-artifacts.yml";
    private const string ClosureEvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-production-baseline-export-ci-gate-closure.md";
    private const string RealExportEvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-real-export-artifacts.md";
    private const string SmokeRelativePath = "ccgs-data/production/qa/smoke/smoke-sprint-4-2026-07-09.md";
    private const string QaSignoffRelativePath = "ccgs-data/production/qa/signoffs/qa-signoff-sprint-4-2026-07-09.md";
    private const string GateRelativePath = "ccgs-data/production/gate-checks/gate-production-to-polish-stage-4-2026-07-09.md";
    private const string Story001RelativePath = "ccgs-data/production/epics/gf-production-baseline-closure-save-entity-export/story-001-save-service-user-data-file-store-and-migration-boundary.md";
    private const string Story002RelativePath = "ccgs-data/production/epics/gf-production-baseline-closure-save-entity-export/story-002-entity-runtime-adapter-packedscene-scenetree-lifecycle.md";
    private const string Story003RelativePath = "ccgs-data/production/epics/gf-production-baseline-closure-save-entity-export/story-003-production-export-hosted-ci-and-gate-evidence-closure.md";
    private const string ProductionEpicRelativePath = "ccgs-data/production/epics/gf-production-baseline-closure-save-entity-export/EPIC.md";
    private const string RealExportEpicRelativePath = "ccgs-data/production/epics/gf-build-real-export-artifact-ci-matrix/EPIC.md";
    private const string EpicsIndexRelativePath = "ccgs-data/production/epics/index.md";
    private const string ReleaseGateTestsRelativePath = "tests/integration/tools/RuntimeDebugPanelReleaseGateTests.cs";

    public static void ProductionBaselineExportMatrixEvidenceCoversTargetsAndScope()
    {
        var root = TestRepository.FindRepositoryRoot();
        var matrix = ReadMatrix(root);
        var evidence = Read(root, ClosureEvidenceRelativePath);
        var realExportEvidence = Read(root, RealExportEvidenceRelativePath);

        RequireEntry(matrix, "linux-debug", "linux", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "windows-debug", "windows", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "macos-debug", "macos", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "android-debug", "android", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "ios-debug", "ios", artifactRequired: false, allowManualHandoff: true);
        TestAssert.True(matrix.Entries.All(entry => !entry.HostedCiRequired), "Hosted export evidence should not be required for the current local-first baseline.");

        RequireContains(evidence, "Linux artifact: PASS", "Closure evidence should preserve Linux artifact status.");
        RequireContains(evidence, "Windows artifact: PASS", "Closure evidence should preserve Windows artifact status.");
        RequireContains(evidence, "macOS artifact: PASS", "Closure evidence should preserve macOS artifact status.");
        RequireContains(evidence, "Android artifact: BLOCKED", "Closure evidence should preserve Android artifact blocker.");
        RequireContains(evidence, "iOS artifact: MANUAL REQUIRED", "Closure evidence should preserve iOS manual handoff.");
        RequireContains(evidence, "SDK, hot update, CDN, and store submission remain out of scope", "Closure evidence should keep non-story release work out of scope.");
        RequireContains(realExportEvidence, "Windows/macOS/Android 为 P1 blocking artifact", "Real export evidence should define P1 artifact policy.");
    }

    public static void HostedCiDeferredDoesNotBlockLocalFirstBaseline()
    {
        var root = TestRepository.FindRepositoryRoot();
        var workflowPath = Path.Combine(root, ToSystemPath(WorkflowRelativePath));
        var evidence = Read(root, ClosureEvidenceRelativePath);
        var realExportEpic = Read(root, RealExportEpicRelativePath);
        var productionEpic = Read(root, ProductionEpicRelativePath);
        var index = Read(root, EpicsIndexRelativePath);

        TestAssert.True(!File.Exists(workflowPath), "Hosted export workflow should be absent while cloud export testing is out of scope.");
        RequireContains(evidence, "HOSTED_CI_EXPORT_WORKFLOW_DEFERRED", "Closure evidence should record the intentional hosted CI deferral.");
        RequireContains(evidence, "Workflow absence is intentional for the current local-first baseline.", "Closure evidence must reject false hosted CI requirements.");
        RequireContains(realExportEpic, "status: \"In Progress - Android Local Blocked / Hosted CI Deferred\"", "GF-BUILD real export Epic should remain in progress for Android/local artifact closure only.");
        RequireContains(productionEpic, "status: \"In Progress\"", "Production baseline Epic should remain in progress while Story 003 is active.");
        RequireContains(index, "| [GF-BUILD Real Export Artifact CI Matrix]", "Epics index should include the GF-BUILD real export Epic.");
        RequireContains(index, "hosted CI deferred", "Epics index should preserve hosted CI deferred status.");
    }

    public static void ArtifactVerifierRejectsUnsafeMissingEmptyWrongExtensionAndWrongDirectoryOutputs()
    {
        using var temp = new TempProject();
        var verifier = new BuildExportArtifactVerifier();

        RequireIssue(verifier.VerifyOutputPath(temp.Root, "android", "../outside.apk"), "gf.build.real_export.artifact_path_unsafe");
        RequireIssue(verifier.VerifyOutputPath(temp.Root, "android", "build/output/android/GameFramework-at-Godot.apk"), "gf.build.real_export.artifact_path_outside_preflight");
        RequireIssue(verifier.VerifyOutputPath(temp.Root, "android", "build/preflight/android/GameFramework-at-Godot.zip"), "gf.build.real_export.artifact_extension_mismatch");
        RequireIssue(verifier.Verify(temp.Root, "android", "build/preflight/android/Missing.apk"), "gf.build.real_export.artifact_missing");

        Write(temp.Root, "build/preflight/android/GameFramework-at-Godot.apk", string.Empty);
        RequireIssue(verifier.Verify(temp.Root, "android", "build/preflight/android/GameFramework-at-Godot.apk"), "gf.build.real_export.artifact_empty");

        Write(temp.Root, "build/preflight/android/GameFramework-at-Godot.apk", "apk-binary");
        TestAssert.Equal(0, verifier.Verify(temp.Root, "android", "build/preflight/android/GameFramework-at-Godot.apk").Count);
    }

    public static void ReleaseDebugGateEvidenceIsLinkedAndSanitized()
    {
        var root = TestRepository.FindRepositoryRoot();
        var releaseGateTests = Read(root, ReleaseGateTestsRelativePath);
        var evidence = Read(root, ClosureEvidenceRelativePath);

        RequireContains(releaseGateTests, "ReleaseModeDisablesProjectDefaultPanelAndReturnsReleaseDisabledReport", "Release gate test should prove release mode disables runtime debug panel.");
        RequireContains(releaseGateTests, "ReleaseGateRedactsSensitivePanelRowsAndActions", "Release gate test should prove redaction coverage.");
        RequireContains(releaseGateTests, "ReadOnlyAuditRejectsMutationLikeActionMetadata", "Release gate test should prove read-only release audit behavior.");
        RequireContains(evidence, "Release/debug gating evidence: PASS", "Closure evidence should summarize release/debug gating status.");
        RequireContains(evidence, "RuntimeDebugPanelReleaseGateTests.cs", "Closure evidence should cite the release gate tests.");
        RequireContains(evidence, "no runtime debug UI, no remote debugger bridge, no verbose trace sink", "Closure evidence should preserve ADR-0016 release-mode boundary.");
        TestAssert.True(!evidence.Contains("/Users/chengyibo", StringComparison.Ordinal), "Closure evidence should not expose user-local absolute paths.");
        TestAssert.True(!evidence.Contains("/private/tmp", StringComparison.Ordinal), "Closure evidence should not expose temp log paths.");
        TestAssert.True(!evidence.Contains("token=", StringComparison.OrdinalIgnoreCase), "Closure evidence should not expose token-like values.");
        TestAssert.True(!evidence.Contains("credential=", StringComparison.OrdinalIgnoreCase), "Closure evidence should not expose credential-like values.");
    }

    public static void PostSaveEntitySmokeQaAndGateReportsRecordExactVerdicts()
    {
        var root = TestRepository.FindRepositoryRoot();
        var story001 = Read(root, Story001RelativePath);
        var story002 = Read(root, Story002RelativePath);
        var evidence = Read(root, ClosureEvidenceRelativePath);
        var smoke = Read(root, SmokeRelativePath);
        var qa = Read(root, QaSignoffRelativePath);
        var gate = Read(root, GateRelativePath);

        RequireContains(story001, "status: \"Complete\"", "Story 001 must be complete before final gate closure.");
        RequireContains(story002, "status: \"Complete\"", "Story 002 must be complete before final gate closure.");
        RequireContains(evidence, "Story 001 status: Complete", "Closure evidence should record Story 001 dependency state.");
        RequireContains(evidence, "Story 002 status: Complete", "Closure evidence should record Story 002 dependency state.");
        RequireContains(smoke, "**Verdict**: PASS WITH WARNINGS", "Smoke rerun should record exact warning verdict.");
        RequireContains(qa, "**APPROVED WITH CONDITIONS**", "QA sign-off should record exact conditional approval.");
        RequireContains(gate, "**结论**: CONCERNS", "Gate rerun should record exact concerns verdict.");
        RequireContains(evidence, "Hosted export workflow | DEFERRED", "Closure evidence should keep hosted export workflow deferral visible.");
        RequireContains(gate, "Android P1 artifact 仍未产出", "Gate report should keep Android artifact blocker visible.");
    }

    public static void EvidenceStoryEpicAndIndexStatusesStaySynchronized()
    {
        var root = TestRepository.FindRepositoryRoot();
        var story = Read(root, Story003RelativePath);
        var epic = Read(root, ProductionEpicRelativePath);
        var index = Read(root, EpicsIndexRelativePath);
        var evidence = Read(root, ClosureEvidenceRelativePath);

        RequireContains(story, "status: \"Complete\"", "Story 003 should be complete after story-done verifies closure evidence.");
        RequireContains(story, "tests/integration/tools/BuildRealExportArtifactCiClosureTests.cs", "Story should cite the closure test file.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-production-baseline-export-ci-gate-closure.md", "Story should cite the closure evidence file.");
        RequireContains(story, "GF_PRODUCTION_BASELINE_EXPORT_CI_GATE_CLOSURE_READY_WITH_CONDITIONS", "Story should record the implementation result marker.");
        RequireContains(epic, "| 003 | [Production Export Hosted CI And Gate Evidence Closure](story-003-production-export-hosted-ci-and-gate-evidence-closure.md) | Integration | Complete |", "Epic should show Story 003 complete.");
        RequireContains(index, "| [GF Production Baseline Closure Save Entity Export]", "Index should include the production baseline Epic.");
        RequireContains(index, "3 stories complete; hosted CI deferred / Android artifact closure pending", "Index should summarize Story 003 as complete while keeping blockers visible.");
        RequireContains(evidence, "Epic status remains In Progress", "Closure evidence should prevent false Epic completion.");
        RequireContains(evidence, "Do not mark Epic Complete before Android artifact closure or an accepted Epic-level blocker handoff.", "Closure evidence should define the remaining completion gate.");
    }

    private static BuildExportMatrix ReadMatrix(string root)
    {
        return JsonSerializer.Deserialize<BuildExportMatrix>(
            Read(root, MatrixRelativePath),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Export matrix could not be parsed.");
    }

    private static void RequireEntry(
        BuildExportMatrix matrix,
        string id,
        string targetPlatform,
        bool artifactRequired,
        bool allowManualHandoff)
    {
        var entry = matrix.Entries.Single(item => item.Id == id);
        TestAssert.Equal(targetPlatform, entry.TargetPlatform);
        TestAssert.Equal(artifactRequired, entry.ArtifactRequired);
        TestAssert.Equal(allowManualHandoff, entry.AllowManualHandoff);
        TestAssert.True(entry.ArtifactPath.StartsWith($"build/preflight/{targetPlatform}/", StringComparison.Ordinal), "Matrix artifact path should stay under the target preflight directory.");
    }

    private static void RequireIssue(IReadOnlyList<BuildCliCommandIssue> issues, string code)
    {
        TestAssert.True(issues.Any(issue => issue.Code == code), "Expected issue: " + code);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static string Read(string root, string relativePath)
    {
        return File.ReadAllText(Path.Combine(root, ToSystemPath(relativePath)));
    }

    private static void Write(string root, string relativePath, string text)
    {
        var path = Path.Combine(root, ToSystemPath(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }
}
