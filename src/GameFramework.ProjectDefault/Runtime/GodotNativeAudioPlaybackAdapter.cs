using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default audio playback adapter backed by Godot-native AudioStreamPlayer hosts.
/// </summary>
public sealed class GodotNativeAudioPlaybackAdapter : IAudioPlaybackAdapter, IAudioGroupStateAwareAudioPlaybackAdapter
{
    private readonly IResourceService _resourceService;
    private readonly IGodotNativeAudioPlaybackHost _host;
    private readonly Func<Guid> _instanceIdFactory;
    private Func<AudioGroup, AudioGroupState>? _groupStateProvider;

    /// <summary>Creates a Godot-native audio playback adapter.</summary>
    public GodotNativeAudioPlaybackAdapter(
        IResourceService resourceService,
        IGodotNativeAudioPlaybackHost host,
        Func<Guid>? instanceIdFactory = null)
    {
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _instanceIdFactory = instanceIdFactory ?? Guid.NewGuid;
    }

    /// <inheritdoc />
    public string AdapterName => "godot.native.audio_stream_player";

    /// <summary>Gets the backing Godot host name for evidence and diagnostics.</summary>
    public string HostName => _host.HostName;

    /// <summary>Gets the active host-owned player count.</summary>
    public int ActiveHostPlayerCount => _host.ActivePlayerCount;

    /// <inheritdoc />
    public void SetGroupStateProvider(Func<AudioGroup, AudioGroupState> groupStateProvider)
    {
        _groupStateProvider = groupStateProvider ?? throw new ArgumentNullException(nameof(groupStateProvider));
    }

    /// <inheritdoc />
    public async Task<AudioPlaybackAdapterResult> PlayAsync(
        AudioPlaybackAdapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (_groupStateProvider is null)
        {
            return AudioPlaybackAdapterResult.Failed(
                "gf.audio.godot.group_state_unavailable",
                "Godot-native audio adapter has not received the audio settings state provider.");
        }

        if (!_resourceService.TryGetCached<object>(request.ResourceKey, out var loadedResource))
        {
            return AudioPlaybackAdapterResult.Failed(
                "gf.audio.godot.resource_not_cached",
                "Godot-native audio adapter could not find the preloaded audio resource in GF-RESOURCE cache.");
        }

        var groupState = _groupStateProvider(request.Group);
        if (groupState.Muted)
        {
            return AudioPlaybackAdapterResult.Failed(
                "gf.audio.godot.group_muted",
                "Audio group is muted; Godot-native playback was not started.");
        }

        var instanceId = _instanceIdFactory();
        if (instanceId == Guid.Empty)
        {
            return AudioPlaybackAdapterResult.Failed(
                "gf.audio.godot.instance_id_invalid",
                "Godot-native audio adapter received an empty playback instance id.");
        }

        var effectiveVolume = Math.Clamp(groupState.NormalizedVolume * request.Options.VolumeScale, 0f, 1f);
        var hostRequest = new GodotNativeAudioPlaybackHostRequest(
            instanceId,
            request.AudioKey,
            request.ResourceKey,
            request.Group,
            loadedResource,
            effectiveVolume,
            request.Options.Loop,
            request.Options.VolumeScale);
        GodotNativeAudioPlaybackHostResult hostResult;
        try
        {
            hostResult = await _host.PlayAsync(hostRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return AudioPlaybackAdapterResult.Failed(
                "gf.audio.godot.host_exception",
                "Godot-native audio host threw while starting playback: " + ex.GetType().Name + ".");
        }

        return hostResult.Status == GodotNativeAudioPlaybackHostStatus.Started
            ? AudioPlaybackAdapterResult.Playing(instanceId, hostResult.Message)
            : AudioPlaybackAdapterResult.Failed(
                hostResult.ErrorCode ?? "gf.audio.godot.host_failed",
                hostResult.Message);
    }

    /// <inheritdoc />
    public async Task<AudioStopAdapterResult> StopAsync(
        AudioStopAdapterRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        GodotNativeAudioPlaybackHostResult hostResult;
        try
        {
            hostResult = await _host.StopAsync(request.Handle.InstanceId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return AudioStopAdapterResult.Failed(
                "gf.audio.godot.host_exception",
                "Godot-native audio host threw while stopping playback: " + ex.GetType().Name + ".");
        }

        return hostResult.Status is GodotNativeAudioPlaybackHostStatus.Stopped
            or GodotNativeAudioPlaybackHostStatus.AlreadyStopped
            ? AudioStopAdapterResult.Stopped(hostResult.Message)
            : AudioStopAdapterResult.Failed(
                hostResult.ErrorCode ?? "gf.audio.godot.host_failed",
                hostResult.Message);
    }

    /// <inheritdoc />
    public async Task<AudioCommandResult> ApplyGroupStateAsync(
        AudioGroupState state,
        AudioCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        cancellationToken.ThrowIfCancellationRequested();
        if (command is not AudioCommand.SetVolume and not AudioCommand.SetMuted)
        {
            return AudioCommandResult.Unsupported(command, handle: null, state.Group, TimeSpan.Zero);
        }

        var startedAt = DateTimeOffset.UtcNow;
        GodotNativeAudioPlaybackHostResult hostResult;
        try
        {
            hostResult = await _host.ApplyGroupStateAsync(state, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AudioCommandResult(
                command,
                AudioCommandStatus.Failed,
                handle: null,
                state.Group,
                command == AudioCommand.SetVolume ? state.NormalizedVolume : null,
                command == AudioCommand.SetMuted ? state.Muted : null,
                "gf.audio.godot.host_exception",
                "Godot-native audio host threw while applying group state: " + ex.GetType().Name + ".",
                ElapsedSince(startedAt));
        }

        return hostResult.Succeeded
            ? AudioCommandResult.Applied(
                command,
                handle: null,
                state.Group,
                command == AudioCommand.SetVolume ? state.NormalizedVolume : null,
                command == AudioCommand.SetMuted ? state.Muted : null,
                ElapsedSince(startedAt))
            : new AudioCommandResult(
                command,
                AudioCommandStatus.Failed,
                handle: null,
                state.Group,
                command == AudioCommand.SetVolume ? state.NormalizedVolume : null,
                command == AudioCommand.SetMuted ? state.Muted : null,
                hostResult.ErrorCode ?? "gf.audio.godot.host_failed",
                hostResult.Message,
                ElapsedSince(startedAt));
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        return _host.ShutdownAsync(cancellationToken);
    }

    private static TimeSpan ElapsedSince(DateTimeOffset startedAt)
    {
        var elapsed = DateTimeOffset.UtcNow - startedAt;
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }
}
