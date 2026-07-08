namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for reloading generated configuration into a replacement snapshot.
/// </summary>
public sealed record ConfigReloadResult
{
    /// <summary>Creates a generated configuration reload result.</summary>
    public ConfigReloadResult(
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

    /// <summary>Gets whether reload produced a replacement snapshot.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the replacement snapshot metadata when reload succeeds.</summary>
    public ConfigSnapshotInfo? SnapshotInfo { get; }

    /// <summary>Gets validation output produced during reload.</summary>
    public ConfigValidationReport Report { get; }

    /// <summary>Creates a successful generated configuration reload result.</summary>
    public static ConfigReloadResult Success(ConfigSnapshotInfo snapshotInfo, ConfigValidationReport? report = null)
    {
        ArgumentNullException.ThrowIfNull(snapshotInfo);
        return new ConfigReloadResult(true, snapshotInfo, report ?? ConfigValidationReport.Success());
    }

    /// <summary>Creates a failed generated configuration reload result. Callers keep the previous valid snapshot.</summary>
    public static ConfigReloadResult Failure(ConfigValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new ConfigReloadResult(false, null, report);
    }

    private static void Validate(bool succeeded, ConfigSnapshotInfo? snapshotInfo, ConfigValidationReport report)
    {
        if (!succeeded)
        {
            if (snapshotInfo is not null)
            {
                throw new ArgumentException("Failed config reload results cannot include snapshot metadata.", nameof(snapshotInfo));
            }

            if (report.Succeeded)
            {
                throw new ArgumentException("Failed config reload results require error-level validation issues.", nameof(report));
            }

            return;
        }

        if (succeeded && snapshotInfo is null)
        {
            throw new ArgumentException("Successful config reload results require snapshot metadata.", nameof(snapshotInfo));
        }

        if (succeeded && !report.Succeeded)
        {
            throw new ArgumentException("Successful config reload results cannot include error-level validation issues.", nameof(report));
        }
    }
}
