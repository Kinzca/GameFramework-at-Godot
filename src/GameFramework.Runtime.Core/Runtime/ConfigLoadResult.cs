namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for loading generated configuration into a snapshot.
/// </summary>
public sealed record ConfigLoadResult
{
    /// <summary>Creates a generated configuration load result.</summary>
    public ConfigLoadResult(
        bool succeeded,
        ConfigSnapshotInfo? snapshotInfo,
        ConfigValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        Validate(succeeded, snapshotInfo, report);

        Succeeded = succeeded;
        SnapshotInfo = snapshotInfo;
        Report = report;
    }

    /// <summary>Gets whether the load completed with a usable generated snapshot.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the loaded snapshot metadata when the load succeeds.</summary>
    public ConfigSnapshotInfo? SnapshotInfo { get; }

    /// <summary>Gets validation output produced during the load.</summary>
    public ConfigValidationReport Report { get; }

    /// <summary>Creates a successful generated configuration load result.</summary>
    public static ConfigLoadResult Success(ConfigSnapshotInfo snapshotInfo, ConfigValidationReport? report = null)
    {
        ArgumentNullException.ThrowIfNull(snapshotInfo);
        return new ConfigLoadResult(true, snapshotInfo, report ?? ConfigValidationReport.Success());
    }

    /// <summary>Creates a failed generated configuration load result.</summary>
    public static ConfigLoadResult Failure(ConfigValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new ConfigLoadResult(false, null, report);
    }

    private static void Validate(bool succeeded, ConfigSnapshotInfo? snapshotInfo, ConfigValidationReport report)
    {
        if (!succeeded)
        {
            if (snapshotInfo is not null)
            {
                throw new ArgumentException("Failed config load results cannot include snapshot metadata.", nameof(snapshotInfo));
            }

            if (report.Succeeded)
            {
                throw new ArgumentException("Failed config load results require error-level validation issues.", nameof(report));
            }

            return;
        }

        if (succeeded && snapshotInfo is null)
        {
            throw new ArgumentException("Successful config load results require snapshot metadata.", nameof(snapshotInfo));
        }

        if (succeeded && !report.Succeeded)
        {
            throw new ArgumentException("Successful config load results cannot include error-level validation issues.", nameof(report));
        }
    }
}
