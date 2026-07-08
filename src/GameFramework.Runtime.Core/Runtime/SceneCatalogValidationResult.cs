namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result produced when validating scene catalog entry definitions.
/// </summary>
public sealed record SceneCatalogValidationResult
{
    /// <summary>Creates a scene catalog validation result.</summary>
    public SceneCatalogValidationResult(
        IReadOnlyList<SceneCatalogEntry> validEntries,
        IReadOnlyList<SceneKeyValidationDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(validEntries);
        ArgumentNullException.ThrowIfNull(diagnostics);

        ValidEntries = validEntries;
        Diagnostics = diagnostics;
    }

    /// <summary>Gets whether all definitions were valid.</summary>
    public bool Succeeded => Diagnostics.Count == 0;

    /// <summary>Gets immutable entries that passed validation.</summary>
    public IReadOnlyList<SceneCatalogEntry> ValidEntries { get; }

    /// <summary>Gets validation diagnostics in deterministic order.</summary>
    public IReadOnlyList<SceneKeyValidationDiagnostic> Diagnostics { get; }
}
