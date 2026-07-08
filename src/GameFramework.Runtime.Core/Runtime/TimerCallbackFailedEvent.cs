namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published when a timer callback fails during dispatch.
/// </summary>
public sealed record TimerCallbackFailedEvent(
    TimerHandle Handle,
    string OwnerId,
    FrameworkClock Clock,
    string ErrorCode,
    string ExceptionType,
    string Message,
    int DispatchIndex);
