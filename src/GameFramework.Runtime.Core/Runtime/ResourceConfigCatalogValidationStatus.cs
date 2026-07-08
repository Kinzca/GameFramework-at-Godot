namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for validating generated config resource keys against GF-RESOURCE catalog state.
/// </summary>
public enum ResourceConfigCatalogValidationStatus
{
    /// <summary>The generated key resolved, matched the expected resource metadata, and passed available local checks.</summary>
    Valid = 0,

    /// <summary>The generated key is empty or malformed.</summary>
    InvalidKey,

    /// <summary>The generated key is not present in the active resource catalog.</summary>
    MissingCatalogEntry,

    /// <summary>The active resource service resolved the key, but the local catalog used for file evidence did not expose a path.</summary>
    CatalogPathUnavailable,

    /// <summary>The resolved catalog entry category does not match the expected resource category.</summary>
    CategoryMismatch,

    /// <summary>The resolved catalog entry expected type does not match the expected runtime type label.</summary>
    ExpectedTypeMismatch,

    /// <summary>The catalog path was checked against the repository and the referenced local file is missing.</summary>
    MissingLocalFile
}
