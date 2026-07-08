namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status returned by an audio stop adapter.
/// </summary>
public enum AudioStopAdapterStatus
{
    /// <summary>The adapter stopped playback.</summary>
    Stopped = 0,

    /// <summary>The adapter does not support stopping this handle.</summary>
    Unsupported = 1,

    /// <summary>The adapter failed to stop playback.</summary>
    Failed = 2
}
