namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for audio playback requests.
/// </summary>
public enum AudioPlaybackStatus
{
    /// <summary>Playback started.</summary>
    Playing = 0,

    /// <summary>The requested audio key is invalid.</summary>
    InvalidKey = 1,

    /// <summary>No concrete adapter is registered and the fallback handled the request as a no-op.</summary>
    Fallback = 2,

    /// <summary>Audio is disabled by configuration or runtime policy.</summary>
    Disabled = 3,

    /// <summary>No concrete adapter is available.</summary>
    AdapterUnavailable = 4,

    /// <summary>Playback failed.</summary>
    Failed = 5,

    /// <summary>The audio key or mapped resource key is not known.</summary>
    UnknownKey = 6,

    /// <summary>The mapped resource catalog entry is invalid for audio playback.</summary>
    ResourceInvalid = 7,

    /// <summary>The mapped resource type does not match the audio definition.</summary>
    ResourceTypeMismatch = 8,

    /// <summary>The mapped resource load mode is not allowed by this audio boundary.</summary>
    ResourceLoadModeDisallowed = 9,

    /// <summary>The mapped resource could not be loaded before adapter playback.</summary>
    ResourceLoadFailed = 10,

    /// <summary>The playback adapter failed after the resource boundary passed.</summary>
    AdapterFailed = 11,

    /// <summary>The audio key exists but is declared for a different audio group.</summary>
    GroupMismatch = 12
}
