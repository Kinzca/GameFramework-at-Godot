namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Deterministic operation boundary result shared by future GF-NETWORK adapters.
/// </summary>
public sealed record NetworkOperationBoundaryResult
{
    private NetworkOperationBoundaryResult(
        NetworkOperationBoundaryStatus status,
        string diagnosticCode,
        string message,
        int attemptCount)
    {
        if (!Enum.IsDefined(status) || status == NetworkOperationBoundaryStatus.Unknown)
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Network operation status must be concrete.");
        }

        if (attemptCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attemptCount), "Attempt count cannot be negative.");
        }

        Status = status;
        DiagnosticCode = VersionBuildInfoSanitizer.SanitizeDiagnosticCode(
            diagnosticCode,
            "gf.network.operation.invalid");
        Message = string.IsNullOrWhiteSpace(message) ? "Network operation boundary result." : message.Trim();
        AttemptCount = attemptCount;
    }

    /// <summary>Gets whether the operation may proceed or completed within policy.</summary>
    public bool Succeeded => Status == NetworkOperationBoundaryStatus.Allowed;

    /// <summary>Gets the deterministic boundary status.</summary>
    public NetworkOperationBoundaryStatus Status { get; }

    /// <summary>Gets the stable diagnostic code for this boundary status.</summary>
    public string DiagnosticCode { get; }

    /// <summary>Gets the human-readable boundary message.</summary>
    public string Message { get; }

    /// <summary>Gets the number of operation attempts observed by the boundary.</summary>
    public int AttemptCount { get; }

    /// <summary>Creates an allowed operation result.</summary>
    public static NetworkOperationBoundaryResult Allowed(int attemptCount = 0)
    {
        return new NetworkOperationBoundaryResult(
            NetworkOperationBoundaryStatus.Allowed,
            "gf.network.operation.allowed",
            "Network operation is allowed by policy.",
            attemptCount);
    }

    /// <summary>Creates a policy-disabled operation result.</summary>
    public static NetworkOperationBoundaryResult PolicyDisabled()
    {
        return new NetworkOperationBoundaryResult(
            NetworkOperationBoundaryStatus.PolicyDisabled,
            "gf.network.operation.policy_disabled",
            "Network retry policy is disabled for this operation.",
            0);
    }

    /// <summary>Creates a cancellation result.</summary>
    public static NetworkOperationBoundaryResult Cancelled(bool operationStarted, int attemptCount)
    {
        return new NetworkOperationBoundaryResult(
            operationStarted
                ? NetworkOperationBoundaryStatus.CancelledDuringOperation
                : NetworkOperationBoundaryStatus.CancelledBeforeStart,
            operationStarted
                ? "gf.network.operation.cancelled_during_operation"
                : "gf.network.operation.cancelled_before_start",
            operationStarted
                ? "Network operation was cancelled after it started."
                : "Network operation was cancelled before start.",
            attemptCount);
    }

    /// <summary>Creates a timeout result.</summary>
    public static NetworkOperationBoundaryResult TimedOut(int attemptCount)
    {
        return new NetworkOperationBoundaryResult(
            NetworkOperationBoundaryStatus.TimedOut,
            "gf.network.operation.timeout",
            "Network operation timed out before completion.",
            attemptCount);
    }

    /// <summary>Creates a retry-exhausted result.</summary>
    public static NetworkOperationBoundaryResult RetryExhausted(int attemptCount)
    {
        return new NetworkOperationBoundaryResult(
            NetworkOperationBoundaryStatus.RetryExhausted,
            "gf.network.operation.retry_exhausted",
            "Network operation exhausted all retry attempts.",
            attemptCount);
    }
}
