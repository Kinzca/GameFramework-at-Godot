using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot-native host that owns AudioStreamPlayer nodes for Project Default audio playback.
/// </summary>
public sealed class GodotNativeAudioPlaybackHost : IGodotNativeAudioPlaybackHost
{
    private const string MasterBusName = "Master";
    private readonly Node _parent;
    private readonly Dictionary<Guid, ActivePlayerEntry> _playersById = new();

    /// <summary>Creates a host that adds AudioStreamPlayer instances under a Godot parent node.</summary>
    public GodotNativeAudioPlaybackHost(Node parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    /// <inheritdoc />
    public string HostName => "godot.audio_stream_player";

    /// <inheritdoc />
    public int ActivePlayerCount => _playersById.Count;

    /// <inheritdoc />
    public Task<GodotNativeAudioPlaybackHostResult> PlayAsync(
        GodotNativeAudioPlaybackHostRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (_playersById.ContainsKey(request.InstanceId))
        {
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.DuplicateInstance(
                "The Godot-native audio host already owns the requested instance id."));
        }

        if (request.LoadedResource is not AudioStream stream)
        {
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.InvalidResource(
                "The loaded audio resource is not a Godot AudioStream."));
        }

        var playbackStream = PrepareStreamForPlayback(stream, request.Loop);
        var player = new AudioStreamPlayer
        {
            Name = new StringName("GFAudio_" + request.InstanceId.ToString("N")),
            Stream = playbackStream,
            Autoplay = false,
            Bus = new StringName(ResolveBusName(request.Group)),
            VolumeLinear = request.EffectiveVolume,
            MaxPolyphony = 1
        };

        try
        {
            _parent.AddChild(player);
            player.Play();
            _playersById.Add(
                request.InstanceId,
                new ActivePlayerEntry(player, request.Group, request.VolumeScale));
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.Started());
        }
        catch
        {
            if (player.GetParent() == _parent)
            {
                _parent.RemoveChild(player);
            }

            player.QueueFree();
            throw;
        }
    }

    /// <inheritdoc />
    public Task<GodotNativeAudioPlaybackHostResult> StopAsync(
        Guid instanceId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (instanceId == Guid.Empty)
        {
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.Failed(
                "gf.audio.godot.handle_invalid",
                "Godot-native audio stop received an empty instance id."));
        }

        if (!_playersById.Remove(instanceId, out var player))
        {
            return Task.FromResult(GodotNativeAudioPlaybackHostResult.AlreadyStopped());
        }

        StopAndFree(player.Player);
        return Task.FromResult(GodotNativeAudioPlaybackHostResult.Stopped());
    }

    /// <inheritdoc />
    public Task<GodotNativeAudioPlaybackHostResult> ApplyGroupStateAsync(
        AudioGroupState state,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var entry in _playersById.Values)
        {
            if (entry.Group == state.Group)
            {
                entry.Player.VolumeLinear = state.Muted
                    ? 0f
                    : Math.Clamp(state.NormalizedVolume * entry.VolumeScale, 0f, 1f);
            }
        }

        return Task.FromResult(GodotNativeAudioPlaybackHostResult.StateApplied());
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var player in _playersById.Values)
        {
            StopAndFree(player.Player);
        }

        _playersById.Clear();
        return Task.CompletedTask;
    }

    private static string ResolveBusName(AudioGroup group)
    {
        var desiredBusName = group switch
        {
            AudioGroup.Music => "Music",
            AudioGroup.Sfx => "Sfx",
            AudioGroup.Ui => "Ui",
            AudioGroup.Ambience => "Ambience",
            AudioGroup.Voice => "Voice",
            _ => MasterBusName
        };

        return AudioServer.GetBusIndex(new StringName(desiredBusName)) >= 0
            ? desiredBusName
            : MasterBusName;
    }

    private static AudioStream PrepareStreamForPlayback(AudioStream stream, bool loop)
    {
        var playbackStream = stream.Duplicate() as AudioStream ?? stream;
        switch (playbackStream)
        {
            case AudioStreamMP3 mp3:
                mp3.Loop = loop;
                break;
            case AudioStreamOggVorbis ogg:
                ogg.Loop = loop;
                break;
            case AudioStreamWav wav:
                wav.LoopMode = loop
                    ? AudioStreamWav.LoopModeEnum.Forward
                    : AudioStreamWav.LoopModeEnum.Disabled;
                break;
        }

        return playbackStream;
    }

    private void StopAndFree(AudioStreamPlayer player)
    {
        player.Stop();
        if (player.GetParent() == _parent)
        {
            _parent.RemoveChild(player);
        }

        player.QueueFree();
    }

    private sealed record ActivePlayerEntry(AudioStreamPlayer Player, AudioGroup Group, float VolumeScale);
}
