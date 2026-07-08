namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Deterministic section prepared for the GameFramework editor validation panel.
/// </summary>
public sealed class CoreValidationPanelSection
{
    /// <summary>Stable section id.</summary>
    public CoreValidationSection Section { get; init; }

    /// <summary>Human-readable section name.</summary>
    public string Name { get; init; } = "";

    /// <summary>Aggregated section status.</summary>
    public CoreValidationStatus Status { get; init; } = CoreValidationStatus.Unknown;

    /// <summary>Sanitized section summary.</summary>
    public string Summary { get; init; } = "";

    /// <summary>Total finding count.</summary>
    public int FindingCount { get; init; }

    /// <summary>Error finding count.</summary>
    public int ErrorCount { get; init; }

    /// <summary>Warning finding count.</summary>
    public int WarningCount { get; init; }

    /// <summary>Informational finding count.</summary>
    public int InfoCount { get; init; }

    /// <summary>Findings in deterministic presentation order.</summary>
    public IReadOnlyList<CoreValidationPanelFinding> Findings { get; init; } = [];
}
