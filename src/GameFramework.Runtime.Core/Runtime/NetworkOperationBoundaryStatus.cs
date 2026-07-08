namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Deterministic network operation statuses before concrete transport scope.
/// </summary>
public enum NetworkOperationBoundaryStatus
{
    /// <summary>The operation status has not been evaluated.</summary>
    Unknown = 0,

    /// <summary>The operation is allowed by policy.</summary>
    Allowed = 1,

    /// <summary>The retry policy is disabled for this operation.</summary>
    PolicyDisabled = 2,

    /// <summary>The operation was cancelled before any attempt started.</summary>
    CancelledBeforeStart = 3,

    /// <summary>The operation was cancelled after at least one attempt started.</summary>
    CancelledDuringOperation = 4,

    /// <summary>The operation timed out.</summary>
    TimedOut = 5,

    /// <summary>The operation exhausted the configured retry attempts.</summary>
    RetryExhausted = 6
}
