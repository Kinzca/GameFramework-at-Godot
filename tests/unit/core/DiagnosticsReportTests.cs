using GameFrameworkAtGodot.Core;

internal static class DiagnosticsReportTests
{
    public static void DiagnosticsServiceLifecycleImportsBootstrapRecordsAndKeepsCompatibility()
    {
        var timestamp = new DateTimeOffset(2026, 6, 25, 10, 0, 0, TimeSpan.Zero);
        var bootstrap = new BufferedFrameworkDiagnostics(8, () => timestamp);
        var blocking = CreateRecord(
            "gf.boot.bootstrap_blocked",
            FrameworkDiagnosticSeverity.Critical,
            blocksBoot: true,
            context: new Dictionary<string, string>
            {
                ["service"] = "GameFrameworkRoot"
            });
        var registry = new ServiceRegistry();
        var service = new DiagnosticsService(8, () => timestamp.AddMinutes(1), bootstrap);

        bootstrap.Info("gf.boot.bootstrap_info", "bootstrap info");
        bootstrap.Warn("gf.services.bootstrap_warning", "bootstrap warning");
        bootstrap.Error("gf.log.bootstrap_error", "bootstrap error");
        bootstrap.Emit(blocking);

        registry.Register<IDiagnosticsService>(
            service,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));
        registry.InitializeAsync(new FrameworkContext(registry, service)).GetAwaiter().GetResult();
        service.Info("gf.log.compatibility_info", "compatibility info");

