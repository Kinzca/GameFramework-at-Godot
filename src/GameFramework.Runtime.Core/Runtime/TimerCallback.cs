namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Callback invoked by a concrete framework timer scheduler.
/// </summary>
public delegate ValueTask TimerCallback(TimerCallbackContext context, CancellationToken cancellationToken);
