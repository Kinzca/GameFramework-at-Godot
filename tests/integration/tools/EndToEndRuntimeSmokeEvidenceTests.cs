internal static class EndToEndRuntimeSmokeEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md";
    private const string StoryOneRelativePath = "ccgs-data/production/epics/sprint-4-end-to-end-runtime-smoke-evidence/story-001-runtime-smoke-evidence-matrix-and-preflight-boundary.md";
    private const string StoryFourRelativePath = "ccgs-data/production/epics/sprint-4-end-to-end-runtime-smoke-evidence/story-004-final-smoke-report-and-s4-08-gate-handoff.md";

    private static readonly HashSet<string> AllowedCoverageStates = new(StringComparer.Ordinal)
    {
        "PASS",
        "FAIL",
        "NOT RUN",
        "UNAVAILABLE",
        "MISSING",
    };

    public static void EvidenceMatrixDeclaresFullS407SmokeChain()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Sprint 4 End-to-End Runtime Smoke Evidence", "Evidence should declare the Sprint 4 runtime smoke scope.");
        RequireContains(evidence, "Current verdict: `FINAL S4-07: C# INTEGRATION PASS / LIVE GODOT RUNTIME FAILS AT AUTOLOAD CORE BOOT`", "Evidence should reflect the final S4-07 mixed verdict.");
        RequireContains(evidence, "`Autoload -> ProjectDefault -> Luban Config -> Resource -> Scene -> Loading UI -> MainMenu`", "Evidence should define the full S4-07 smoke chain.");
        RequireContains(evidence, "S4-07 Coverage Matrix", "Evidence should include a coverage matrix.");
        RequireContains(evidence, "| Evidence matrix and status vocabulary | PASS | Story 001 |", "Story 001 matrix row should be marked PASS.");
        RequireContains(evidence, "| C# integration chain smoke | PASS | Story 002 |", "Story 002 C# integration coverage should be marked PASS after the chain smoke is implemented.");
        RequireContains(evidence, "| Godot MCP scene/resource inspection for S4-07 | UNAVAILABLE | Story 003 |", "Story 003 MCP status should be reflected in the matrix.");
        RequireContains(evidence, "| Godot headless | FAIL | Story 003 |", "Story 003 headless status should be reflected in the matrix.");
        RequireContains(evidence, "| GdUnit | FAIL | Story 003 |", "Story 003 GdUnit status should be reflected in the matrix.");
        RequireContains(evidence, "| Actual `.tscn` transition observation | FAIL | Story 003 |", "Story 003 transition status should be reflected in the matrix.");
        RequireContains(evidence, "| Export/CI coverage | MISSING | Story 003 or S4-08/S4-11 |", "Story 003 export/CI status should be reflected in the matrix.");
        RequireContains(evidence, "| Final S4-07 verdict and S4-08 handoff | PASS | Story 004 |", "Story 004 final verdict and S4-08 handoff should be marked PASS after closeout.");
    }

    public static void EvidenceLinksAllSprintFourPreflightInputs()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Preflight Inputs", "Evidence should include preflight input links.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-entry-smoke.md", "Evidence should link S4-02 runtime-entry evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-scenes-mcp.md", "Evidence should link S4-02 MCP scene evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md", "Evidence should link S4-03 Luban evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-config-runtime-bridge.md", "Evidence should link S4-04 config runtime evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-resource-catalog-load.md", "Evidence should link S4-05 resource evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-loading-ui-adapter.md", "Evidence should link S4-06 loading UI adapter evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-loading-ui-scene-mcp.md", "Evidence should link S4-06 loading UI scene evidence.");
        RequireContains(evidence, "Missing links must be marked `MISSING`", "Evidence should define missing-link handling.");
    }

    public static void EvidenceUsesOnlyApprovedCoverageStateVocabulary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Allowed coverage states", "Evidence should document the allowed state vocabulary.");
        foreach (var state in AllowedCoverageStates)
        {
            RequireContains(evidence, "`" + state + "`", "Evidence should document allowed state: " + state);
        }

        foreach (var line in evidence.Split('\n'))
        {
            var cells = ParseMarkdownRow(line);
            if (cells.Count < 3 || cells[1].Equals("Status", StringComparison.Ordinal))
            {
                continue;
            }

            if (LooksLikeStatusCell(cells[1]))
            {
                TestAssert.True(
                    AllowedCoverageStates.Contains(cells[1]),
                    "Unexpected evidence status '" + cells[1] + "' in row: " + line);
            }
        }
    }

    public static void EvidenceRejectsFalseRuntimeProofFromCSharpCoverage()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "False-Positive Boundary", "Evidence should include a false-positive boundary section.");
        RequireContains(evidence, "C# runner PASS does not prove Godot MCP, Godot editor manual play, Godot headless, GdUnit, screenshot, export, or real `.tscn` transition proof.", "Evidence should reject C# runner false positives.");
        RequireContains(evidence, "File existence does not prove runtime consumption.", "Evidence should separate files from runtime use.");
        RequireContains(evidence, "Generated Luban artifacts do not prove the default flow consumed them unless the GF-CONFIG runtime bridge is exercised.", "Evidence should separate generated files from runtime config consumption.");
        RequireContains(evidence, "GF-RESOURCE catalog entries do not prove live Godot scene transition unless `ISceneService` and the Godot-facing transition adapter are exercised.", "Evidence should separate catalog proof from live transition proof.");
        RequireContains(evidence, "The Loading UI adapter PASS from S4-06 is adapter-level proof. It is not live Godot rendering, screenshot, or visual status proof.", "Evidence should separate adapter proof from visual proof.");

        RejectFalsePass(evidence, "Godot MCP scene/resource inspection for S4-07");
        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "Actual `.tscn` transition observation");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
        RejectFalsePass(evidence, "Screenshot");
        RejectFalsePass(evidence, "Export/CI coverage");
    }

    public static void EvidenceDocumentsStoryOwnershipAndSanitizedDiagnostics()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryOneRelativePath);

        RequireContains(evidence, "Required Story Handoff", "Evidence should document handoff responsibilities.");
        RequireContains(evidence, "Story 001: Runtime Smoke Evidence Matrix And Preflight Boundary", "Evidence should name Story 001.");
        RequireContains(evidence, "Story 002: Autoload ProjectDefault Config Resource Scene Ui Chain Smoke", "Evidence should name Story 002.");
        RequireContains(evidence, "Story 003: Godot MCP Editor Headless Runtime Walkthrough Evidence", "Evidence should name Story 003.");
        RequireContains(evidence, "Story 004: Final Smoke Report And S4-08 Gate Handoff", "Evidence should name Story 004.");
        RequireContains(evidence, "| Story 004: Final Smoke Report And S4-08 Gate Handoff | PASS |", "Evidence should mark the Story 004 handoff row complete.");
        RequireContains(evidence, "Evidence records must stay sanitized", "Evidence should include safety guidance.");
        RequireContains(evidence, "no credentials", "Evidence should forbid credentials.");
        RequireContains(evidence, "no tokens", "Evidence should forbid tokens.");
        RequireContains(evidence, "no local AI state", "Evidence should forbid local AI state.");
        RequireContains(evidence, "no Godot `Node` or `Resource` objects in diagnostic payloads", "Evidence should forbid Godot object payloads.");
        RequireContains(evidence, "tests/integration/tools/GodotRuntimeWalkthroughEvidenceTests.cs", "Evidence should cite the Story 003 evidence test.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-walkthrough.md", "Evidence should cite the Story 003 walkthrough evidence.");
        RequireContains(story, "tests/integration/tools/EndToEndRuntimeSmokeEvidenceTests.cs", "Story should cite the required evidence test file.");
        RequireContains(story, "This story creates the evidence boundary only.", "Story should keep the evidence-only boundary.");
    }

    public static void FinalSmokeReportStatesClearVerdictAndFailedRuntimePhase()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Final S4-07 Verdict", "Evidence should include a final verdict section.");
        RequireContains(evidence, "The full `Autoload -> ProjectDefault -> Luban Config -> Resource -> Scene -> Loading UI -> MainMenu` chain did **not** reach `MainMenu.tscn` in live Godot runtime evidence.", "Final verdict should explicitly state that MainMenu was not reached.");
        RequireContains(evidence, "| Godot headless runtime start | FAIL |", "Final verdict should keep headless runtime as failed.");
        RequireContains(evidence, "| Actual `.tscn` transition to `MainMenu.tscn` | FAIL |", "Final verdict should keep live transition as failed.");
        RequireContains(evidence, "Runtime stopped at failed phase `Autoload/Core boot`", "Final verdict should identify the failed phase.");
        RequireContains(evidence, "S4-07 is closed as an evidence/handoff story, not as a live Godot runtime PASS.", "Final verdict should avoid claiming a live runtime PASS.");
        RejectFalsePass(evidence, "Godot headless runtime start");
        RejectFalsePass(evidence, "Actual `.tscn` transition to `MainMenu.tscn`");
    }

    public static void FinalSmokeReportLinksStoryEvidenceAndProofFiles()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "story-001-runtime-smoke-evidence-matrix-and-preflight-boundary.md", "Final report should link Story 001.");
        RequireContains(evidence, "story-002-autoload-projectdefault-config-resource-scene-ui-chain-smoke.md", "Final report should link Story 002.");
        RequireContains(evidence, "story-003-godot-mcp-editor-headless-runtime-walkthrough-evidence.md", "Final report should link Story 003.");
        RequireContains(evidence, "story-004-final-smoke-report-and-s4-08-gate-handoff.md", "Final report should link Story 004.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-walkthrough.md", "Final report should link the Godot walkthrough evidence.");
        RequireContains(evidence, "tests/integration/tools/GodotRuntimeWalkthroughEvidenceTests.cs", "Final report should link the Story 003 walkthrough test.");
        RequireContains(evidence, "Story 004 final evidence assertions in `EndToEndRuntimeSmokeEvidenceTests.cs`", "Final report should link Story 004 evidence assertions.");
    }

    public static void FinalSmokeReportRecordsStoryFourVerificationCommands()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryFourRelativePath);

        RequireContains(evidence, "Story 004 Verification Commands", "Final report should include Story 004 verification commands.");
        RequireContains(evidence, "`dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS", "Final report should record root build command and result.");
        RequireContains(evidence, "`dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS", "Final report should record test build command and result.");
        RequireContains(evidence, "`dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build` | PASS | 396 registered C# runner checks passed", "Final report should record C# runner command and count.");
        RequireContains(evidence, "`dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate` | PASS", "Final report should record core-validate command and result.");
        RequireContains(evidence, "`bash .ccgs-core/hooks/verify-schema.sh ccgs-data/production/epics/sprint-4-end-to-end-runtime-smoke-evidence/story-004-final-smoke-report-and-s4-08-gate-handoff.md story` | PASS", "Final report should record Story 004 schema validation.");
        RequireContains(evidence, "`bash .ccgs-core/hooks/verify-schema.sh ccgs-data/production/epics/sprint-4-end-to-end-runtime-smoke-evidence/EPIC.md epic` | PASS", "Final report should record EPIC schema validation.");
        RequireContains(evidence, "`git diff --check` | PASS", "Final report should record whitespace gate.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark required evidence created after implementation.");
    }

    public static void FinalSmokeReportDefinesActionableS408GateHandoff()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-08 Gate Handoff", "Final report should include S4-08 handoff.");
        RequireContains(evidence, "| Root Godot C# build | PASS | Rerun `dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` as part of the gate. |", "S4-08 handoff should tell the gate to rerun the root build.");
        RequireContains(evidence, "| C# runner | PASS | Rerun `dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build`; current Story 004 evidence expects 396 registered checks. |", "S4-08 handoff should tell the gate to rerun the C# runner.");
        RequireContains(evidence, "| Godot MCP scene/resource inspection | UNAVAILABLE | Do not mark PASS unless the editor-side primary server becomes reachable and scene/resource inspection actually runs. |", "S4-08 handoff should keep MCP proof unavailable.");
        RequireContains(evidence, "| Godot headless runtime start | FAIL | Do not mark PASS until the C# Autoload loader failure is fixed and a fresh headless run reaches Core boot/default flow. |", "S4-08 handoff should keep headless runtime failed.");
        RequireContains(evidence, "| Actual `.tscn` transition to `MainMenu.tscn` | FAIL | Do not mark PASS until live Godot runtime reaches or observes the transition to `MainMenu.tscn`. |", "S4-08 handoff should keep live transition failed.");
        RequireContains(evidence, "| Screenshot | NOT RUN | Requires an actual screenshot artifact; file existence or C# tests are not substitutes. |", "S4-08 handoff should keep screenshot unrun.");
        RequireContains(evidence, "| Export/CI coverage | MISSING | Requires `export_presets.cfg` and `.github/workflows`, or an explicit gate decision to defer. |", "S4-08 handoff should keep export/CI missing.");
        RequireContains(evidence, "| `/smoke-check sprint`, `/team-qa sprint`, `/gate-check` | NOT RUN | These are S4-08 and post-S4-08 workflow actions, not Story 004 scope. |", "S4-08 handoff should not claim sprint gates were run.");
    }

    public static void FinalSmokeReportPreservesStoryFourScopeBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryFourRelativePath);

        RequireContains(evidence, "Run S4-08 after Story 004 code review and story completion", "Final report should point to S4-08 after Story 004.");
        RequireContains(evidence, "`/create-epics S4-08：Sprint 4 Build/Test/Smoke Gate`", "Final report should identify the next S4-08 planning action.");
        RequireContains(story, "This story closes S4-07 only. It does not run `/smoke-check sprint`, `/team-qa sprint`, or `/gate-check`; those belong after S4-08.", "Story should preserve the gate boundary.");
        RequireContains(story, "S4-08: Sprint 4 build/test/smoke gate.", "Story should keep S4-08 out of scope.");
    }

    public static void EvidenceAvoidsMachineLocalLeaksAndUnapprovedStatusWords()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should avoid unnecessary absolute machine paths.");
        TestAssert.True(!evidence.Contains("| OK |", StringComparison.Ordinal), "Evidence should not use OK as a coverage state.");
        TestAssert.True(!evidence.Contains("| Skipped |", StringComparison.Ordinal), "Evidence should not use Skipped as a coverage state.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not use TBD as a coverage state.");
        TestAssert.True(!evidence.Contains("| PASS_WITH", StringComparison.Ordinal), "Evidence should use only the approved S4-07 state vocabulary.");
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

    private static bool LooksLikeStatusCell(string value)
    {
        return value.Length > 0 && value.All(character => char.IsUpper(character) || character == ' ');
    }
}
