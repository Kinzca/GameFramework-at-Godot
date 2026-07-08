namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for resource-key or local resource-path validation.
/// </summary>
public sealed record ResourceCatalogValueValidationResult
{
    private ResourceCatalogValueValidationResult(string? normalizedValue, IReadOnlyList<ResourceCatalogValidationDiagnostic> diagnostics)
    {
        NormalizedValue = normalizedValue;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets whether validation passed without diagnostics.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets the normalized value when validation succeeds.</summary>
    public string? NormalizedValue { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<ResourceCatalogValidationDiagnostic> Diagnostics { get; }

    /// <summary>Gets the first diagnostic when validation fails.</summary>
    public ResourceCatalogValidationDiagnostic? FirstDiagnostic => Diagnostics.Count == 0 ? null : Diagnostics[0];

    /// <summary>Creates a successful validation result.</summary>
    public static ResourceCatalogValueValidationResult Success(string normalizedValue)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(normalizedValue);
        return new ResourceCatalogValueValidationResult(normalizedValue.Trim(), Array.Empty<ResourceCatalogValidationDiagnostic>());
    }

    /// <summary>Creates a failed validation result.</summary>
    public static ResourceCatalogValueValidationResult Failure(ResourceCatalogValidationDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new ResourceCatalogValueValidationResult(null, Array.AsReadOnly([diagnostic]));
    }
}
