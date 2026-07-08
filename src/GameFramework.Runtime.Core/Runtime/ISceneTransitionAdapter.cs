namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the replaceable adapter boundary that may call Godot scene APIs internally.
/// </summary>
public interface ISceneTransitionAdapter
{
    /// <summary>Gets a stable adapter name for diagnostics and evidence.</summary>
    string AdapterName { get; }

    /// <summary>Changes scenes using adapter-owned implementation details.</summary>
    Task<SceneTransitionAdapterResult> ChangeSceneAsync(
        SceneTransitionAdapterRequest request,
        CancellationToken cancellationToken);
}
