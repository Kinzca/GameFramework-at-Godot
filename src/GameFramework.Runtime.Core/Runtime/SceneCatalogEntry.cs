namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain local catalog metadata for one scene key.
/// </summary>
public sealed record SceneCatalogEntry
{
    /// <summary>Expected type label used for scene catalog entries.</summary>
    public const string PackedSceneExpectedType = "PackedScene";

    /// <summary>Creates a local scene catalog entry.</summary>
    public SceneCatalogEntry(
        string sceneKey,
        string path,
        string expectedType = PackedSceneExpectedType,
        string? diagnosticName = null,
        string? displayName = null)
    {
        SceneKey = RequireSceneKey(sceneKey);
        Path = RequireLocalResourcePath(path);
        ExpectedType = RequireExpectedType(expectedType);
        DiagnosticName = NormalizeOptional(diagnosticName);
        DisplayName = NormalizeOptional(displayName);
    }

    /// <summary>Gets the stable framework scene key used by runtime callers.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the local Godot resource path owned by the catalog layer.</summary>
    public string Path { get; }

    /// <summary>Gets plain expected scene type metadata.</summary>
    public string ExpectedType { get; }

    /// <summary>Gets an optional stable diagnostic label for this scene entry.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets an optional display label for tools and evidence.</summary>
    public string? DisplayName { get; }

    internal static string RequireSceneKey(string sceneKey)
    {
        var result = SceneKeyValidation.ValidateSceneKey(sceneKey);
        if (!result.Succeeded)
        {
            throw new ArgumentException(result.FirstDiagnostic!.Message, nameof(sceneKey));
        }

        return result.NormalizedValue!;
    }

    internal static string RequireLocalResourcePath(string path)
    {
        var result = SceneKeyValidation.ValidateLocalScenePath(path);
        if (!result.Succeeded)
        {
            throw new ArgumentException(result.FirstDiagnostic!.Message, nameof(path));
        }

        return result.NormalizedValue!;
    }

    private static string RequireExpectedType(string expectedType)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedType);
        return expectedType.Trim();
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
