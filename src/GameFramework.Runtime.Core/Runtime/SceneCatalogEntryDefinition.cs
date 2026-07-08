namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain candidate data used to validate scene catalog entries before constructing immutable entries.
/// </summary>
public sealed record SceneCatalogEntryDefinition
{
    /// <summary>Creates a scene catalog entry definition.</summary>
    public SceneCatalogEntryDefinition(
        string? sceneKey,
        string? path,
        string? expectedType = SceneCatalogEntry.PackedSceneExpectedType,
        string? diagnosticName = null,
        string? displayName = null)
    {
        SceneKey = sceneKey;
        Path = path;
        ExpectedType = expectedType;
        DiagnosticName = diagnosticName;
        DisplayName = displayName;
    }

    /// <summary>Gets the candidate stable scene key.</summary>
    public string? SceneKey { get; }

    /// <summary>Gets the candidate local scene resource path.</summary>
    public string? Path { get; }

    /// <summary>Gets the candidate expected type label.</summary>
    public string? ExpectedType { get; }

    /// <summary>Gets optional candidate diagnostic metadata.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets optional candidate display metadata.</summary>
    public string? DisplayName { get; }
}
