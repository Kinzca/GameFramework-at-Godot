namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Tracks the scene service transition lifecycle without exposing Godot scene objects.
/// </summary>
public enum SceneTransitionState
{
    /// <summary>No transition has run yet, or the service is idle after a boundary-only request.</summary>
    Idle,

    /// <summary>The requested scene key is being validated and resolved.</summary>
    Validating,

    /// <summary>A transition adapter is processing the resolved scene request.</summary>
    Switching,

    /// <summary>The most recent transition adapter call completed successfully.</summary>
    Completed,

    /// <summary>The most recent transition adapter call failed.</summary>
    Failed
}
