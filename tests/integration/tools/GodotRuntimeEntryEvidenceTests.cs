internal static class GodotRuntimeEntryEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-entry-smoke.md";

    public static void EvidenceFileExistsAndDeclaresS4Scope()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Sprint 4 Godot Runtime Entry Smoke Evidence");
        RequireEvidence(evidence, "S4-02");
        RequireEvidence(evidence, "Story 004");
        RequireEvidence(evidence, "PASS WITH NOT RUN BOUNDARIES");
        RequireEvidence(evidence, "What this evidence proves");
        RequireEvidence(evidence, "What this evidence does not prove");
        RequireEvidence(evidence, "full `Autoload -> ProjectDefault -> Luban Config -> Resource -> Scene -> Loading UI -> MainMenu`");
        RejectFalsePass(evidence, "Luban config runtime");
        RejectFalsePass(evidence, "GF-RESOURCE loading");
        RejectFalsePass(evidence, "Loading UI adapter");
        RejectFalsePass(evidence, "FairyGUI");
    }

    public static void EvidenceLinksPriorSceneBootstrapAndWiringArtifacts()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "ccgs-data/production/qa/evidence/sprint-4-godot-runtime-scenes-mcp.md");
        RequireEvidence(evidence, "tests/integration/tools/GodotRuntimeSceneMcpEvidenceTests.cs");
        RequireEvidence(evidence, "tests/integration/core/GodotRuntimeEntryBootstrapTests.cs");
        RequireEvidence(evidence, "tests/integration/core/GodotRuntimeSceneKeyWiringTests.cs");
        RequireEvidence(evidence, "packages/project_default/payload/scenes/default/BootScene.tscn");
        RequireEvidence(evidence, "packages/project_default/payload/scenes/default/MainMenu.tscn");
        RequireEvidence(evidence, "packages/project_default/payload/scenes/default/Loading.tscn");
    }

    public static void EvidenceRecordsRequiredCommandResults()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate");
        RequireEvidence(evidence, "git diff --check");
        RequireEvidence(evidence, "| Root C# project build | PASS |");
        RequireEvidence(evidence, "| Test project build | PASS |");
        RequireEvidence(evidence, "| C# test runner | PASS |");
        RequireEvidence(evidence, "| `core-validate` | PASS_WITH_DEGRADED_REPORT |");
        RequireEvidence(evidence, "| Whitespace gate | PASS |");
        RequireEvidence(evidence, "Core Bootable: yes");
        RequireEvidence(evidence, "Overall Status: Degraded");
        RequireEvidence(evidence, "Exit Code: 0");
    }

    public static void EvidenceSeparatesRuntimeCoverageBoundaries()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "| MCP scene validation | PASS |");
        RequireEvidence(evidence, "| C# integration tests | PASS |");
        RequireEvidence(evidence, "| Godot editor manual play | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Actual runtime SceneTree transition | NOT RUN |");
        RequireEvidence(evidence, "| Export/CI | NOT RUN |");
        RequireEvidence(evidence, "| Luban config runtime | NOT RUN |");
        RequireEvidence(evidence, "| GF-RESOURCE loading | NOT RUN |");
        RequireEvidence(evidence, "| Loading UI adapter | NOT RUN |");
    }

    public static void EvidenceMarksUnrunGodotPathsHonestly()
    {
        var evidence = ReadEvidence();

        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Actual runtime SceneTree transition");
        RejectFalsePass(evidence, "Export/CI");
        RequireEvidence(evidence, "C# runner success is not counted as Godot editor, headless, GdUnit, export, or live SceneTree transition coverage.");
    }

    public static void EvidenceAvoidsSensitiveLocalAndDeferredScopeClaims()
    {
        var evidence = ReadEvidence();

        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence should avoid unnecessary absolute machine paths.");
        TestAssert.True(!evidence.Contains("local AI", StringComparison.OrdinalIgnoreCase), "Evidence should not expose local AI state.");
        RequireEvidence(evidence, "No Godot `Node`, `Resource`, middleware object, credential, token, or local machine secret is embedded in diagnostic payloads.");
        RequireEvidence(evidence, "S4-03");
        RequireEvidence(evidence, "S4-05");
        RequireEvidence(evidence, "S4-06");
        RequireEvidence(evidence, "S4-07");
    }

    private static string ReadEvidence()
    {
        var evidencePath = Path.Combine(TestRepository.FindRepositoryRoot(), EvidenceRelativePath);
        TestAssert.True(File.Exists(evidencePath), "Sprint 4 runtime entry smoke evidence should exist.");
        return File.ReadAllText(evidencePath);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), "Evidence should include: " + expected);
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun coverage passed: " + label);
    }
}
