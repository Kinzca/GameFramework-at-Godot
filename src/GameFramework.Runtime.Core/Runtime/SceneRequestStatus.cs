namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status values returned by the Core scene request boundary.
/// </summary>
public enum SceneRequestStatus
{
    /// <summary>The local scene key resolved and no Godot scene transition was executed.</summary>
    Resolved,

    /// <summary>The request was rejected by scene-key validation or catalog lookup.</summary>
    Rejected,

    /// <summary>The Procedure context does not expose an ISceneService.</summary>
    SceneServiceUnavailable,

    /// <summary>The scene service is present but has no scene-key resolver.</summary>
    SceneResolverUnavailable,

    /// <summary>The request completed through a transition adapter.</summary>
    TransitionCompleted,

    /// <summary>The request failed inside the transition adapter.</summary>
    TransitionFailed,

    /// <summary>A transition is already in progress and v1 rejects concurrent requests.</summary>
    TransitionInProgress,

    /// <summary>The requested scene key is already active and v1 rejects duplicate activation.</summary>
    AlreadyActive
}
