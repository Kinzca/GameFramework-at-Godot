namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published when framework gameplay time scale changes.
/// </summary>
public sealed record TimerGameplayTimeScaleChangedEvent(
    double PreviousTimeScale,
    double GameplayTimeScale,
    string? Reason,
    string DiagnosticCode);
