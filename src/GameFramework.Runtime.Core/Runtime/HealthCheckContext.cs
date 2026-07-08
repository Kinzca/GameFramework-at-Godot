namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Read-only input passed to diagnostic reporters during health capture.
/// </summary>
public sealed record HealthCheckContext
{
    /// <summary>Creates a reporter context from deterministic capture data.</summary>
    public HealthCheckContext(
        DateTimeOffset capturedAtUtc,
        IReadOnlyList<FrameworkDiagnosticRecord>? recentRecords)
    {
        CapturedAtUtc = capturedAtUtc.ToUniversalTime();
        RecentRecords = CopyRecords(recentRecords);
    }

    /// <summary>Gets the UTC time used for this health capture.</summary>
    public DateTimeOffset CapturedAtUtc { get; init; }

    /// <summary>Gets the recent diagnostics visible to reporters.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> RecentRecords { get; init; }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CopyRecords(
        IReadOnlyList<FrameworkDiagnosticRecord>? records)
    {
        if (records is null || records.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        return Array.AsReadOnly(records.ToArray());
    }
}