        var descriptor = registry.Descriptors.Single(descriptor => descriptor.ServiceType == typeof(IDiagnosticsService));
        var records = service.Recent();
        var importedBlocking = records.Single(record => record.Code == blocking.Code);

        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(5, records.Count);
        TestAssert.True(
            records.Any(record => record.Code == "gf.log.bootstrap_error" && record.Severity == FrameworkDiagnosticSeverity.Error),
            "Imported bootstrap diagnostics should preserve error records.");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Critical, importedBlocking.Severity);
        TestAssert.Equal("GF-BOOT", importedBlocking.SystemId);
        TestAssert.Equal("GameFrameworkRoot", importedBlocking.Context["service"]);
        TestAssert.True(importedBlocking.BlocksBoot, "Imported blocking diagnostics must preserve BlocksBoot.");
        TestAssert.True(
            records.Any(record => record.Code == "gf.log.compatibility_info" && record.Severity == FrameworkDiagnosticSeverity.Info),
            "IFrameworkDiagnostics compatibility calls should write structured records.");
    }

    public static void DiagnosticsServiceImportsBootstrapRecordsFromFrameworkContext()
    {
        var timestamp = new DateTimeOffset(2026, 6, 25, 10, 30, 0, TimeSpan.Zero);
        var bootstrap = new BufferedFrameworkDiagnostics(8, () => timestamp);
        var registry = new ServiceRegistry();
        var service = new DiagnosticsService(8, () => timestamp.AddMinutes(1));
        var blocking = CreateRecord(
            "gf.boot.context_blocked",
            FrameworkDiagnosticSeverity.Critical,
            blocksBoot: true,
            context: new Dictionary<string, string>
            {
                ["service"] = "GameFrameworkRoot"
            });

        bootstrap.Info("gf.boot.context_info", "context info");
        bootstrap.Warn("gf.services.context_warning", "context warning");
        bootstrap.Error("gf.log.context_error", "context error");
        bootstrap.Emit(blocking);

        registry.Register<IDiagnosticsService>(
            service,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));
        registry.InitializeAsync(new FrameworkContext(registry, bootstrap)).GetAwaiter().GetResult();

        var records = service.Recent();
        var importedBlocking = records.Single(record => record.Code == blocking.Code);

        TestAssert.Equal(4, records.Count);
        TestAssert.True(
            records.Any(record => record.Code == "gf.boot.context_info" && record.Severity == FrameworkDiagnosticSeverity.Info),
            "Context bootstrap import should preserve info records.");
        TestAssert.True(
            records.Any(record => record.Code == "gf.services.context_warning" && record.Severity == FrameworkDiagnosticSeverity.Warning),
            "Context bootstrap import should preserve warning records.");
        TestAssert.True(
            records.Any(record => record.Code == "gf.log.context_error" && record.Severity == FrameworkDiagnosticSeverity.Error),
            "Context bootstrap import should preserve error records.");
        TestAssert.Equal("GameFrameworkRoot", importedBlocking.Context["service"]);
        TestAssert.True(importedBlocking.BlocksBoot, "Context bootstrap import should preserve BlocksBoot.");
    }

    public static void DiagnosticsServiceKeepsRecentRecordsBoundedAndQueryable()
    {
        var service = new DiagnosticsService(2);

        service.Emit(CreateRecord("gf.log.first", FrameworkDiagnosticSeverity.Info));
        service.Emit(CreateRecord("gf.log.second", FrameworkDiagnosticSeverity.Warning));
        service.Emit(CreateRecord("gf.log.third", FrameworkDiagnosticSeverity.Error, blocksBoot: true));

        var records = service.Recent();
        var warningOrHigher = service.Recent(new FrameworkDiagnosticQuery(minimumSeverity: FrameworkDiagnosticSeverity.Warning));
        var blocking = service.Recent(new FrameworkDiagnosticQuery(blockingOnly: true));
        var last = service.Recent(new FrameworkDiagnosticQuery(limit: 1));

        TestAssert.Equal(2, records.Count);
        TestAssert.True(!records.Any(record => record.Code == "gf.log.first"), "DiagnosticsService should drop oldest records at capacity.");
        TestAssert.Equal("gf.log.second", records[0].Code);
        TestAssert.Equal("gf.log.third", records[1].Code);
        TestAssert.Equal(2, warningOrHigher.Count);
        TestAssert.Equal(1, blocking.Count);
        TestAssert.Equal("gf.log.third", blocking[0].Code);
        TestAssert.Equal("gf.log.third", last.Single().Code);
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new DiagnosticsService(capacity: 0));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new FrameworkDiagnosticQuery(limit: 0));
    }

    public static void HealthReportCapturesReporterResultsBlockingDiagnosticsAndDeterministicTime()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 6, 25, 11, 0, 0, TimeSpan.Zero);
        var service = new DiagnosticsService(8, () => capturedAtUtc);

        service.InitializeAsync(new FrameworkContext(new ServiceRegistry(), service), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        service.RegisterReporter(new StaticReporter("core", "GF-BOOT", HealthStatus.Healthy, "Core boot is ready."));
        service.RegisterReporter(new StaticReporter("services", "GF-SERVICES", HealthStatus.Degraded, "Optional service is absent."));
        service.RegisterReporter(new StaticReporter(
            "log",
            "GF-LOG",
            HealthStatus.Failed,
            "Reporter found a failure.",
            [CreateRecord("gf.log.reporter_blocking", FrameworkDiagnosticSeverity.Error, blocksBoot: true)]));
        service.Emit(CreateRecord("gf.boot.blocking_health", FrameworkDiagnosticSeverity.Critical, blocksBoot: true));

        var report = service.GetHealthReport(new HealthReportOptions(capturedAtUtc));

        TestAssert.Equal(HealthStatus.Failed, report.Status);
        TestAssert.Equal(capturedAtUtc, report.CapturedAtUtc);
        TestAssert.Equal(3, report.Results.Count);
        TestAssert.Equal("core", report.Results[0].ReporterId);
        TestAssert.Equal("services", report.Results[1].ReporterId);
        TestAssert.Equal("log", report.Results[2].ReporterId);
        TestAssert.Equal(2, report.BlockingDiagnostics.Count);
        TestAssert.Equal("gf.boot.blocking_health", report.BlockingDiagnostics[0].Code);
        TestAssert.Equal("gf.log.reporter_blocking", report.BlockingDiagnostics[1].Code);
        TestAssert.Throws<InvalidOperationException>(() =>
            service.RegisterReporter(new StaticReporter("log", "GF-LOG", HealthStatus.Healthy, "duplicate")));
    }

    public static void HealthReportRemainsPlainDataWithNoReportersAndAfterShutdown()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 6, 25, 12, 0, 0, TimeSpan.Zero);
        var service = new DiagnosticsService(8, () => capturedAtUtc);

        var beforeInitialization = service.GetHealthReport();
        service.InitializeAsync(new FrameworkContext(new ServiceRegistry(), service), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        service.Warn("gf.log.non_blocking_warning", "warning");
        var degraded = service.GetHealthReport();
        service.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        var afterShutdown = service.GetHealthReport(new HealthReportOptions(capturedAtUtc.AddMinutes(1)));

        TestAssert.Equal(HealthStatus.Unknown, beforeInitialization.Status);
        TestAssert.Equal(HealthStatus.Degraded, degraded.Status);
        TestAssert.Equal(0, degraded.BlockingDiagnostics.Count);
        TestAssert.Equal(HealthStatus.Degraded, afterShutdown.Status);
        TestAssert.Equal(capturedAtUtc.AddMinutes(1), afterShutdown.CapturedAtUtc);
    }

    private static FrameworkDiagnosticRecord CreateRecord(
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot = false,
        IReadOnlyDictionary<string, string>? context = null)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            FrameworkDiagnosticRecord.InferSystemId(code),
            code,
            code,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect",
                    "Inspect diagnostic health report data.",
                    command: null,
                    documentPath: null)
            ],
            context,
            ["ADR-0016"],
            ["TR-systems-index-017"],
            DateTimeOffset.UnixEpoch,
            blocksBoot,
            FrameworkDiagnosticAudience.Developer);
    }

    private sealed class StaticReporter : IDiagnosticReporter
    {
        private readonly HealthStatus _status;
        private readonly string _summary;
        private readonly IReadOnlyList<FrameworkDiagnosticRecord>? _diagnostics;

        public StaticReporter(
            string reporterId,
            string systemId,
            HealthStatus status,
            string summary,
            IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
        {
            ReporterId = reporterId;
            SystemId = systemId;
            _status = status;
            _summary = summary;
            _diagnostics = diagnostics;
        }

        public string ReporterId { get; }

        public string SystemId { get; }

        public HealthCheckResult CheckHealth(HealthCheckContext context)
        {
            return new HealthCheckResult(ReporterId, SystemId, _status, _summary, _diagnostics);
        }
    }
}
