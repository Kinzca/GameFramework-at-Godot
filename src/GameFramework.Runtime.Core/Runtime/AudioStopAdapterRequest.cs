namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter request for stopping audio playback.
/// </summary>
public sealed record AudioStopAdapterRequest
{
    /// <summary>Creates an audio stop adapter request.</summary>
    public AudioStopAdapterRequest(AudioHandle handle, AudioStopOptions options)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(options);

        Handle = handle;
        Options = options;
    }

    /// <summary>Gets the framework audio handle.</summary>
    public AudioHandle Handle { get; }

    /// <summary>Gets the stop options.</summary>
    public AudioStopOptions Options { get; }
}
