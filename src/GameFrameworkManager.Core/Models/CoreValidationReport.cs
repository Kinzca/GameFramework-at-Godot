namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain Core validation report consumed by manager CLI and editor surfaces.
/// </summary>
public sealed class CoreValidationReport
{
    /// <summary>Aggregated report status.</summary>
    public CoreValidationStatus OverallStatus { get; init; } = CoreValidationStatus.Unknown;

    /// <summary>True when no finding blocks Core bootability.</summary>
    public bool CoreBootable { get; init; }

    /// <summary>Runtime Core installed state summary.</summary>
    public CoreValidationSectionReport CoreInstalledState { get; init; } = Empty(CoreValidationSection.CoreInstalledState);

    /// <summary>Mandatory GameFrameworkRoot Autoload readiness summary.</summary>
    public CoreValidationSectionReport AutoloadReadiness { get; init; } = Empty(CoreValidationSection.AutoloadReadiness);

    /// <summary>Core bootability preflight summary.</summary>
    public CoreValidationSectionReport BootablePreflight { get; init; } = Empty(CoreValidationSection.BootablePreflight);

    /// <summary>Diagnostics and health report readiness summary.</summary>
    public CoreValidationSectionReport DiagnosticsSummary { get; init; } = Empty(CoreValidationSection.DiagnosticsSummary);

    /// <summary>Manifest validation summary.</summary>
    public CoreValidationSectionReport ManifestValidation { get; init; } = Empty(CoreValidationSection.ManifestValidation);

    /// <summary>Installability and manual source guidance summary.</summary>
    public CoreValidationSectionReport Installability { get; init; } = Empty(CoreValidationSection.Installability);

    /// <summary>Local file presence and lock drift summary.</summary>
    public CoreValidationSectionReport LocalFilePresence { get; init; } = Empty(CoreValidationSection.LocalFilePresence);

    /// <summary>Godot project and editor-facing file readiness summary.</summary>
    public CoreValidationSectionReport EditorProjectReadiness { get; init; } = Empty(CoreValidationSection.EditorProjectReadiness);

    /// <summary>Local AI tooling state summary.</summary>
    public CoreValidationSectionReport AiToolingState { get; init; } = Empty(CoreValidationSection.AiTooling);

    /// <summary>Actionable findings intended for manual follow-up.</summary>
    public IReadOnlyList<CoreValidationFinding> ManualActionItems { get; init; } = [];

    /// <summary>All findings from every report section.</summary>
    public IReadOnlyList<CoreValidationFinding> Findings { get; init; } = [];

    private static CoreValidationSectionReport Empty(CoreValidationSection section)
    {
        return CoreValidationSectionReport.Create(section, "Not evaluated.", []);
    }
}
