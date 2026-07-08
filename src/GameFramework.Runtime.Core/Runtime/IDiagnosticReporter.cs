namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Produces one health result for a diagnostics-owned framework area.
/// </summary>
public interface IDiagnosticReporter
{
    /// <summary>Gets a stable reporter id used for deterministic output.</summary>
    string ReporterId { get; }

    /// <summary>Gets the owning systems-index id.</summary>
    string SystemId { get; }

    /// <summary>Checks current health using read-only diagnostics context.</summary>
    HealthCheckResult CheckHealth(HealthCheckContext context);
}
