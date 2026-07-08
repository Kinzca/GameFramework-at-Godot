namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter-level scene transition status.
/// </summary>
public enum SceneTransitionAdapterStatus
{
    /// <summary>The adapter accepted and completed its transition operation.</summary>
    Completed,

    /// <summary>The adapter rejected or failed its transition operation.</summary>
    Failed
}
