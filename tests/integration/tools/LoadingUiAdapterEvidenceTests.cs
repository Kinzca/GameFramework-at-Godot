internal static class LoadingUiAdapterEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-loading-ui-adapter.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/EPIC.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/story-004-default-flow-loading-ui-evidence-and-s4-07-handoff.md";

    public static void EvidenceConnectsDefaultFlowStatusToUiResourceAndAdapterProof()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Story 004 handoff coverage", "Evidence should include a Story 004 handoff section.");
        RequireContains(evidence, "| Default Flow loading/status state | PASS |", "Evidence should prove the source loading/status state separately.");
        RequireContains(evidence, "| UI adapter command boundary | PASS |", "Evidence should prove the UI service command boundary.");
        RequireContains(evidence, "| UI/resource key | PASS |", "Evidence should prove the loading UI resource key boundary.");
        RequireContains(evidence, "| Adapter-level status rendering | PASS |", "Evidence should prove adapter-level status snapshot binding.");
        RequireContains(evidence, "`DefaultLoadingStatusPresenter`", "Evidence should cite the Default Flow status presenter.");
        RequireContains(evidence, "`GodotLoadingUiAdapter`", "Evidence should cite the concrete Project Default adapter.");
        RequireContains(evidence, "`ui.default.loading`", "Evidence should cite the stable UI/resource key.");
        RequireContains(evidence, "`GodotLoadingUiStatusSnapshot`", "Evidence should cite the plain adapter status snapshot.");
        RequireContains(evidence, "This is adapter-level runtime proof, not live Godot rendering proof.", "Evidence should keep adapter proof separate from live rendering.");
    }

    public static void EvidenceKeepsCoreOnlyBootAndProjectDefaultFailurePathsSeparate()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Core-only boot without Project Default UI | PASS |", "Evidence should prove Core-only boot remains valid.");
        RequireContains(evidence, "`FallbackUiService`", "Evidence should cite the Core fallback UI service.");
        RequireContains(evidence, "`UiServiceFallbackLifecycleTests.CoreOnlyBootRemainsValidWhenConcreteUiAdapterIsMissing`", "Evidence should cite the Core-only UI fallback test.");
        RequireContains(evidence, "| Missing Project Default UI/key | PASS |", "Evidence should record Project Default degradation.");
        RequireContains(evidence, "`gf.resource.key.unknown`", "Evidence should cite the missing key diagnostic.");
        RequireContains(evidence, "`gf.ui.loading.resource_load_failed`", "Evidence should cite resource failure diagnostics.");
        RequireContains(evidence, "non-Core-blocking", "Evidence should state missing Project Default UI is non-Core-blocking.");
        RequireContains(evidence, "Project Default proof path", "Evidence should name the Project Default proof path.");
    }

    public static void EvidenceDistinguishesCoverageStatesAndRejectsFalseRuntimeClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| C# runner tests | PASS |", "Evidence should separate C# runner coverage.");
        RequireContains(evidence, "| MCP scene/node proof | UNAVAILABLE |", "Evidence should carry forward MCP unavailability honestly.");
        RequireContains(evidence, "| Resource catalog/key proof | PASS |", "Evidence should separate catalog/key proof.");
        RequireContains(evidence, "| Adapter-level runtime proof | PASS |", "Evidence should separate adapter runtime proof.");
        RequireContains(evidence, "| Godot editor manual play | NOT RUN |", "Evidence should mark editor play as not run.");
        RequireContains(evidence, "| Godot headless | NOT RUN |", "Evidence should mark headless as not run.");
        RequireContains(evidence, "| GdUnit | NOT RUN |", "Evidence should mark GdUnit as not run.");
        RequireContains(evidence, "| Live UI rendering | NOT RUN |", "Evidence should mark live rendering as not run.");
        RequireContains(evidence, "| Screenshot | NOT RUN |", "Evidence should mark screenshot as not run.");
        RequireContains(evidence, "| Export | NOT RUN |", "Evidence should mark export as not run.");
        RequireContains(evidence, "| Full S4-07 live runtime chain | NOT RUN |", "Evidence should not claim S4-07 completion.");

        RejectFalsePass(evidence, "MCP scene/node proof");
        RejectFalsePass(evidence, "Godot editor manual play");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Live UI rendering");
        RejectFalsePass(evidence, "Screenshot");
        RejectFalsePass(evidence, "Export");
        RejectFalsePass(evidence, "Full S4-07 live runtime chain");
    }

    public static void EvidenceAndEpicDocumentS407HandoffAndFairyGuiDeferral()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "S4-07 handoff", "Evidence should include an explicit S4-07 handoff section.");
        RequireContains(evidence, "`Autoload -> ProjectDefault -> Luban Config -> Resource -> Scene -> Loading UI -> MainMenu`", "Evidence should list the full S4-07 chain.");
        RequireContains(evidence, "real Godot runtime evidence", "Evidence should tell S4-07 what proof is still required.");
        RequireContains(evidence, "FairyGUI/UIForm remains S4-09 or later", "Evidence should defer FairyGUI/UIForm.");
        RequireContains(epic, "S4-09 owns the FairyGUI feasibility spike", "Epic should not hide FairyGUI as an S4-06 dependency.");
        RequireEpicStoryFourStatusIsActiveOrComplete(epic);
        RequireContains(story, "S4-07 handoff is explicit", "Story should retain S4-07 acceptance coverage.");
        RequireContains(story, "FairyGUI/UIForm as S4-09 or later", "Story should retain FairyGUI deferral coverage.");
    }

    public static void EvidenceRecordsVerificationCommandsForStoryFour()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal -clp:ErrorsOnly /m:1 /nodeReuse:false", "Evidence should record root build command.");
        RequireContains(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal -clp:ErrorsOnly /m:1 /nodeReuse:false", "Evidence should record test build command.");
        RequireContains(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build", "Evidence should record C# runner command.");
        RequireContains(evidence, "dotnet run --project src/GameFrameworkManager.Cli/GameFrameworkManager.Cli.csproj --no-build -- . core-validate", "Evidence should record core-validate command.");
        RequireContains(evidence, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/story-004-default-flow-loading-ui-evidence-and-s4-07-handoff.md story", "Evidence should record Story schema command.");
        RequireContains(evidence, "python3 .ccgs-core/hooks/verify-schema.py ccgs-data/production/epics/sprint-4-default-godot-loading-ui-adapter/EPIC.md epic", "Evidence should record Epic schema command.");
        RequireContains(evidence, "git diff --check", "Evidence should record whitespace command.");
        RequireContains(story, "tests/integration/tools/LoadingUiAdapterEvidenceTests.cs", "Story should cite the automated evidence test.");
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

    private static void RequireEpicStoryFourStatusIsActiveOrComplete(string epic)
    {
        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-default-flow-loading-ui-evidence-and-s4-07-handoff.md", StringComparison.Ordinal));

        TestAssert.True(row is not null, "Epic should include the Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete, not Todo or missing: " + row);
    }
}
