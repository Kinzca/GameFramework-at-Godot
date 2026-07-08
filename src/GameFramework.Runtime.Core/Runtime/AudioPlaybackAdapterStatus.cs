namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status returned by an audio playback adapter.
/// </summary>
public enum AudioPlaybackAdapterStatus
{
    /// <summary>The adapter accepted the playback request.</summary>
    Playing = 0,

    /// <summary>The adapter rejected or failed the playback request.</summary>
    Failed = 1
}
