namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published when a timer owner pause state changes.
/// </summary>
public sealed record TimerOwnerPauseChangedEvent(
    string OwnerId,
    bool Paused,
    string DiagnosticCode);
