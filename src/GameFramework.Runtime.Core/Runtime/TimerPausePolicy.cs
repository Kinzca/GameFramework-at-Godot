namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pause behavior declared by a scheduled timer.
/// </summary>
public enum TimerPausePolicy
{
    /// <summary>Pause when gameplay is paused or the timer owner is paused.</summary>
    PauseWithGameplay,

    /// <summary>Run during gameplay pause, but pause when the owner is paused.</summary>
    RunDuringGameplayPause,

    /// <summary>Ignore gameplay pause and pause only when the owner is paused.</summary>
    PauseWithOwnerOnly,

    /// <summary>Ignore gameplay and owner pause, but stop when the owner is disposed or framework shuts down.</summary>
    RunUntilOwnerDisposed
}
