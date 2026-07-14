namespace GameFrameworkAtGodot.Core;

/// <summary>Outcome of one input-frame update request.</summary>
public enum InputFrameUpdateStatus
{
    /// <summary>A new immutable action snapshot was committed.</summary>
    Updated,

    /// <summary>The frame was already updated and the cached snapshot was reused.</summary>
    Reused,

    /// <summary>The request was rejected and the previous snapshot remains active.</summary>
    Rejected
}

/// <summary>Plain structured result for one input-frame update operation.</summary>
public sealed record InputFrameUpdateResult
{
    private InputFrameUpdateResult(
        InputFrameUpdateStatus status,
        long frameId,
        long snapshotVersion,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Input frame update status must be defined.");
        }

        if (frameId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameId), "Input frame id cannot be negative.");
        }

        if (snapshotVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(snapshotVersion), "Input snapshot version cannot be negative.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status == InputFrameUpdateStatus.Rejected && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Rejected input frame updates require a stable error code.", nameof(errorCode));
        }

        if (status != InputFrameUpdateStatus.Rejected && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful input frame updates cannot include an error code.", nameof(errorCode));
        }

        Status = status;
        FrameId = frameId;
        SnapshotVersion = snapshotVersion;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the stable capability identifier consumed by diagnostics.</summary>
    public string Capability => "Input";

    /// <summary>Gets the stable operation identifier consumed by diagnostics.</summary>
    public string Operation => "update_frame";

    /// <summary>Gets whether the request produced or reused a valid snapshot.</summary>
    public bool Succeeded => Status is InputFrameUpdateStatus.Updated or InputFrameUpdateStatus.Reused;

    /// <summary>Gets the operation status.</summary>
    public InputFrameUpdateStatus Status { get; }

    /// <summary>Gets the requested engine frame id.</summary>
    public long FrameId { get; }

    /// <summary>Gets the committed snapshot version.</summary>
    public long SnapshotVersion { get; }

    /// <summary>Gets the stable error code when rejected.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the safe human-readable result.</summary>
    public string Message { get; }

    /// <summary>Creates a newly updated result.</summary>
    public static InputFrameUpdateResult Updated(long frameId, long snapshotVersion) =>
        new(InputFrameUpdateStatus.Updated, frameId, snapshotVersion, null, "Input snapshot updated for this engine frame.");

    /// <summary>Creates a same-frame reuse result.</summary>
    public static InputFrameUpdateResult Reused(long frameId, long snapshotVersion) =>
        new(InputFrameUpdateStatus.Reused, frameId, snapshotVersion, null, "Input snapshot already exists for this engine frame and was reused.");

    /// <summary>Creates a rejected result that preserves the previous snapshot.</summary>
    public static InputFrameUpdateResult Rejected(long frameId, long snapshotVersion, string errorCode, string message) =>
        new(InputFrameUpdateStatus.Rejected, frameId, snapshotVersion, errorCode, message);
}
