using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Captures Project Default runtime debug reports by composing the approved Core GF-DEBUG builders.
/// </summary>
public sealed class ProjectDefaultRuntimeDebugPanelReportSource
{
    private readonly IDiagnosticsService _diagnosticsService;
    private readonly IServiceRegistry _serviceRegistry;
    private readonly Func<FrameworkRuntimeProbeSnapshot?>? _runtimeProbeSnapshotFactory;

    /// <summary>Creates a report source from existing Core diagnostics and service registry state.</summary>
    public ProjectDefaultRuntimeDebugPanelReportSource(
        IDiagnosticsService diagnosticsService,
        IServiceRegistry serviceRegistry,
        Func<FrameworkRuntimeProbeSnapshot?>? runtimeProbeSnapshotFactory = null)
    {
        _diagnosticsService = diagnosticsService ?? throw new ArgumentNullException(nameof(diagnosticsService));
        _serviceRegistry = serviceRegistry ?? throw new ArgumentNullException(nameof(serviceRegistry));
        _runtimeProbeSnapshotFactory = runtimeProbeSnapshotFactory;
    }

    /// <summary>Creates a report source from a framework context after Core boot has registered diagnostics.</summary>
    public static ProjectDefaultRuntimeDebugPanelReportSource FromContext(
        IFrameworkContext context,
        Func<FrameworkRuntimeProbeSnapshot?>? runtimeProbeSnapshotFactory = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        var diagnostics = context.Diagnostics as IDiagnosticsService;
        if (diagnostics is null && context.Services.TryGet<IDiagnosticsService>(out var registeredDiagnostics))
        {
            diagnostics = registeredDiagnostics;
        }

        if (diagnostics is null)
        {
            throw new InvalidOperationException(
                "Project Default runtime debug panel requires IDiagnosticsService after Core boot.");
        }

        return new ProjectDefaultRuntimeDebugPanelReportSource(
            diagnostics,
            context.Services,
            runtimeProbeSnapshotFactory);
    }

    /// <summary>Captures a merged read-only report containing boot, health, diagnostics, services, and module sections.</summary>
    public RuntimeDebugPanelReport Capture(
        DateTimeOffset? capturedAtUtc = null,
        int recentDiagnosticLimit = RuntimeDebugDiagnosticsPanelBuilder.DefaultRecentDiagnosticLimit)
    {
        var capturedAt = (capturedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var projectDefaultSnapshot = CaptureProjectDefaultSnapshot(capturedAt);
        var healthReport = _diagnosticsService.GetHealthReport(new HealthReportOptions(capturedAt));
        var projectDefaultHealth = healthReport.Results.FirstOrDefault(result =>
            string.Equals(
                result.ReporterId,
                ProjectDefaultRuntimeDiagnosticsReporter.StableReporterId,
                StringComparison.Ordinal)) ?? MissingProjectDefaultHealth();
        var diagnosticsReport = RuntimeDebugDiagnosticsPanelBuilder.Build(
            _diagnosticsService,
            _runtimeProbeSnapshotFactory?.Invoke(),
            recentDiagnosticLimit,
            capturedAt);
        var serviceReport = RuntimeDebugServiceSectionBuilder.Build(_serviceRegistry, capturedAt);
        var sections = diagnosticsReport.Sections
            .Concat(serviceReport.Sections)
            .Append(ProjectDefaultRuntimeDebugSectionBuilder.Build(projectDefaultSnapshot, projectDefaultHealth))
            .ToArray();

        return new RuntimeDebugPanelReport(capturedAt, sections, "gf-debug.project-default");
    }

    private static HealthCheckResult MissingProjectDefaultHealth()
    {
        return new HealthCheckResult(
            ProjectDefaultRuntimeDiagnosticsReporter.StableReporterId,
            ProjectDefaultRuntimeDiagnosticsReporter.StableSystemId,
            HealthStatus.Unknown,
            "Project Default GF-LOG reporter is not registered.",
            diagnostics: null);
    }

    /// <summary>
    /// Captures the Project Default plain-value projection on demand.
    /// Calling this method does not advance procedures, sample input, or traverse the scene tree.
    /// </summary>
    public ProjectDefaultRuntimeHealthSnapshot CaptureProjectDefaultSnapshot(
        DateTimeOffset? capturedAtUtc = null)
    {
        return ProjectDefaultRuntimeDiagnosticsCapture.Capture(_serviceRegistry, capturedAtUtc);
    }
}
