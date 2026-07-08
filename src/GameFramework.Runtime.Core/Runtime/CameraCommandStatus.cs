namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Status returned by framework camera operations.
/// </summary>
public enum CameraCommandStatus
{
    /// <summary>No status is available.</summary>
    Unknown = 0,

    /// <summary>The operation was applied by a concrete adapter.</summary>
    Applied = 1,

    /// <summary>The requested camera key is invalid.</summary>
    InvalidCameraKey = 2,

    /// <summary>The requested camera target key is invalid.</summary>
    InvalidTargetKey = 3,

    /// <summary>No concrete camera adapter is registered.</summary>
    FallbackUnavailable = 4,

    /// <summary>The request was invalid.</summary>
    InvalidRequest = 5,

    /// <summary>The requested camera target key was valid but no live target was available.</summary>
    TargetMissing = 6,

    /// <summary>A concrete adapter exists but cannot service the requested command.</summary>
    AdapterUnavailable = 7,

    /// <summary>A camera transition or blend failed.</summary>
    TransitionFailed = 8,

    /// <summary>The command was cancelled before it could complete.</summary>
    Cancelled = 9
}
