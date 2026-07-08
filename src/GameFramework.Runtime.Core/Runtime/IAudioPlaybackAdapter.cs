namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter seam for resource-backed audio playback.
/// </summary>
public interface IAudioPlaybackAdapter
{
    /// <summary>Gets a stable adapter name for diagnostics.</summary>
    string AdapterName { get; }

    /// <summary>Starts playback for a resource-keyed audio request.</summary>
    Task<AudioPlaybackAdapterResult> PlayAsync(
        AudioPlaybackAdapterRequest request,
        CancellationToken cancellationToken);

    /// <summary>Stops a framework audio handle owned by this adapter.</summary>
    Task<AudioStopAdapterResult> StopAsync(
        AudioStopAdapterRequest request,
        CancellationToken cancellationToken);
}
