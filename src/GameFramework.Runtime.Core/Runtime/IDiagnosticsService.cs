namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned GF-LOG service for structured diagnostics and health reports.
/// </summary>
public interface IDiagnosticsService : IFrameworkDiagnostics, IFrameworkService
{
    /// <summary>Records a fully structured diagnostic.</summary>
    void Emit(FrameworkDiagnosticRecord record);

    /// <summary>Gets recent diagnostics from the bounded in-memory sink.</summary>
    IReadOnlyList<FrameworkDiagnosticRecord> Recent(FrameworkDiagnosticQuery? query = null);

    /// <summary>Registers a deterministic health reporter.</summary>
    void RegisterReporter(IDiagnosticReporter reporter);

    /// <summary>Captures a plain framework health report.</summary>
    FrameworkHealthReport GetHealthReport(HealthReportOptions? options = null);
}
