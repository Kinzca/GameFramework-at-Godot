namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published when timers for an owner token are cancelled.
/// </summary>
public sealed record TimerOwnerCancelledEvent(
    string OwnerId,
    int CancelledCount,
    string DiagnosticCode);
