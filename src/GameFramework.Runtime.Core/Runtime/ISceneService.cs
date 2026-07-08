namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the Core-owned scene request boundary used by Procedures.
/// </summary>
public interface ISceneService : IFrameworkService
{
    /// <summary>Gets the last scene key that completed through the transition adapter, when available.</summary>
    string? ActiveSceneKey { get; }

    /// <summary>Gets the current or last scene transition lifecycle state.</summary>
    SceneTransitionState State { get; }

    /// <summary>
    /// Resolves a scene request through stable scene keys without loading or changing Godot scenes.
    /// </summary>
    Task<SceneRequestResult> RequestSceneAsync(
        SceneRequest request,
        CancellationToken cancellationToken);
}
