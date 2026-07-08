namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for audio stop requests.
/// </summary>
public enum AudioStopStatus
{
    /// <summary>Playback stopped.</summary>
    Stopped = 0,

    /// <summary>The handle value is invalid.</summary>
    InvalidHandle = 1,

    /// <summary>The handle is not known by the active audio service.</summary>
    UnknownHandle = 2,

    /// <summary>No concrete adapter is registered and the fallback handled the request as a no-op.</summary>
    Fallback = 3,

    /// <summary>Audio is disabled by configuration or runtime policy.</summary>
    Disabled = 4,

    /// <summary>The command is not supported by the active audio service.</summary>
    Unsupported = 5,

    /// <summary>The stop command failed.</summary>
    Failed = 6
}
