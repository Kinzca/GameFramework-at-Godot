using GameFrameworkAtGodot.Core;

internal static class S4FixHeadlessRuntimeBootSmokeTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-fix-headless-runtime-boot.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/story-003-headless-core-boot-and-default-flow-runtime-smoke.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-fix-godot-csharp-autoload-loader-headless-runtime-boot-repair/EPIC.md";
    private const string ProbeRelativePath = "tests/integration/godot/s4_fix_headless_runtime_probe.gd";

    public static void RuntimeProbeSnapshotSerializesPlainValuesForHeadlessLogs()
    {
        var snapshot = new FrameworkRuntimeProbeSnapshot(
            RootInstantiated: true,
            BootState: FrameworkBootState.Booted.ToString(),
            ServiceDescriptorCount: 14,
            RequiredCoreServiceDescriptorCount: 9,
            ProjectDefaultServiceDescriptorCount: 1,
            ProcedureServiceAvailable: true,
            CurrentProcedureId: "default.bootstrap",
            ProjectDefaultProcedureCount: 4,
            ConfigServiceAvailable: true,
            ConfigLoaded: true,
            ResourceServiceAvailable: true,
            UiServiceAvailable: true,
            RecentDiagnosticCodes: "gf.default_flow.uiform.route_selected,gf.default_flow.uiform.route_completed",
            RecentDiagnosticStages: "selected,completed",
            RecentDiagnosticRoutes: "fairygui-uiform",
            RecentDiagnosticVisualPaths: "Loading -> Home");

        var line = snapshot.ToEvidenceLine();

        RequireContains(line, "root_instantiated=true", "Probe line should include root instantiation.");
        RequireContains(line, "boot_state=Booted", "Probe line should include boot state.");
        RequireContains(line, "current_procedure_id=default.bootstrap", "Probe line should include current procedure id.");
        RequireContains(line, "project_default_procedure_count=4", "Probe line should include Project Default procedure count.");
        RequireContains(line, "config_loaded=true", "Probe line should include config loaded state.");
        RequireContains(line, "recent_diagnostic_codes=gf.default_flow.uiform.route_selected,gf.default_flow.uiform.route_completed", "Probe line should include recent diagnostic codes.");
        RequireContains(line, "recent_diagnostic_routes=fairygui-uiform", "Probe line should include recent diagnostic route ids.");
        RequireContains(line, "recent_diagnostic_visual_paths=Loading -> Home", "Probe line should include recent diagnostic visual paths.");
        AssertPlainProbeLine(line);
    }

    public static void GameFrameworkRootExposesSanitizedProbeWithoutDefaultDependency()
    {
        var rootSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs");
        var snapshotSource = ReadRepositoryFile("src/GameFramework.Runtime.Core/Runtime/FrameworkRuntimeProbeSnapshot.cs");

        RequireContains(rootSource, "CaptureRuntimeProbeSnapshot()", "GameFrameworkRoot should expose a plain runtime probe snapshot.");
        RequireContains(rootSource, "CaptureRuntimeProbeLine()", "GameFrameworkRoot should expose a deterministic probe line for Godot headless scripts.");
        RequireContains(rootSource, "FrameworkRuntimeProbeSnapshot", "GameFrameworkRoot should return the approved plain snapshot model.");
        RequireContains(snapshotSource, "public sealed record FrameworkRuntimeProbeSnapshot", "The probe snapshot should be a sealed plain-value record.");
        RequireContains(snapshotSource, "ToEvidenceLine()", "The snapshot should serialize deterministic evidence output.");

        foreach (var source in new[] { rootSource, snapshotSource })
        {
            TestAssert.True(!source.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core probe must not import Project Default implementation namespace.");
            TestAssert.True(!source.Contains("Godot.Node", StringComparison.Ordinal), "Probe payload must not expose Godot Node objects.");
            TestAssert.True(!source.Contains("Godot.Resource", StringComparison.Ordinal), "Probe payload must not expose Godot Resource objects.");
            TestAssert.True(!source.Contains("/Users/", StringComparison.Ordinal), "Probe code must not include machine-local paths.");
        }
    }

    public static void ProbeScriptCallsPlainSnapshotAndAvoidsServiceInternals()
    {
        var probe = ReadRepositoryFile(ProbeRelativePath);

        RequireContains(probe, "CaptureRuntimeProbeLine", "Godot probe should call the plain C# snapshot line.");
        RequireContains(probe, "GF_PROBE:autoload_present=", "Godot probe should emit an Autoload presence line.");
        RequireContains(probe, "GF_PROBE:snapshot=", "Godot probe should emit one deterministic snapshot line.");
        TestAssert.True(!probe.Contains("GetService", StringComparison.Ordinal), "Godot probe should not call C# generic service APIs.");
        TestAssert.True(!probe.Contains("ResourceLoader", StringComparison.Ordinal), "Godot probe should not load resources directly.");
        TestAssert.True(!probe.Contains("change_scene", StringComparison.OrdinalIgnoreCase), "Godot probe should not bypass ISceneService.");
    }

    public static void EvidenceRecordsPostRepairHeadlessCoreBootPass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "S4-FIX-01 Headless Runtime Boot Evidence", "Evidence should declare the Story 003 scope.");
        RequireContains(evidence, "Current verdict: `HEADLESS CORE BOOT PASS / DEFAULT FLOW LIVE PROBE STOPS AT PROJECTDEFAULT BOOTSTRAP`", "Evidence should state the current mixed runtime verdict.");
        RequireContains(evidence, "/Users/chengyibo/Downloads/Godot_mono_4.7.app/Contents/MacOS/Godot --version", "Evidence should record the selected Godot .NET runner version command.");
        RequireContains(evidence, "4.7.stable.mono.official.5b4e0cb0f", "Evidence should record the observed Godot version.");
        RequireContains(evidence, "`No loader found for resource: res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs` signature absent", "Evidence should confirm the previous loader signature is absent.");
        RequireContains(evidence, "GF_PROBE:autoload_present=true", "Evidence should record live Autoload presence.");
        RequireContains(evidence, "GF_PROBE:snapshot=root_instantiated=true;boot_state=Booted", "Evidence should record the live Core boot snapshot.");
        RequireContains(evidence, "current_procedure_id=default.bootstrap", "Evidence should record the live Project Default bootstrap procedure.");
        RequireContains(evidence, "config_loaded=true", "Evidence should record live config service loaded state.");
        RequireContains(evidence, "resource_service_available=true", "Evidence should record live resource service availability.");
        RequireContains(evidence, "ui_service_available=true", "Evidence should record live UI service availability.");
    }

    public static void EvidenceSeparatesDefaultChainMainMenuAndVisualClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| `GameFrameworkRoot` instantiated in live Godot runtime | PASS |", "Evidence should mark live root instantiation as PASS.");
        RequireContains(evidence, "| Core boot reached `FrameworkBootState.Booted` in live Godot runtime | PASS |", "Evidence should mark live Core boot as PASS.");
        RequireContains(evidence, "| ProjectDefault bootstrap procedure reached | PASS |", "Evidence should mark default bootstrap as reached.");
        RequireContains(evidence, "| Default flow progression beyond `default.bootstrap` | NOT RUN |", "Evidence should not claim live procedure progression beyond bootstrap.");
        RequireContains(evidence, "| Actual transition to `MainMenu.tscn` | NOT RUN |", "Evidence should not claim MainMenu transition.");
        RequireContains(evidence, "| Loading UI visual/status observation | NOT RUN |", "Evidence should not claim visual UI proof.");
        RequireContains(evidence, "| Screenshot | NOT RUN |", "Evidence should not claim screenshot proof.");
        RequireContains(evidence, "First post-loader non-passing phase: `Default flow progression beyond ProjectDefault Bootstrap`", "Evidence should identify the first post-loader boundary.");
        RejectFalsePass(evidence, "Actual transition to `MainMenu.tscn`");
        RejectFalsePass(evidence, "Loading UI visual/status observation");
        RejectFalsePass(evidence, "Screenshot");
    }

    public static void StoryAndEpicReferenceHeadlessRuntimeEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, "tests/integration/core/S4FixHeadlessRuntimeBootSmokeTests.cs", "Story should cite the required evidence test.");
        RequireContains(story, "tests/integration/godot/s4_fix_headless_runtime_probe.gd", "Story should cite the live Godot probe script.");
        RequireContains(story, "ccgs-data/production/qa/evidence/s4-fix-headless-runtime-boot.md", "Story should cite the runtime evidence file.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story test evidence status should be updated after implementation.");
        RequireContains(story, "Current implementation result: `HEADLESS_CORE_BOOT_PASS_DEFAULT_FLOW_BOOTSTRAP_REACHED`", "Story should record the current Story 003 result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-003-headless-core-boot-and-default-flow-runtime-smoke.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include the Story 003 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 003 as active or complete: " + row);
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
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), "Evidence must not claim unrun runtime coverage passed: " + label);
    }

    private static void AssertPlainProbeLine(string line)
    {
        foreach (var forbidden in new[] { "/Users/", "Godot.Node", "Godot.Resource", "FairyGUI", "SoundManager" })
        {
            TestAssert.True(!line.Contains(forbidden, StringComparison.Ordinal), "Probe line should not contain forbidden token: " + forbidden);
        }
    }
}
