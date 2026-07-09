using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class RuntimeDebugProductionObservabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/framework-production-hardening-stage-3.md";

    public static void RuntimeProfilerServiceCapturesFrameMemoryAndGcSummary()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 9, 12, 0, 0, TimeSpan.Zero);
        var diagnostics = new DiagnosticsService(16, () => capturedAtUtc);
        var registry = new ServiceRegistry();
        var profiler = new RuntimeProfilerService();

        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IRuntimeProfilerService>(
            profiler,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.InitializeAsync(new FrameworkContext(registry, diagnostics), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        profiler.RecordFrame(TimeSpan.FromMilliseconds(16));
        profiler.RecordFrame(TimeSpan.FromMilliseconds(20));
        profiler.RecordFrame(TimeSpan.Zero);

        var snapshot = profiler.GetSnapshot(capturedAtUtc);
        var health = diagnostics.GetHealthReport(new HealthReportOptions(capturedAtUtc));

        TestAssert.True(snapshot.Ready, "Runtime profiler should be ready after service initialization.");
        TestAssert.Equal(2L, snapshot.FrameCount);
        TestAssert.True(snapshot.CurrentFps > 0d, "Current FPS should be calculated from the last frame delta.");
        TestAssert.True(snapshot.AverageFps > 0d, "Average FPS should be calculated from recorded frame deltas.");
        TestAssert.Equal(16d, snapshot.MinimumFrameMilliseconds);
        TestAssert.Equal(20d, snapshot.MaximumFrameMilliseconds);
        TestAssert.True(snapshot.ManagedMemoryBytes > 0L, "Managed memory snapshot should be captured.");
        TestAssert.True(snapshot.WorkingSetBytes >= 0L, "Working set snapshot should be non-negative.");
        TestAssert.True(snapshot.Gen0Collections >= 0, "GC generation counters should be non-negative.");
        TestAssert.True(snapshot.ThreadCount >= 0, "Thread count should be non-negative.");
        TestAssert.True(
            health.Results.Any(result => result.SystemId == "GF-PROFILER" && result.Status == HealthStatus.Healthy),
            "Runtime profiler should register a health reporter.");

        registry.ShutdownAsync(diagnostics, CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void ProjectDefaultReportIncludesConsoleProfilerAndRuntimeStatusPages()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 9, 12, 10, 0, TimeSpan.Zero);
        var runtime = new FrameworkRootRuntime();

        try
        {
            runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
            runtime.GetService<IDiagnosticsService>().Warn(
                "gf.debug.stage3.warning",
                "Stage 3 console test warning.");
            runtime.TickProcessTimersAsync(TimeSpan.FromMilliseconds(16), CancellationToken.None)
                .GetAwaiter()
                .GetResult();

            var source = ProjectDefaultRuntimeDebugPanelReportSource.FromContext(runtime.Context);
            var report = source.Capture(capturedAtUtc, recentDiagnosticLimit: 16);
            var console = Section(report, RuntimeDebugPanelSectionIds.Console);
            var profiler = Section(report, RuntimeDebugPanelSectionIds.Profiler);
            var services = Section(report, RuntimeDebugPanelSectionIds.Services);
            var save = Section(report, RuntimeDebugPanelSectionIds.Save);
            var localization = Section(report, RuntimeDebugPanelSectionIds.Localization);
            var entity = Section(report, RuntimeDebugPanelSectionIds.Entity);

            TestAssert.Equal("gf-debug.project-default", report.Source);
            TestAssert.Equal(RuntimeDebugPanelStatus.Degraded, console.Status);
            TestAssert.True(
                PublicStrings(console).Any(value => value.Contains("gf.debug.stage3.warning", StringComparison.Ordinal)),
                "Console section should mirror recent diagnostics.");
            TestAssert.True(
                int.Parse(Value(Row(console, "console.summary"), "Warnings").DisplayValue) >= 1,
                "Console summary should count warning diagnostics.");
            TestAssert.Equal(RuntimeDebugPanelStatus.Visible, profiler.Status);
            TestAssert.Equal("true", Value(Row(profiler, "profiler.state"), "Ready").DisplayValue);
            TestAssert.Equal("1", Value(Row(profiler, "profiler.state"), "Frame Count").DisplayValue);
            TestAssert.True(
                Value(Row(profiler, "profiler.state"), "Current FPS").DisplayValue != "0",
                "Profiler section should expose a non-zero FPS after process tick.");
            TestAssert.Equal(RuntimeDebugPanelStatus.Visible, services.Status);
            TestAssert.Equal(RuntimeDebugPanelStatus.Visible, save.Status);
            TestAssert.Equal(RuntimeDebugPanelStatus.Visible, localization.Status);
            TestAssert.Equal(RuntimeDebugPanelStatus.Visible, entity.Status);
        }
        finally
        {
            runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public static void ReleaseGateHidesConsoleAndProfilerSections()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IRuntimeProfilerService>(
            new RuntimeProfilerService(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        diagnostics.Warn("gf.debug.stage3.release_warning", "Release gate should hide console and profiler sections.");

        var report = new ProjectDefaultRuntimeDebugPanelReportSource(diagnostics, registry)
            .Capture(DateTimeOffset.UnixEpoch);
        TestAssert.True(
            report.Sections.Any(section => section.SectionId == RuntimeDebugPanelSectionIds.Console),
            "Input report should include console before release gating.");
        TestAssert.True(
            report.Sections.Any(section => section.SectionId == RuntimeDebugPanelSectionIds.Profiler),
            "Input report should include profiler before release gating.");

        var gated = RuntimeDebugPanelReleaseGatePolicy.Apply(
            report,
            new RuntimeDebugPanelReleaseGateOptions(VersionBuildMode.Release));

        TestAssert.Equal(RuntimeDebugPanelReleaseGateStatus.ReleaseDisabled, gated.Status);
        TestAssert.Equal(1, gated.Report.Sections.Count);
        TestAssert.Equal(RuntimeDebugPanelSectionIds.Build, gated.Report.Sections.Single().SectionId);
        TestAssert.True(
            gated.Report.Sections.All(section => section.SectionId != RuntimeDebugPanelSectionIds.Console &&
                                                 section.SectionId != RuntimeDebugPanelSectionIds.Profiler),
            "Release-disabled report must not expose console or profiler sections.");
    }

    public static void StageThreeEvidenceDocumentsProductionDebugScope()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `FRAMEWORK_PRODUCTION_HARDENING_STAGE_3_READY`", "Evidence should record the Stage 3 result marker.");
        RequireContains(evidence, "`RuntimeProfilerService`", "Evidence should cite profiler service implementation.");
        RequireContains(evidence, "`RuntimeDebugPanelSectionIds.Console`", "Evidence should cite console section id.");
        RequireContains(evidence, "`RuntimeDebugPanelSectionIds.Profiler`", "Evidence should cite profiler section id.");
        RequireContains(evidence, "`RuntimeDebugPanelReleaseGatePolicy`", "Evidence should cite release gating policy.");
        RequireContains(evidence, "Godot `Performance` monitors remain deferred", "Evidence should separate native Godot profiler work.");
        RequireContains(evidence, "Manual Godot/editor verification still required", "Evidence should not overclaim visual/editor verification.");
    }

    private static RuntimeDebugPanelSection Section(RuntimeDebugPanelReport report, string sectionId)
    {
        return report.Sections.Single(section => section.SectionId == sectionId);
    }

    private static RuntimeDebugPanelRow Row(RuntimeDebugPanelSection section, string rowId)
    {
        return section.Rows.Single(row => row.RowId == rowId);
    }

    private static RuntimeDebugPanelValue Value(RuntimeDebugPanelRow row, string label)
    {
        return row.Values.Single(value => value.Label == label);
    }

    private static IEnumerable<string> PublicStrings(RuntimeDebugPanelSection section)
    {
        yield return section.SectionId;
        yield return section.Title;
        yield return section.Summary;

        foreach (var row in section.Rows)
        {
            yield return row.RowId;
            yield return row.Label;
            foreach (var value in row.Values)
            {
                yield return value.Key;
                yield return value.Label;
                yield return value.DisplayValue;
            }
        }
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), relativePath));
    }

    private static void RequireContains(string text, string expected, string message)
    {
        TestAssert.True(text.Contains(expected, StringComparison.Ordinal), message);
    }
}
