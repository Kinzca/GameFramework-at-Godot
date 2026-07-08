namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for audio-to-resource key resolution.
/// </summary>
public enum AudioResourceResolveStatus
{
    /// <summary>The audio key resolved to a resource key.</summary>
    Resolved = 0,

    /// <summary>The audio key is malformed.</summary>
    InvalidAudioKey = 1,

    /// <summary>The audio key is not declared in the active audio resource catalog.</summary>
    UnknownAudioKey = 2,

    /// <summary>The declared audio group does not match the requested playback group.</summary>
    GroupMismatch = 3
}
