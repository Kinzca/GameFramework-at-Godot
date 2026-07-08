using GameFrameworkAtGodot.Core;

internal static class CoreHealthReportTests
{
    public static void RootBootRegistersDiagnosticsServiceAndToolingCanReadHealthReport()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync().GetAwaiter().GetResult();

        var diagnosticsService = root.GetService<IDiagnosticsService>();
        var compatibility = root.GetService<IFrameworkDiagnostics>();
        diagnosticsService.RegisterReporter(new StaticReporter("root-core", "GF-BOOT", HealthStatus.Healthy, "Root core boot is ready."));
        var healthyReport = ReadHealthReportAsTooling(diagnosticsService);

        compatibility.Warn("gf.log.tooling_warning", "Compatibility facade warning.");
        var degradedReport = ReadHealthReportAsTooling(diagnosticsService);

        TestAssert.True(root.Diagnostics is IDiagnosticsService, "Root diagnostics should expose the GF-LOG service through the bootstrap facade.");
        TestAssert.True(ReferenceEquals(root.Diagnostics, diagnosticsService), "Root diagnostics and IDiagnosticsService should share the same source.");
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IDiagnosticsService));
        AssertRequiredReadyDescriptor(root.Context.Services, typeof(IFrameworkDiagnostics));
        TestAssert.Equal(HealthStatus.Degraded, healthyReport.Status);
        TestAssert.Equal(HealthStatus.Degraded, degradedReport.Status);
        TestAssert.True(
            diagnosticsService.Recent().Any(record => record.Code == "gf.boot.booted"),
            "Boot diagnostics should be readable through IDiagnosticsService.");
        TestAssert.True(
            diagnosticsService.Recent().Any(record => record.Code == "gf.log.tooling_warning"),
            "Compatibility facade diagnostics should be readable through IDiagnosticsService.");
    }

    public static void RootImportsExplicitBootstrapBufferIntoDiagnosticsService()
    {
        var bootstrap = new BufferedFrameworkDiagnostics();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, bootstrap);
        var blocking = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Critical,
            "gf.boot.explicit_bootstrap_blocked",
            "GF-BOOT",
            "Explicit bootstrap blocked",
            "Explicit bootstrap diagnostic should be imported.",
            [
                new FrameworkDiagnosticAction(
                    "Inspect bootstrap",
                    "Inspect imported bootstrap records.",
                    command: null,
                    documentPath: null)
            ],
            new Dictionary<string, string>
            {
                ["service"] = "GameFrameworkRoot"
            },
            ["ADR-0016"],
            ["TR-systems-index-017"],
            DateTimeOffset.UnixEpoch,
            blocksBoot: true,
            FrameworkDiagnosticAudience.QA);
        var root = new FrameworkRootRuntime(context);

        bootstrap.Emit(blocking);
        root.BootAsync().GetAwaiter().GetResult();

        var diagnosticsService = root.GetService<IDiagnosticsService>();
        var imported = diagnosticsService.Recent().Single(record => record.Code == blocking.Code);
        var report = diagnosticsService.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.True(ReferenceEquals(registry, root.Context.Services), "Explicit context registry should remain the runtime service registry.");
        TestAssert.True(root.Context.Diagnostics is IDiagnosticsService, "Explicit bootstrap diagnostics should be upgraded to IDiagnosticsService.");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Critical, imported.Severity);
        TestAssert.Equal("GF-BOOT", imported.SystemId);
        TestAssert.Equal("GameFrameworkRoot", imported.Context["service"]);
        TestAssert.Equal(1, imported.Actions.Count);
        TestAssert.True(imported.BlocksBoot, "Imported explicit bootstrap diagnostic should keep BlocksBoot.");
        TestAssert.Equal(HealthStatus.Failed, report.Status);
        TestAssert.Equal(blocking.Code, report.BlockingDiagnostics.Single().Code);
    }

    private static FrameworkHealthReport ReadHealthReportAsTooling(IDiagnosticsService diagnosticsService)
    {
        return diagnosticsService.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));
    }

    private static void AssertRequiredReadyDescriptor(IServiceRegistry registry, Type serviceType)
    {
        var descriptor = registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, $"{serviceType.Name} should be required for Core boot.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
    }

    private sealed class StaticReporter : IDiagnosticReporter
    {
        private readonly HealthStatus _status;
        private readonly string _summary;

        public StaticReporter(string reporterId, string systemId, HealthStatus status, string summary)
        {
            ReporterId = reporterId;
            SystemId = systemId;
            _status = status;
            _summary = summary;
        }

        public string ReporterId { get; }

        public string SystemId { get; }

        public HealthCheckResult CheckHealth(HealthCheckContext context)
        {
            return new HealthCheckResult(ReporterId, SystemId, _status, _summary, diagnostics: null);
        }
    }
}
