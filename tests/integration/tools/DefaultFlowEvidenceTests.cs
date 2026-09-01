using System.Diagnostics;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class DefaultFlowEvidenceTests
{
    private const string EvidenceReason = "sprint-3-usability-performance";

    public static void EvidenceDocumentsDeveloperWorkflowAndCoverageBoundaries()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Sprint 3 Usability And Performance Evidence");
        RequireEvidence(evidence, "Developer workflow");
        RequireEvidence(evidence, "DefaultFlowEvidenceTests.cs");
        RequireEvidence(evidence, "DefaultFlowEndToEndSmokeTests.cs");
        RequireEvidence(evidence, "sprint-3-default-flow-smoke.md");
        RequireEvidence(evidence, "| C# runner | PASS |");
        RequireEvidence(evidence, "| Test project build | PASS |");
        RequireEvidence(evidence, "| Root Godot C# project build | PASS |");
        RequireEvidence(evidence, "| GameFramework panel | NOT RUN |");
        RequireEvidence(evidence, "| Godot editor manual walkthrough | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Godot profiler | NOT RUN |");
        RequireEvidence(evidence, "| Custom monitor | NOT RUN |");
        RequireEvidence(evidence, "| Export | NOT RUN |");
        RequireEvidence(evidence, "| CI | NOT RUN |");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
    }

    public static void SourceLevelProbeCapturesStartupTimingAndDiagnostics()
    {
        var probe = CaptureDefaultFlowProbe();

        TestAssert.Equal(FrameworkBootState.Booted, probe.BootState);
        AssertSequence(probe.Phases, "Boot", "Config", "Scene", "EnterMain");
        TestAssert.True(probe.ElapsedTicks > 0, "Source-level startup probe should capture non-zero elapsed ticks.");
        TestAssert.True(probe.ElapsedMilliseconds >= 0, "Elapsed milliseconds should be captured as a stable value type.");
        TestAssert.Equal(2, probe.DiagnosticRecordCount);
        TestAssert.True(
            probe.HighestSeverity is not null && probe.HighestSeverity <= FrameworkDiagnosticSeverity.Warning,
            $"Successful source-level probe should only emit non-error diagnostics, got {probe.HighestSeverity}.");
        AssertDiagnosticSummary(probe, "gf.services.missing_optional", nameof(ISceneService), nameof(ISceneTransitionAdapter));
        AssertDiagnosticSummary(probe, "gf.boot.booted", "", "");
        TestAssert.True(!probe.HasBlockingDiagnostics, "Default startup usability probe should not produce blocking diagnostics.");
        TestAssert.True(!probe.TransitionClaimed, "Source-level usability probe must not claim a real Godot SceneTree transition.");
    }

    public static void EvidenceRecordsPerformanceAndDiagnosticsWithoutProfilerClaims()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Performance baseline");
        RequireEvidence(evidence, "Measurement method: pure C# Stopwatch source-level probe");
        RequireEvidence(evidence, "Startup duration value: UNAVAILABLE AS DURABLE EVIDENCE");
        RequireEvidence(evidence, "DefaultFlowEvidenceTests.SourceLevelProbeCapturesStartupTimingAndDiagnostics");
        RequireEvidence(evidence, "not full Godot runtime frame performance");
        RequireEvidence(evidence, "Diagnostics summary");
        RequireEvidence(evidence, "Diagnostic records: 2");
        RequireEvidence(evidence, "Highest severity: Warning or lower");
        RequireEvidence(evidence, "Important startup warnings/errors: current probe contains non-blocking diagnostics only");
        RequireEvidence(evidence, "| `gf.services.missing_optional` | Warning | false | GF-SERVICES / `ISceneService` / `ISceneTransitionAdapter` |");
        RequireEvidence(evidence, "ISceneTransitionAdapter");
        RequireEvidence(evidence, "| `gf.boot.booted` | Info | false | GF-BOOT / `boot_state=Booted` |");
        RequireEvidence(evidence, "Framework bootstrap completed");
        RequireEvidence(evidence, "Install or ignore optional service");
        RequireEvidence(evidence, "keep the Core-only fallback when the feature is intentionally absent");
        RequireEvidence(evidence, "gf.scene.key.unknown");
    }

    public static void EvidenceDocumentsRepositoryStateAndIgnoredDataBoundary()
    {
        var evidence = ReadEvidence();

        RequireEvidence(evidence, "Repository state");
        RequireEvidence(evidence, "dirty working tree");
        RequireEvidence(evidence, "uncommitted local data");
        RequireEvidence(evidence, "ignored ccgs-data");
        RequireEvidence(evidence, "not represented as committed release artifacts");
    }

    public static void EvidenceDoesNotClaimUnrunRuntimeProfilerExportOrCiCoverage()
    {
        var evidence = ReadEvidence();

        RejectFalsePass(evidence, "GameFramework panel");
        RejectFalsePass(evidence, "Godot editor manual walkthrough");
        RejectFalsePass(evidence, "Godot headless");
        RejectFalsePass(evidence, "GdUnit");
        RejectFalsePass(evidence, "Godot profiler");
        RejectFalsePass(evidence, "Custom monitor");
        RejectFalsePass(evidence, "Export");
        RejectFalsePass(evidence, "CI");
        RequireEvidence(evidence, "No Godot profiler, custom monitor, export, or CI coverage is claimed in this Story.");
    }

    private static DefaultFlowEvidenceProbe CaptureDefaultFlowProbe()
    {
        FrameworkExtensionRegistrationResult? registration = null;
        var context = new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
        DefaultFlowProcedureRegistrar.EnsureStartupStateService(context.Services);
        var root = new FrameworkRootRuntime(
            context,
            settingsService: null,
            configureStartupProcedures: procedureService =>
            {
                var result = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
                registration = result;
                return result;
            },
            configService: CreateGeneratedConfigService(),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog()),
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()));

        var stopwatch = Stopwatch.StartNew();
        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var phases = new List<string> { "Boot" };

        TestAssert.True(registration is not null && registration.Succeeded, registration?.Message ?? "Default flow registration did not run.");

        var configResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        phases.Add("Config");
        AssertTransition(configResult, DefaultFlowProcedureIds.Bootstrap, DefaultFlowProcedureIds.ConfigSettings);

        var state = root.GetService<IDefaultStartupSettingsState>();
        TestAssert.True(state.Current is not null, "Config phase should record startup settings before scene request.");
        var startup = state.Current!;
        var loadingResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.Loading, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        phases.Add("Scene");
        AssertTransition(loadingResult, DefaultFlowProcedureIds.ConfigSettings, DefaultFlowProcedureIds.Loading);

        var sceneResult = ProcedureSceneRequestBoundary
            .RequestSceneAsync(root.Context, startup.MainSceneKey, DefaultFlowProcedureIds.Loading, EvidenceReason, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(sceneResult.Succeeded, sceneResult.Message);
        TestAssert.Equal(SceneRequestStatus.Resolved, sceneResult.Status);

        var enterMainResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.EnterMain, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        phases.Add("EnterMain");
        AssertTransition(enterMainResult, DefaultFlowProcedureIds.Loading, DefaultFlowProcedureIds.EnterMain);
        stopwatch.Stop();

        var records = diagnostics.Recent();
        var highestSeverity = records.Count == 0
            ? (FrameworkDiagnosticSeverity?)null
            : records.OrderByDescending(record => record.Severity).First().Severity;

        return new DefaultFlowEvidenceProbe(
            root.BootState,
            phases,
            stopwatch.ElapsedTicks,
            stopwatch.ElapsedMilliseconds,
            records.Count,
            highestSeverity,
            records.Select(CreateDiagnosticSummary).ToArray(),
            records.Any(record => record.BlocksBoot),
            sceneResult.TransitionClaimed);
    }

    private static string CreateDiagnosticSummary(FrameworkDiagnosticRecord record)
    {
        record.Context.TryGetValue("service_type", out var serviceType);
        record.Context.TryGetValue("dependency_type", out var dependencyType);
        return $"{record.Code}|{SimplifyTypeName(serviceType)}|{SimplifyTypeName(dependencyType)}";
    }

    private static ConfigService CreateGeneratedConfigService()
    {
        return new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot())));
    }

    private static string SimplifyTypeName(string? typeName)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return "";
        }

        var lastDot = typeName.LastIndexOf('.');
        return lastDot < 0 ? typeName : typeName[(lastDot + 1)..];
    }

    private static string ReadEvidence()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-3-usability-performance.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 3 usability/performance evidence should exist.");
        return File.ReadAllText(evidencePath);
    }

    private static void AssertTransition(
        ProcedureTransitionResult result,
        string fromProcedureId,
        string toProcedureId)
    {
        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(fromProcedureId, result.FromProcedureId);
        TestAssert.Equal(toProcedureId, result.ToProcedureId);
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private static void AssertDiagnosticSummary(
        DefaultFlowEvidenceProbe probe,
        string code,
        string serviceType,
        string dependencyType)
    {
        var expected = $"{code}|{serviceType}|{dependencyType}";
        TestAssert.True(
            probe.DiagnosticSummaries.Contains(expected, StringComparer.Ordinal),
            $"Expected diagnostic summary {expected}. Actual: {string.Join(", ", probe.DiagnosticSummaries)}");
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should include: {expected}");
    }

    private static void RejectFalsePass(string evidence, string label)
    {
        TestAssert.True(!evidence.Contains($"| {label} | PASS |", StringComparison.Ordinal), $"Evidence must not claim unrun coverage passed: {label}");
    }

    private sealed record DefaultFlowEvidenceProbe(
        FrameworkBootState BootState,
        IReadOnlyList<string> Phases,
        long ElapsedTicks,
        long ElapsedMilliseconds,
        int DiagnosticRecordCount,
        FrameworkDiagnosticSeverity? HighestSeverity,
        IReadOnlyList<string> DiagnosticSummaries,
        bool HasBlockingDiagnostics,
        bool TransitionClaimed);
}
