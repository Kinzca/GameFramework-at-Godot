using Godot;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Godot-facing scene transition adapter that keeps PackedScene and SceneTree behind ISceneService.
/// </summary>
public sealed class GodotSceneTransitionAdapter : ISceneTransitionAdapter
{
    private readonly SceneTree _sceneTree;

    /// <summary>Creates a Godot scene transition adapter for a specific scene tree.</summary>
    public GodotSceneTransitionAdapter(SceneTree sceneTree)
    {
        _sceneTree = sceneTree ?? throw new ArgumentNullException(nameof(sceneTree));
    }

    /// <inheritdoc />
    public string AdapterName => "godot.scene_tree.change_scene_to_packed";

    /// <inheritdoc />
    public async Task<SceneTransitionAdapterResult> ChangeSceneAsync(
        SceneTransitionAdapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.LoadedResource is not PackedScene packedScene)
        {
            return SceneTransitionAdapterResult.Failed(
                request.SceneKey,
                "gf.scene.transition.type_mismatch",
                "GF-RESOURCE did not provide a PackedScene for the resolved scene key.");
        }

        return await ChangeSceneToPackedAndWaitAsync(request, packedScene, cancellationToken);
    }

    private async Task<SceneTransitionAdapterResult> ChangeSceneToPackedAndWaitAsync(
        SceneTransitionAdapterRequest request,
        PackedScene packedScene,
        CancellationToken cancellationToken)
    {
        var sceneChanged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnSceneChanged()
        {
            sceneChanged.TrySetResult(true);
        }

        _sceneTree.SceneChanged += OnSceneChanged;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var error = await ChangeSceneToPackedDeferredAsync(packedScene, cancellationToken);
            if (error != Error.Ok)
            {
                return SceneTransitionAdapterResult.Failed(
                    request.SceneKey,
                    "gf.scene.transition.change_failed",
                    $"Godot SceneTree rejected the scene change with error {error}.");
            }

            await sceneChanged.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            _sceneTree.SceneChanged -= OnSceneChanged;
        }

        return SceneTransitionAdapterResult.Completed(
            request.SceneKey,
            "Godot SceneTree completed the scene transition.",
            transitionClaimed: true);
    }

    private async Task<Error> ChangeSceneToPackedDeferredAsync(
        PackedScene packedScene,
        CancellationToken cancellationToken)
    {
        var changeScene = new TaskCompletionSource<Error>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = cancellationToken.Register(
            () => changeScene.TrySetCanceled(cancellationToken));

        Callable.From(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                changeScene.TrySetCanceled(cancellationToken);
                return;
            }

            try
            {
                changeScene.TrySetResult(_sceneTree.ChangeSceneToPacked(packedScene));
            }
            catch (Exception ex)
            {
                changeScene.TrySetException(ex);
            }
        }).CallDeferred();

        return await changeScene.Task;
    }
}
