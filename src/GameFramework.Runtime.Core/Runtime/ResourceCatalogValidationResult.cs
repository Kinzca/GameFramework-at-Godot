namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for validating resource catalog entry definitions.
/// </summary>
public sealed record ResourceCatalogValidationResult
{
    /// <summary>Creates a resource catalog validation result.</summary>
    public ResourceCatalogValidationResult(
        IReadOnlyList<ResourceCatalogEntry> validEntries,
        IReadOnlyList<ResourceCatalogValidationDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(validEntries);
        ArgumentNullException.ThrowIfNull(diagnostics);

        ValidEntries = Array.AsReadOnly(validEntries.ToArray());
        Diagnostics = Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets whether validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets whether any diagnostic blocks Core boot readiness.</summary>
    public bool BlocksCoreBoot => Diagnostics.Any(diagnostic => diagnostic.BlocksBoot);

    /// <summary>Gets immutable entries that passed validation and can be used to construct a catalog.</summary>
    public IReadOnlyList<ResourceCatalogEntry> ValidEntries { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<ResourceCatalogValidationDiagnostic> Diagnostics { get; }
}
