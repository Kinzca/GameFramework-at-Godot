namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain C# health report shared by tests, CLI tooling, editor panels, and future debug surfaces.
/// </summary>
public sealed record FrameworkHealthReport
{
    /// <summary>Creates a framework health report.</summary>
    public FrameworkHealthReport(
        HealthStatus status,
        IReadOnlyList<HealthCheckResult>? results,
        IReadOnlyList<FrameworkDiagnosticRecord>? blockingDiagnostics,
        DateTimeOffset capturedAtUtc)
    {
        Status = status;
        Results = CopyResults(results);
        BlockingDiagnostics = CopyDiagnostics(blockingDiagnostics);
        CapturedAtUtc = capturedAtUtc.ToUniversalTime();
    }

    /// <summary>Gets the aggregated readiness status.</summary>
    public HealthStatus Status { get; init; }

    /// <summary>Gets reporter results in deterministic registration order.</summary>
    public IReadOnlyList<HealthCheckResult> Results { get; init; }

    /// <summary>Gets diagnostics that explicitly block boot or readiness.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> BlockingDiagnostics { get; init; }

    /// <summary>Gets the UTC capture time.</summary>
    public DateTimeOffset CapturedAtUtc { get; init; }

    private static IReadOnlyList<HealthCheckResult> CopyResults(
        IReadOnlyList<HealthCheckResult>? results)
    {
        if (results is null || results.Count == 0)
        {
            return Array.Empty<HealthCheckResult>();
        }

        if (results.Any(result => result is null))
        {
            throw new ArgumentException("Health report results cannot contain null entries.", nameof(results));
        }

        return Array.AsReadOnly(results.ToArray());
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CopyDiagnostics(
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics)
    {
        if (diagnostics is null || diagnostics.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        if (diagnostics.Any(record => record is null))
        {
            throw new ArgumentException("Health report diagnostics cannot contain null entries.", nameof(diagnostics));
        }

        return Array.AsReadOnly(diagnostics.ToArray());
    }
}
