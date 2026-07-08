using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Formats Core validation reports for deterministic CLI and evidence output.
/// </summary>
public static class CoreValidationCliOutput
{
    /// <summary>Returns the CLI exit code for a Core validation report.</summary>
    public static int GetExitCode(CoreValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.CoreBootable ? 0 : 1;
    }

    /// <summary>Formats a human-readable validation report with stable section and finding ordering.</summary>
    public static IReadOnlyList<string> Format(CoreValidationReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var lines = new List<string>
        {
            "Core Validation Report",
            $"Overall Status: {report.OverallStatus}",
            $"Core Bootable: {FormatBool(report.CoreBootable)}",
            $"Exit Code: {GetExitCode(report)}",
            $"Findings: {report.Findings.Count} total, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Error)} error, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Warning)} warning, {report.Findings.Count(finding => finding.Severity == CoreValidationSeverity.Info)} info",
            ""
        };

        foreach (var section in Sections(report))
        {
            lines.Add($"[{SectionName(section.Section)}] Status={section.Status}; Findings={section.FindingCount}; Errors={section.ErrorCount}; Warnings={section.WarningCount}; Info={section.InfoCount}");
            lines.Add($"Summary: {section.Summary}");

            foreach (var finding in section.Findings
                         .OrderBy(finding => finding.Severity, SeverityComparer.Instance)
                         .ThenBy(finding => finding.SystemId, StringComparer.Ordinal)
                         .ThenBy(finding => finding.Id, StringComparer.Ordinal))
            {
                lines.Add($"{finding.Severity}: {finding.Id} ({finding.SystemId}) BlocksCoreBoot={FormatBool(finding.BlocksCoreBoot)}");
                lines.Add($"  Message: {finding.Message}");
                lines.Add($"  Action: {finding.Action}");
                if (finding.Context.Count > 0)
                {
                    lines.Add("  Context: " + string.Join(", ", finding.Context.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value)));
                }
            }

            lines.Add("");
        }

        lines.Add("Next Actions:");
        if (report.ManualActionItems.Count == 0)
        {
            lines.Add("- No action required.");
        }
        else
        {
            foreach (var finding in report.ManualActionItems
                         .OrderByDescending(finding => finding.BlocksCoreBoot)
                         .ThenBy(finding => finding.Severity, SeverityComparer.Instance)
                         .ThenBy(finding => finding.SystemId, StringComparer.Ordinal)
                         .ThenBy(finding => finding.Id, StringComparer.Ordinal))
            {
                lines.Add($"- {finding.Id}: {finding.Action}");
            }
        }

        lines.Add("Limits: CLI validation does not launch the Godot editor, enable plugins, run GdUnit, or prove editor panel state.");
        return lines;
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
