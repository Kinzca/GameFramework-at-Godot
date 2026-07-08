namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Aggregated GF-BUILD release evidence status.
/// </summary>
public enum BuildReleaseEvidenceStatus
{
    /// <summary>Every required evidence stage passed with no warnings.</summary>
    Passed,

    /// <summary>Evidence can continue but needs review.</summary>
    Warning,

    /// <summary>At least one stage has a blocking failure.</summary>
    Blocked,

    /// <summary>Evidence is valid only as dry-run release evidence.</summary>
    DryRun,

    /// <summary>One or more local or manual stages were not run.</summary>
    NotRun,

    /// <summary>Tooling evidence is complete enough for handoff, but publish/release remains manual or future scoped.</summary>
    ManualHandoff
}
