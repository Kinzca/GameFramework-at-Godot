namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Result produced by one diagnostic reporter during health capture.
/// </summary>
public sealed record HealthCheckResult
{
    /// <summary>Creates a reporter health result.</summary>
    public HealthCheckResult(
        string reporterId,
        string systemId,
        HealthStatus status,
        string summary,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reporterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        ArgumentNullException.ThrowIfNull(summary);

        ReporterId = reporterId;
        SystemId = systemId;
        Status = status;
        Summary = summary;
        Diagnostics = CopyDiagnostics(diagnostics);
    }

    /// <summary>Gets the stable reporter id.</summary>
    public string ReporterId { get; init; }

    /// <summary>Gets the owning systems-index id.</summary>
    public string SystemId { get; init; }

    /// <summary>Gets the reporter readiness status.</summary>
    public HealthStatus Status { get; init; }

    /// <summary>Gets the human-readable reporter summary.</summary>
    public string Summary { get; init; }

    /// <summary>Gets reporter-owned diagnostics that explain the result.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; init; }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CopyDiagnostics(
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics)
    {
        if (diagnostics is null || diagnostics.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        if (diagnostics.Any(record => record is null))
        {
            throw new ArgumentException("Health check diagnostics cannot contain null records.", nameof(diagnostics));
        }

        return Array.AsReadOnly(diagnostics.ToArray());
    }
}
