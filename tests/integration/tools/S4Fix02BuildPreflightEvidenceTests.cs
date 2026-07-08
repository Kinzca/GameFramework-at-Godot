internal static class S4Fix02BuildPreflightEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-02-gdunit-ci-export-preflight.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/story-005-gdunit-ci-export-preflight-boundary.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-production-to-polish-gate-evidence-closure/EPIC.md";
    private const string GdUnitRunnerRelativePath = "tests/gdunit4_runner.gd";
    private const string CiWorkflowRelativePath = ".github/workflows/tests.yml";
    private const string ExportPresetsRelativePath = "export_presets.cfg";

    public static void EvidenceDeclaresBuildPreflightScopeAndResult()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-02 Story 005：GdUnit / CI / Export Preflight Boundary 证据", "Evidence should declare Story 005 scope.");
        RequireContains(evidence, "当前结果：`S4_FIX_02_GDUNIT_CI_EXPORT_PREFLIGHT_HARDENED`", "Evidence should record the hardened implementation result.");
        RequireContains(evidence, "CI/export/GdUnit toolchain is incomplete", "Evidence should map the source gate blocker.");
        RequireContains(evidence, "ccgs-data/production/gate-checks/gate-production-to-polish-sprint-4-2026-07-03.md", "Evidence should cite the source gate report.");
        RequireContains(evidence, "| Production -> Polish gate | CONCERNS |", "Evidence should preserve the latest gate state.");
    }

    public static void GdUnitRunnerPathExistsAndLimitationsAreDocumented()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var runner = ReadRepositoryFile(GdUnitRunnerRelativePath);

        RequireContains(runner, "GDUNIT_CMD_TOOL_PATH", "Runner should name the command tool path constant.");
        RequireContains(runner, "res://addons/gdUnit4/bin/GdUnitCmdTool.gd", "Runner should validate the GdUnit command tool.");
        RequireContains(runner, "res://addons/gdUnit4/src/core/runners/GdUnitTestCIRunner.gd", "Runner should validate the CI runner script.");
        RequireContains(runner, "UIFORM_WALKTHROUGH_PROBE_PATH", "Runner should name the UIForm walkthrough probe.");
        RequireContains(runner, "GF_GDUNIT_UIFORM_WALKTHROUGH", "Runner should emit a stable UIForm walkthrough marker.");
        RequireContains(runner, "S4_FIX_02_GDUNIT_PREFLIGHT", "Runner should emit a stable preflight marker.");
        RequireContains(runner, "quit(0)", "Runner should return deterministic process exit codes.");

        RequireContains(evidence, "| GdUnit runner path | PASS WITH WARNINGS |", "Evidence should record runner path status.");
        RequireContains(evidence, "| GdUnit execution | PASS WITH WARNINGS |", "Evidence should record the headless GdUnit preflight state.");
        RequireContains(evidence, "`godot --headless --path . --script tests/gdunit4_runner.gd` | PASS WITH WARNINGS", "Evidence should document the preflight command boundary.");
        RequireContains(evidence, "--gf-uiform-auto-walkthrough", "Evidence should document the non-headless automated UIForm walkthrough switch.");
        RequireContains(evidence, "`addons/gdUnit4/runtest.sh --godot_binary \"$GODOT_BIN\"` | NOT RUN", "Evidence should document full GdUnit handoff without claiming it passed.");
    }

    public static void CiWorkflowRecordsRootBuildAndEvidenceRunnerCommands()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var workflow = ReadRepositoryFile(CiWorkflowRelativePath);

        RequireContains(workflow, "name: GameFramework Tests", "Workflow should have a stable name.");
        RequireContains(workflow, "dotnet restore GameFramework-at-Godot.csproj", "Workflow should restore the root project.");
        RequireContains(workflow, "dotnet restore tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj", "Workflow should restore the test project.");
        RequireContains(workflow, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false", "Workflow should build the root project.");
        RequireContains(workflow, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false", "Workflow should build the test project.");
        RequireContains(workflow, "Run registered C# evidence runner when evidence data is present", "Workflow should conditionally run the local evidence runner.");
        RequireContains(workflow, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build", "Workflow should record the registered C# evidence runner command.");
        RequireContains(workflow, "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate", "Workflow should record core-validate.");
        RequireContains(workflow, "if [ -d ccgs-data ]; then", "Workflow should guard evidence-runner execution on ccgs-data availability.");
        RequireContains(workflow, "Godot GdUnit UIForm walkthrough preflight", "Workflow should expose the Godot walkthrough preflight step.");
        RequireContains(workflow, "Export preset preflight", "Workflow should expose the export preset preflight step.");

        RequireContains(evidence, "| CI workflow file | PASS WITH WARNINGS |", "Evidence should record local CI workflow state.");
        RequireContains(evidence, "| Remote GitHub Actions run | NOT RUN |", "Evidence should avoid claiming hosted CI passed.");
        RequireContains(evidence, "Local YAML creation is not remote CI PASS.", "Evidence should reject false CI pass claims.");
        RequireContains(evidence, "| Hosted CI execution of C# evidence runner | PASS WITH WARNINGS |", "Evidence should keep hosted evidence-runner execution honest.");
    }

    public static void ExportPreflightStatesAreExplicitAndActionable()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(RepositoryFileExists(ExportPresetsRelativePath), "Export presets should exist for the minimum preflight profile.");
        RequireContains(evidence, "| Export preset | PASS WITH WARNINGS |", "Evidence should mark export preset as preflight-ready.");
        RequireContains(evidence, "| Export templates | NOT RUN |", "Evidence should mark export template verification as not run.");
        RequireContains(evidence, "| Release artifact | MISSING |", "Evidence should mark release artifact as missing.");
        RequireContains(evidence, "| `export_presets.cfg` | PRESENT |", "Evidence should include actionable export preset state.");
        RequireContains(evidence, "| Export artifact | MISSING |", "Evidence should include actionable artifact next step.");
        RequireContains(evidence, "`godot --headless --export-release \"Linux Debug Preflight\"` | NOT RUN", "Evidence should document export command state.");
    }

    public static void EvidenceDistinguishesAllBuildSurfaces()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## Preflight State Matrix", "Evidence should include the state matrix.");
        RequireContains(evidence, "| GdUnit runner path | PASS WITH WARNINGS |", "Evidence should include GdUnit runner path.");
        RequireContains(evidence, "| GdUnit execution | PASS WITH WARNINGS |", "Evidence should include GdUnit execution state.");
        RequireContains(evidence, "| C# runner | PASS |", "Evidence should include C# runner state.");
        RequireContains(evidence, "| CI workflow file | PASS WITH WARNINGS |", "Evidence should include CI workflow file state.");
        RequireContains(evidence, "| Remote GitHub Actions run | NOT RUN |", "Evidence should include hosted CI state.");
        RequireContains(evidence, "| Export preset | PASS WITH WARNINGS |", "Evidence should include export preset state.");
        RequireContains(evidence, "| Export templates | NOT RUN |", "Evidence should include export templates state.");
        RequireContains(evidence, "| Release artifact | MISSING |", "Evidence should include release artifact state.");
        RequireContains(evidence, "| Stage advancement to Polish | NOT RUN |", "Evidence should keep stage advancement separate.");
    }

    public static void EvidenceRejectsReleaseReadyClaimsWithoutArtifacts()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "## False-Ready Rejection", "Evidence should include false-ready rejection.");
        RequireContains(evidence, "| Release-ready claim | FAIL |", "Evidence should reject release-ready status.");
        RequireContains(evidence, "| Complete GF-BUILD BuildCLI | NOT RUN |", "Evidence should reject full BuildCLI completion.");
        RequireContains(evidence, "| Platform SDK readiness | NOT RUN |", "Evidence should keep SDK readiness out of scope.");
        TestAssert.True(!evidence.Contains("| Production -> Polish gate | PASS |", StringComparison.Ordinal), "Evidence must not claim the full gate passed.");
        TestAssert.True(!evidence.Contains("| Release artifact | PASS |", StringComparison.Ordinal), "Evidence must not claim release artifact readiness.");
        TestAssert.True(!evidence.Contains("| Stage advancement to Polish | PASS |", StringComparison.Ordinal), "Evidence must not claim stage advancement.");
    }

    public static void ScopeExcludesPlatformSdkSecretsAndReleasePublication()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var workflow = ReadRepositoryFile(CiWorkflowRelativePath);
        var runner = ReadRepositoryFile(GdUnitRunnerRelativePath);
        var combined = evidence + "\n" + workflow + "\n" + runner;

        RequireContains(evidence, "No platform SDK package was installed, enabled, selected, or validated.", "Evidence should keep platform SDKs out of scope.");
        RequireContains(evidence, "No signing secret, account token, credential, provisioning profile, or machine-local absolute path was committed.", "Evidence should record credential boundary.");
        RequireContains(evidence, "No store upload, CDN upload, notarization, export release, or complete GF-BUILD BuildCLI work was introduced.", "Evidence should reject release publication work.");
        RequireContains(evidence, "No runtime Core dependency on GdUnit or GitHub Actions was introduced.", "Evidence should avoid runtime dependency drift.");
        RequireContains(evidence, "`export_presets.cfg` exists only as a minimal `Linux Debug Preflight` preset", "Evidence should constrain the export preset scope.");

        RejectContains(combined, "secrets.", "Story files should not reference CI secret values.");
        RejectContains(combined, "APPLE_", "Story files should not introduce Apple signing/notarization variables.");
        RejectContains(combined, "ANDROID_KEYSTORE", "Story files should not introduce Android signing variables.");
        RejectContains(combined, "STEAM_", "Story files should not introduce Steam SDK variables.");
        RejectContains(combined, "STORE_UPLOAD", "Story files should not introduce store upload variables.");
        RejectContains(combined, "CDN_UPLOAD", "Story files should not introduce CDN upload variables.");
    }

    public static void StoryAndEpicReferenceBuildPreflightEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the build preflight evidence file.");
        RequireContains(story, "tests/integration/tools/S4Fix02BuildPreflightEvidenceTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "tests/gdunit4_runner.gd", "Story should cite the GdUnit preflight runner.");
        RequireContains(story, ".github/workflows/tests.yml", "Story should cite the CI workflow file.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_02_GDUNIT_CI_EXPORT_PREFLIGHT_BOUNDARY_CREATED`", "Story should record implementation result.");

        TestAssert.True(
            epic.Contains("status: \"In Progress\"", StringComparison.Ordinal) || epic.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Epic should be active while S4-FIX-02 stories are in progress or complete after final story closure.");
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-gdunit-ci-export-preflight-boundary.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
    }

    private static bool RepositoryFileExists(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(path);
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
