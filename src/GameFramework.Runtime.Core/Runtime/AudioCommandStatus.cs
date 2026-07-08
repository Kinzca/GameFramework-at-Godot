namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for audio commands.
/// </summary>
public enum AudioCommandStatus
{
    /// <summary>The command was applied.</summary>
    Applied = 0,

    /// <summary>The handle value is invalid.</summary>
    InvalidHandle = 1,

    /// <summary>The handle is not known by the active audio service.</summary>
    UnknownHandle = 2,

    /// <summary>The audio group is invalid.</summary>
    InvalidGroup = 3,

    /// <summary>The command value is invalid.</summary>
    InvalidValue = 4,

    /// <summary>No concrete adapter is registered and the fallback handled the request as a no-op.</summary>
    Fallback = 5,

    /// <summary>Audio is disabled by configuration or runtime policy.</summary>
    Disabled = 6,

    /// <summary>The command is not supported by the active audio service.</summary>
    Unsupported = 7,

    /// <summary>The command failed.</summary>
    Failed = 8
}
