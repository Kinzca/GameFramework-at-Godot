namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain editor-panel presentation model derived from a Core validation report.
/// </summary>
public sealed class CoreValidationPanelReport
{
    /// <summary>Aggregated report status.</summary>
    public CoreValidationStatus OverallStatus { get; init; } = CoreValidationStatus.Unknown;

    /// <summary>True when no finding blocks Runtime Core bootability.</summary>
    public bool CoreBootable { get; init; }

    /// <summary>Equivalent CLI exit code policy for this validation state.</summary>
    public int ExitCode { get; init; }

    /// <summary>Stable summary rows shown before sections.</summary>
    public IReadOnlyList<CoreValidationPanelRow> SummaryRows { get; init; } = [];

    /// <summary>Stable section output for panel rendering.</summary>
    public IReadOnlyList<CoreValidationPanelSection> Sections { get; init; } = [];

    /// <summary>Actionable next steps in deterministic order.</summary>
    public IReadOnlyList<string> NextActions { get; init; } = [];

    /// <summary>Validation limits that prevent false editor/headless claims.</summary>
    public IReadOnlyList<string> Limits { get; init; } = [];
}
