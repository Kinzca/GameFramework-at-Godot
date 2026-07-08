namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain diagnostic summary for one event bus publish operation.
/// </summary>
public sealed record EventDispatchReport
{
    /// <summary>Creates a dispatch report.</summary>
    public EventDispatchReport(
        string eventType,
        int handlerCount,
        int failureCount,
        TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        if (handlerCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(handlerCount), "Handler count cannot be negative.");
        }

        if (failureCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(failureCount), "Failure count cannot be negative.");
        }

        if (failureCount > handlerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(failureCount), "Failure count cannot exceed handler count.");
        }

        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Elapsed time cannot be negative.");
        }

        EventType = eventType;
        HandlerCount = handlerCount;
        FailureCount = failureCount;
        Elapsed = elapsed;
    }

    /// <summary>Gets the plain event type name that was published.</summary>
    public string EventType { get; }

    /// <summary>Gets the number of handlers selected for dispatch.</summary>
    public int HandlerCount { get; }

    /// <summary>Gets the number of handlers that threw during dispatch.</summary>
    public int FailureCount { get; }

    /// <summary>Gets the measured dispatch duration.</summary>
    public TimeSpan Elapsed { get; }
}
