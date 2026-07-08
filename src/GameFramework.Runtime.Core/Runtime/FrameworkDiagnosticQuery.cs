namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Filters recent structured diagnostics returned by the diagnostics service.
/// </summary>
public sealed record FrameworkDiagnosticQuery
{
    /// <summary>Creates a query for all recent diagnostics.</summary>
    public FrameworkDiagnosticQuery()
        : this(limit: null, minimumSeverity: null, blockingOnly: false)
    {
    }

    /// <summary>Creates a recent diagnostics query.</summary>
    public FrameworkDiagnosticQuery(
        int? limit = null,
        FrameworkDiagnosticSeverity? minimumSeverity = null,
        bool blockingOnly = false)
    {
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "Diagnostic query limit must be positive.");
        }

        Limit = limit;
        MinimumSeverity = minimumSeverity;
        BlockingOnly = blockingOnly;
    }

    /// <summary>Gets the maximum number of records to return after filtering.</summary>
    public int? Limit { get; init; }

    /// <summary>Gets the minimum severity to include, when provided.</summary>
    public FrameworkDiagnosticSeverity? MinimumSeverity { get; init; }

    /// <summary>Gets whether only boot-blocking records should be returned.</summary>
    public bool BlockingOnly { get; init; }
}
