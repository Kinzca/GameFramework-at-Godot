namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Resolves scene keys from an immutable local catalog without loading resources.
/// </summary>
public sealed class SceneKeyResolver : ISceneKeyResolver
{
    private readonly SceneCatalog _catalog;

    /// <summary>Creates a resolver for the supplied local scene catalog.</summary>
    public SceneKeyResolver(SceneCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    /// <inheritdoc />
    public IReadOnlyList<SceneCatalogEntry> Entries => _catalog.Entries;

    /// <inheritdoc />
    public SceneKeyResolutionResult Resolve(string sceneKey)
    {
        var validation = SceneKeyValidation.ValidateSceneKey(sceneKey);
        if (!validation.Succeeded)
        {
            return SceneKeyResolutionResult.Failure(sceneKey, validation.FirstDiagnostic!);
        }

        return _catalog.TryGet(validation.NormalizedValue!, out var entry)
            ? SceneKeyResolutionResult.Success(entry!)
            : SceneKeyResolutionResult.Unknown(validation.NormalizedValue!);
    }
}
