using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local host for Godot-native audio playback.
/// </summary>
public interface IGodotNativeAudioPlaybackHost
{
    /// <summary>Gets a stable host name for diagnostics.</summary>
    string HostName { get; }

    /// <summary>Gets the number of active host-owned player instances.</summary>
    int ActivePlayerCount { get; }

    /// <summary>Starts playback for a loaded GF-RESOURCE object.</summary>
    Task<GodotNativeAudioPlaybackHostResult> PlayAsync(
        GodotNativeAudioPlaybackHostRequest request,
        CancellationToken cancellationToken);

    /// <summary>Stops and releases one active player instance.</summary>
    Task<GodotNativeAudioPlaybackHostResult> StopAsync(
        Guid instanceId,
        CancellationToken cancellationToken);

    /// <summary>Applies a framework audio group state to active player instances.</summary>
    Task<GodotNativeAudioPlaybackHostResult> ApplyGroupStateAsync(
        AudioGroupState state,
        CancellationToken cancellationToken);

    /// <summary>Stops and releases every active player instance.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}
