namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Result returned after parsing a persisted GF-BUILD profile JSON document.
/// </summary>
public sealed class BuildProfileParseResult
{
    /// <summary>Parsed profile when the JSON root shape allowed model construction.</summary>
    public BuildProfile? Profile { get; init; }

    /// <summary>Aggregated parser and validator report.</summary>
    public BuildProfileValidationReport Report { get; init; } = BuildProfileValidationReport.FromIssues([]);

    /// <summary>True when a profile model was constructed and no blocking issue was reported.</summary>
    public bool Succeeded => Profile is not null && Report.Status != BuildProfileValidationStatus.Blocking;
}
