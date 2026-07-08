namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Summary for one stable Core validation section.
/// </summary>
public sealed class CoreValidationSectionReport
{
    /// <summary>Section represented by this summary.</summary>
    public CoreValidationSection Section { get; init; }

    /// <summary>Aggregated section status.</summary>
    public CoreValidationStatus Status { get; init; } = CoreValidationStatus.Unknown;

    /// <summary>Plain section summary text.</summary>
    public string Summary { get; init; } = "";

    /// <summary>Total finding count.</summary>
    public int FindingCount { get; init; }

    /// <summary>Error finding count.</summary>
    public int ErrorCount { get; init; }

    /// <summary>Warning finding count.</summary>
    public int WarningCount { get; init; }

    /// <summary>Informational finding count.</summary>
    public int InfoCount { get; init; }

    /// <summary>Findings owned by this section.</summary>
    public IReadOnlyList<CoreValidationFinding> Findings { get; init; } = [];

    /// <summary>Creates a section report from sanitized findings.</summary>
    public static CoreValidationSectionReport Create(
        CoreValidationSection section,
        string summary,
        IReadOnlyList<CoreValidationFinding> findings)
    {
        var errorCount = findings.Count(finding => finding.Severity == CoreValidationSeverity.Error);
        var warningCount = findings.Count(finding => finding.Severity == CoreValidationSeverity.Warning);
        var infoCount = findings.Count(finding => finding.Severity == CoreValidationSeverity.Info);
        var blocksCoreBoot = findings.Any(finding => finding.BlocksCoreBoot);

        return new CoreValidationSectionReport
        {
            Section = section,
            Summary = summary,
            Findings = findings,
            FindingCount = findings.Count,
            ErrorCount = errorCount,
            WarningCount = warningCount,
            InfoCount = infoCount,
            Status = blocksCoreBoot
                ? CoreValidationStatus.Failed
                : errorCount > 0 || warningCount > 0
                    ? CoreValidationStatus.Degraded
                    : CoreValidationStatus.Healthy
        };
    }
}
