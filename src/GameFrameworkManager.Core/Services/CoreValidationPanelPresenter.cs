using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Builds deterministic, plain editor-panel output from a Core validation report.
/// </summary>
public static class CoreValidationPanelPresenter
{
    private const string NoActionRequired = "No action required.";

    /// <summary>Creates a panel presentation model from the shared Core validation report.</summary>
    public static CoreValidationPanelReport Present(CoreValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var sections = Sections(report)
            .Select(ToPanelSection)
            .ToList();

        var nextActions = report.ManualActionItems.Count == 0
            ? new List<string> { NoActionRequired }
            : report.ManualActionItems
                .OrderByDescending(finding => finding.BlocksCoreBoot)
                .ThenBy(finding => finding.Severity, SeverityComparer.Instance)
                .ThenBy(finding => finding.SystemId, StringComparer.Ordinal)
                .ThenBy(finding => finding.Id, StringComparer.Ordinal)
                .Select(finding => $"{finding.Id}: {finding.Action}")
                .ToList();

        var exitCode = CoreValidationCliOutput.GetExitCode(report);
        return new CoreValidationPanelReport
        {
            OverallStatus = report.OverallStatus,
            CoreBootable = report.CoreBootable,
            ExitCode = exitCode,
            SummaryRows =
            [
                new CoreValidationPanelRow { Label = "Overall Status", Value = report.OverallStatus.ToString() },
                new CoreValidationPanelRow { Label = "Core Bootable", Value = FormatBool(report.CoreBootable) },
                new CoreValidationPanelRow { Label = "Exit Code Policy", Value = "0 when Runtime Core is bootable; 1 when a finding blocks Runtime Core boot." },
                new CoreValidationPanelRow { Label = "Exit Code Status", Value = exitCode.ToString() },
                new CoreValidationPanelRow { Label = "Findings", Value = $"{report.Findings.Count} total, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Error)} error, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Warning)} warning, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Info)} info" }
            ],
            Sections = sections,
            NextActions = nextActions,
            Limits =
            [
                "Panel validation consumes CoreValidationService and CoreValidationReport.",
                "Panel validation refresh does not enable plugins, mutate ProjectSettings, write local AI state, run GdUnit, or launch headless Godot.",
                "Godot editor/manual/screenshot evidence must be recorded separately as RUN or NOT RUN."
            ]
        };
    }

    private static CoreValidationPanelSection ToPanelSection(CoreValidationSectionReport section)
    {
        return new CoreValidationPanelSection
        {
            Section = section.Section,
            Name = SectionName(section.Section),
            Status = section.Status,
            Summary = section.Summary,
            FindingCount = section.FindingCount,
            ErrorCount = section.ErrorCount,
            WarningCount = section.WarningCount,
            InfoCount = section.InfoCount,
            Findings = section.Findings
                .OrderBy(finding => finding.Severity, SeverityComparer.Instance)
                .ThenByDescending(finding => finding.BlocksCoreBoot)
                .ThenBy(finding => finding.SystemId, StringComparer.Ordinal)
                .ThenBy(finding => finding.Id, StringComparer.Ordinal)
                .Select(ToPanelFinding)
                .ToList()
        };
    }

    private static CoreValidationPanelFinding ToPanelFinding(CoreValidationFinding finding)
    {
        return new CoreValidationPanelFinding
        {
            Id = finding.Id,
            SystemId = finding.SystemId,
            Severity = finding.Severity,
            BlockingLabel = finding.BlocksCoreBoot ? "BLOCKING" : "NON-BLOCKING",
            Message = finding.Message,
            Action = finding.Action
        };
    }

    private static IEnumerable<CoreValidationSectionReport> Sections(CoreValidationReport report)
    {
        yield return report.CoreInstalledState;
        yield return report.AutoloadReadiness;
        yield return report.BootablePreflight;
        yield return report.DiagnosticsSummary;
        yield return report.ManifestValidation;
        yield return report.Installability;
        yield return report.LocalFilePresence;
        yield return report.EditorProjectReadiness;
        yield return report.AiToolingState;
    }

    private static string SectionName(CoreValidationSection section)
    {
        return section switch
        {
            CoreValidationSection.CoreInstalledState => "Core Installed State",
            CoreValidationSection.AutoloadReadiness => "Autoload Readiness",
            CoreValidationSection.BootablePreflight => "Bootable Preflight",
            CoreValidationSection.DiagnosticsSummary => "Diagnostics Summary",
            CoreValidationSection.ManifestValidation => "Manifest Validation",
            CoreValidationSection.Installability => "Installability",
            CoreValidationSection.LocalFilePresence => "Local File Presence",
            CoreValidationSection.EditorProjectReadiness => "Editor Project Readiness",
            CoreValidationSection.AiTooling => "AI Tooling State",
            _ => section.ToString()
        };
    }

    private static string FormatBool(bool value)
    {
        return value ? "yes" : "no";
    }

    private sealed class SeverityComparer : IComparer<CoreValidationSeverity>
    {
        public static readonly SeverityComparer Instance = new();

        public int Compare(CoreValidationSeverity x, CoreValidationSeverity y)
        {
            return Rank(x).CompareTo(Rank(y));
        }

        private static int Rank(CoreValidationSeverity severity)
        {
            return severity switch
            {
                CoreValidationSeverity.Error => 0,
                CoreValidationSeverity.Warning => 1,
                CoreValidationSeverity.Info => 2,
                _ => 3
            };
        }
    }
}
