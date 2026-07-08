namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter result that does not expose Godot Node, Resource, PackedScene, or SceneTree objects.
/// </summary>
public sealed record SceneTransitionAdapterResult
{
    private SceneTransitionAdapterResult(
        bool succeeded,
        string sceneKey,
        SceneTransitionAdapterStatus status,
        string? errorCode,
        string message,
        bool transitionClaimed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sceneKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Succeeded = succeeded;
        SceneKey = sceneKey.Trim();
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        TransitionClaimed = transitionClaimed;
    }

    /// <summary>Gets whether the adapter operation succeeded.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the stable scene key processed by the adapter.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the plain adapter status.</summary>
    public SceneTransitionAdapterStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when the adapter failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable plain message.</summary>
    public string Message { get; }

    /// <summary>Gets whether the adapter claims a real Godot scene transition was submitted.</summary>
    public bool TransitionClaimed { get; }

    /// <summary>Creates a successful adapter result.</summary>
    public static SceneTransitionAdapterResult Completed(string sceneKey, string message, bool transitionClaimed)
    {
        return new SceneTransitionAdapterResult(
            true,
            sceneKey,
            SceneTransitionAdapterStatus.Completed,
            errorCode: null,
            message,
            transitionClaimed);
    }

    /// <summary>Creates a failed adapter result.</summary>
    public static SceneTransitionAdapterResult Failed(string sceneKey, string errorCode, string message)
    {
        return new SceneTransitionAdapterResult(
            false,
            sceneKey,
            SceneTransitionAdapterStatus.Failed,
            errorCode,
            message,
            transitionClaimed: false);
    }
}
