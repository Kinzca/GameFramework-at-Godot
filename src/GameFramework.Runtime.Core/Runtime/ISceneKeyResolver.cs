namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Resolves stable framework scene keys to local catalog metadata without loading Godot resources.
/// </summary>
public interface ISceneKeyResolver
{
    /// <summary>Gets the local scene catalog entries available to this resolver.</summary>
    IReadOnlyList<SceneCatalogEntry> Entries { get; }

    /// <summary>Resolves a stable scene key to local scene catalog metadata.</summary>
    SceneKeyResolutionResult Resolve(string sceneKey);
}
