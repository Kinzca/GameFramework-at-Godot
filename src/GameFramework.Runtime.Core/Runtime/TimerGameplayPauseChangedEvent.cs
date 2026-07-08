namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published when framework gameplay pause changes.
/// </summary>
public sealed record TimerGameplayPauseChangedEvent(
    bool Paused,
    string? Reason,
    string DiagnosticCode);
