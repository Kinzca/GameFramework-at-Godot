internal static class S4FixRuntimeSmokeGateEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-runtime-smoke-gate.md";
    private const string S407EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-end-to-end-runtime-smoke.md";
    private const string S408EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-build-test-evidence.md";
    private const string SmokeReportRelativePath = "ccgs-data/production/qa/smoke/smoke-sprint-4-2026-06-30.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/story-004-runtime-smoke-evidence-refresh-and-sprint-gate-handoff.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/EPIC.md";

    public static void FinalGateEvidenceLinksS4FixInputs()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-01 Runtime Smoke Gate Evidence", "Final gate evidence should declare the S4-FIX scope.");
        RequireContains(evidence, "Current verdict: `S4-FIX RUNTIME GATE: AUTOLOAD CORE BOOT REPAIRED / DEFAULT FLOW LIVE PROBE STOPS AT PROJECTDEFAULT BOOTSTRAP`", "Final gate evidence should state the mixed post-fix verdict.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-autoload-loader-diagnosis.md", "Final gate evidence should link diagnosis evidence.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/s4-fix-headless-runtime-boot.md", "Final gate evidence should link headless runtime evidence.");
        RequireContains(evidence, "Story 001 diagnosis", "Final gate evidence should summarize Story 001.");
        RequireContains(evidence, "Story 002 repair", "Final gate evidence should summarize Story 002.");
        RequireContains(evidence, "Story 003 headless runtime", "Final gate evidence should summarize Story 003.");
    }

    public static void FinalGateRecordsCommandsAndStatusMatrix()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Command Results", "Final gate evidence should include command results.");
        RequireContains(evidence, "`dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Final gate evidence should record root build.");
        RequireContains(evidence, "`dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false` | PASS | 0 warnings / 0 errors", "Final gate evidence should record test build.");
        RequireContains(evidence, "`dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build` | PASS | 431 registered C# runner checks passed", "Final gate evidence should record the registered runner count after Story 004 tests.");
        RequireContains(evidence, "`dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate` | PASS | Exit code 0; Core Bootable: `yes`; Overall Status: `Degraded`", "Final gate evidence should record core-validate.");
        RequireContains(evidence, "`/Users/chengyibo/Downloads/Godot_mono_4.7.app/Contents/MacOS/Godot --version` | PASS | Returned `4.7.stable.mono.official.5b4e0cb0f`", "Final gate evidence should record selected Godot .NET version.");
        RequireContains(evidence, "`/Users/chengyibo/Downloads/Godot_mono_4.7.app/Contents/MacOS/Godot --headless --path . --script res://tests/integration/godot/s4_fix_headless_runtime_probe.gd` | PASS | Exit code 0; emitted `GF_PROBE:autoload_present=true`", "Final gate evidence should record the live probe command.");

        RequireContains(evidence, "Final S4-FIX Status Matrix", "Final gate evidence should include a status matrix.");
        RequireContains(evidence, "| Previous C# Autoload loader blocker | PASS |", "Previous loader blocker should be marked resolved only with proof.");
        RequireContains(evidence, "| Live `GameFrameworkRoot` Autoload instantiated | PASS |", "Final gate should mark live Autoload instantiation as PASS.");
        RequireContains(evidence, "| Core boot state `Booted` | PASS |", "Final gate should mark Core boot as PASS.");
        RequireContains(evidence, "| ProjectDefault bootstrap procedure | PASS |", "Final gate should mark default bootstrap as PASS.");
        RequireContains(evidence, "| Default flow progression beyond `default.bootstrap` | NOT RUN |", "Final gate should not claim progression beyond bootstrap.");
        RequireContains(evidence, "| Actual transition to `MainMenu.tscn` | NOT RUN |", "Final gate should not claim MainMenu transition.");
        RequireContains(evidence, "| GdUnit project coverage | FAIL |", "Final gate should preserve GdUnit as failed from the last available run.");
        RequireContains(evidence, "| Export preset | MISSING |", "Final gate should preserve missing export preset state.");
        RequireContains(evidence, "| CI workflow | MISSING |", "Final gate should preserve missing CI state.");
    }

    public static void SprintEvidenceIsRefreshedOnlyWhereProofExists()
    {
        var s407 = ReadRepositoryFile(S407EvidenceRelativePath);
        var s408 = ReadRepositoryFile(S408EvidenceRelativePath);
        var smoke = ReadRepositoryFile(SmokeReportRelativePath);

        RequireContains(s407, "S4-FIX-01 Refresh Addendum", "S4-07 evidence should contain a post-fix addendum.");
        RequireContains(s408, "S4-FIX-01 Post-Gate Refresh Addendum", "S4-08 evidence should contain a post-fix addendum.");
        RequireContains(smoke, "S4-FIX-01 Post-Fix Addendum", "Smoke report should contain a post-fix addendum.");

        RequireContains(s407, "Historical S4-07 live runtime failure is preserved", "S4-07 addendum should preserve historical failure context.");
        RequireContains(s407, "| S4-FIX selected .NET headless Core boot | PASS |", "S4-07 addendum should record the proven post-fix Core boot.");
        RequireContains(s407, "| MainMenu transition after S4-FIX | NOT RUN |", "S4-07 addendum should keep MainMenu unrun.");
        RequireContains(s408, "| Previous S4-08 live runtime blocker | PASS |", "S4-08 addendum should record the resolved loader blocker.");
        RequireContains(s408, "| Sprint 4 unconditional live-runtime approval | FAIL |", "S4-08 addendum should not approve the full live runtime chain.");
        RequireContains(smoke, "The original smoke verdict remains `FAIL` until `/smoke-check sprint` is rerun.", "Smoke report should require a real rerun before changing verdict.");
    }

    public static void PreviousBlockerResolutionIsPrecise()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Previous live runtime blocker: `RESOLVED`", "Final evidence should explicitly mark the old blocker resolved.");
        RequireContains(evidence, "`No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs` signature is absent", "Final evidence should name the resolved signature.");
        RequireContains(evidence, "GF_PROBE:autoload_present=true", "Final evidence should include live Autoload proof.");
        RequireContains(evidence, "GF_PROBE:snapshot=root_instantiated=true;boot_state=Booted", "Final evidence should include live Core boot proof.");
        RequireContains(evidence, "current_procedure_id=default.bootstrap", "Final evidence should include current procedure proof.");
        RequireContains(evidence, "First remaining runtime boundary: `Default flow progression beyond default.bootstrap`", "Final evidence should name the new first boundary.");
        RequireContains(evidence, "This is a later boundary than the repaired C# Autoload loader failure.", "Final evidence should distinguish new boundary from old blocker.");
    }

    public static void RuntimeProofClaimsStayHonest()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Actual transition to `MainMenu.tscn` | NOT RUN |", "MainMenu transition should remain unrun.");
        RequireContains(evidence, "| Loading UI visual/status observation | NOT RUN |", "Loading UI visual proof should remain unrun.");
        RequireContains(evidence, "| Screenshot evidence | NOT RUN |", "Screenshot proof should remain unrun.");
        RequireContains(evidence, "| Godot MCP scene/resource inspection after S4-FIX | NOT RUN |", "MCP proof should remain unrun unless actually performed.");
        RequireContains(evidence, "| GdUnit project coverage | FAIL |", "GdUnit should not become PASS without a successful run.");
        RejectFalsePass(evidence, "Actual transition to `MainMenu.tscn`");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
        RejectFalsePass(evidence, "Screenshot evidence");
        RejectFalsePass(evidence, "Godot MCP scene/resource inspection after S4-FIX");
        RejectFalsePass(evidence, "GdUnit project coverage");
    }

    public static void HandoffIsActionableAndScoped()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Recommended next command: `/smoke-check sprint`", "Final evidence should recommend rerunning smoke-check first.");
        RequireContains(evidence, "Do not proceed directly to `/team-qa sprint` or `/gate-check` before the refreshed smoke result is recorded.", "Final evidence should block direct gate advancement.");
        RequireContains(evidence, "After a refreshed smoke report, proceed to `/team-qa sprint` only with the remaining MainMenu/Loading UI/screenshot gaps carried as conditions.", "Final evidence should define conditional QA handoff.");
        RequireContains(evidence, "Create a targeted follow-up for default-flow progression/MainMenu/Loading UI visual proof if refreshed smoke requires full live chain closure.", "Final evidence should identify when another fix story is needed.");
        RequireContains(evidence, "This story does not implement GF-BUILD BuildCLI, export profiles, CI workflows, GdUnit project tests, FairyGUI/UIForm, audio/input/camera, gameplay, resource manifests, patch catalogs, or platform SDK automation.", "Final evidence should preserve out-of-scope boundaries.");
    }

    public static void StoryAndEpicReferenceGateEvidenceAndTest()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, "tests/integration/tools/S4FixRuntimeSmokeGateEvidenceTests.cs", "Story should cite the required evidence test.");
        RequireContains(story, "ccgs-data/production/qa/evidence/s4-fix-runtime-smoke-gate.md", "Story should cite the final gate evidence.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created after implementation.");
        RequireContains(story, "Current implementation result: `S4_FIX_RUNTIME_SMOKE_GATE_REFRESHED`", "Story should record the implementation result.");
        RequireContains(epic, "s4-fix-runtime-smoke-gate.md", "Epic should cite the final S4-FIX gate evidence.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-runtime-smoke-evidence-refresh-and-sprint-gate-handoff.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);
    }

    public static void EvidenceUsesApprovedStatesAndSafetyBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Status Vocabulary", "Final evidence should define approved status vocabulary.");
        RequireContains(evidence, "No signing secrets, account tokens, credentials, local AI state, raw debugger sessions, Godot `Node` objects, Godot `Resource` objects, or middleware objects are recorded.", "Final evidence should record safety boundaries.");
        TestAssert.True(!evidence.Contains("| OK |", StringComparison.Ordinal), "Evidence should not use OK as a state.");
        TestAssert.True(!evidence.Contains("| TBD |", StringComparison.Ordinal), "Evidence should not use TBD as a state.");
        TestAssert.True(!evidence.Contains("| PASS_WITH", StringComparison.Ordinal), "Evidence should not invent non-approved PASS states.");
        TestAssert.True(!evidence.Contains("password", StringComparison.OrdinalIgnoreCase), "Evidence should not contain password material.");
        TestAssert.True(!evidence.Contains("api_key", StringComparison.OrdinalIgnoreCase), "Evidence should not contain API key material.");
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
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun or failed coverage passed: " + label);
    }
}
