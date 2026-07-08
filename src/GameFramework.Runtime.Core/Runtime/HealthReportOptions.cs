namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Options used when capturing a framework health report.
/// </summary>
public sealed record HealthReportOptions
{
    /// <summary>Creates health report options.</summary>
    public HealthReportOptions(DateTimeOffset? capturedAtUtc = null)
    {
        CapturedAtUtc = capturedAtUtc?.ToUniversalTime();
    }

    /// <summary>Gets an explicit UTC capture time for deterministic tests.</summary>
    public DateTimeOffset? CapturedAtUtc { get; init; }
}
