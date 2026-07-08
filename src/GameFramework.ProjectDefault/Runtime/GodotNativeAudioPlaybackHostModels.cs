using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Result status returned by the Godot-native audio playback host.
/// </summary>
public enum GodotNativeAudioPlaybackHostStatus
{
    /// <summary>The host created a Godot player and started playback.</summary>
    Started,

    /// <summary>The host stopped and released a Godot player.</summary>
    Stopped,

    /// <summary>The requested player was already absent and can be treated as stopped.</summary>
    AlreadyStopped,

    /// <summary>Active players were updated with the latest group state.</summary>
    StateApplied,

    /// <summary>The loaded resource cannot be played by the Godot-native host.</summary>
    InvalidResource,

    /// <summary>The requested instance id is already active.</summary>
    DuplicateInstance,

    /// <summary>The host is unavailable in the current runtime context.</summary>
    Unavailable,

    /// <summary>The host failed before completing the requested operation.</summary>
    Failed
}

/// <summary>
/// Adapter-local request sent to the Godot-native audio host.
/// </summary>
public sealed record GodotNativeAudioPlaybackHostRequest
{
    /// <summary>Creates a host playback request.</summary>
    public GodotNativeAudioPlaybackHostRequest(
        Guid instanceId,
        string audioKey,
        string resourceKey,
        AudioGroup group,
        object loadedResource,
        float effectiveVolume,
        bool loop,
        float volumeScale = 1f)
    {
        if (instanceId == Guid.Empty)
        {
            throw new ArgumentException("Godot audio playback instance id cannot be empty.", nameof(instanceId));
        }

        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), group, "Audio group must be defined.");
        }

        if (float.IsNaN(effectiveVolume) || effectiveVolume < 0f || effectiveVolume > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(effectiveVolume), "Effective audio volume must be in the 0..1 range.");
        }

        if (float.IsNaN(volumeScale) || volumeScale < 0f || volumeScale > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(volumeScale), "Audio volume scale must be in the 0..1 range.");
        }

        ArgumentNullException.ThrowIfNull(loadedResource);

        InstanceId = instanceId;
        AudioKey = GameFrameworkAtGodot.Core.AudioKey.Require(audioKey);
        ResourceKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        Group = group;
        LoadedResource = loadedResource;
        EffectiveVolume = effectiveVolume;
        Loop = loop;
        VolumeScale = volumeScale;
    }

    /// <summary>Gets the adapter-owned playback instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the stable framework audio key.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the stable GF-RESOURCE key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the target framework audio group.</summary>
    public AudioGroup Group { get; }

    /// <summary>Gets the resource object loaded through GF-RESOURCE.</summary>
    public object LoadedResource { get; }

    /// <summary>Gets the already-combined group and request volume.</summary>
    public float EffectiveVolume { get; }

    /// <summary>Gets whether the caller requested looping playback.</summary>
    public bool Loop { get; }

    /// <summary>Gets the per-playback volume scale before group volume is applied.</summary>
    public float VolumeScale { get; }
}

/// <summary>
/// Plain host result for Godot-native playback operations.
/// </summary>
public sealed record GodotNativeAudioPlaybackHostResult
{
    private GodotNativeAudioPlaybackHostResult(
        GodotNativeAudioPlaybackHostStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported Godot audio host status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status is not GodotNativeAudioPlaybackHostStatus.Started
            and not GodotNativeAudioPlaybackHostStatus.Stopped
            and not GodotNativeAudioPlaybackHostStatus.AlreadyStopped
            and not GodotNativeAudioPlaybackHostStatus.StateApplied &&
            string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed Godot audio host results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the host operation completed successfully.</summary>
    public bool Succeeded => Status is GodotNativeAudioPlaybackHostStatus.Started
        or GodotNativeAudioPlaybackHostStatus.Stopped
        or GodotNativeAudioPlaybackHostStatus.AlreadyStopped
        or GodotNativeAudioPlaybackHostStatus.StateApplied;

    /// <summary>Gets the host status.</summary>
    public GodotNativeAudioPlaybackHostStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable host result message.</summary>
    public string Message { get; }

    /// <summary>Creates a started result.</summary>
    public static GodotNativeAudioPlaybackHostResult Started(string message = "Godot AudioStreamPlayer started playback.")
    {
        return new GodotNativeAudioPlaybackHostResult(GodotNativeAudioPlaybackHostStatus.Started, errorCode: null, message);
    }

    /// <summary>Creates a stopped result.</summary>
    public static GodotNativeAudioPlaybackHostResult Stopped(string message = "Godot AudioStreamPlayer stopped playback.")
    {
        return new GodotNativeAudioPlaybackHostResult(GodotNativeAudioPlaybackHostStatus.Stopped, errorCode: null, message);
    }

    /// <summary>Creates an already-stopped result.</summary>
    public static GodotNativeAudioPlaybackHostResult AlreadyStopped(
        string message = "Godot audio instance was already stopped.")
    {
        return new GodotNativeAudioPlaybackHostResult(GodotNativeAudioPlaybackHostStatus.AlreadyStopped, errorCode: null, message);
    }

    /// <summary>Creates a state-applied result.</summary>
    public static GodotNativeAudioPlaybackHostResult StateApplied(
        string message = "Godot AudioStreamPlayer group state was applied.")
    {
        return new GodotNativeAudioPlaybackHostResult(GodotNativeAudioPlaybackHostStatus.StateApplied, errorCode: null, message);
    }

    /// <summary>Creates an invalid-resource result.</summary>
    public static GodotNativeAudioPlaybackHostResult InvalidResource(string message)
    {
        return new GodotNativeAudioPlaybackHostResult(
            GodotNativeAudioPlaybackHostStatus.InvalidResource,
            "gf.audio.godot.invalid_resource",
            message);
    }

    /// <summary>Creates a duplicate-instance result.</summary>
    public static GodotNativeAudioPlaybackHostResult DuplicateInstance(string message)
    {
        return new GodotNativeAudioPlaybackHostResult(
            GodotNativeAudioPlaybackHostStatus.DuplicateInstance,
            "gf.audio.godot.duplicate_instance",
            message);
    }

    /// <summary>Creates an unavailable-host result.</summary>
    public static GodotNativeAudioPlaybackHostResult Unavailable(string message)
    {
        return new GodotNativeAudioPlaybackHostResult(
            GodotNativeAudioPlaybackHostStatus.Unavailable,
            "gf.audio.godot.host_unavailable",
            message);
    }

    /// <summary>Creates a failed-host result.</summary>
    public static GodotNativeAudioPlaybackHostResult Failed(string errorCode, string message)
    {
        return new GodotNativeAudioPlaybackHostResult(GodotNativeAudioPlaybackHostStatus.Failed, errorCode, message);
    }
}
