namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter result for audio playback.
/// </summary>
public sealed record AudioPlaybackAdapterResult
{
    private AudioPlaybackAdapterResult(
        AudioPlaybackAdapterStatus status,
        Guid? instanceId,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported audio adapter status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status == AudioPlaybackAdapterStatus.Playing && instanceId == Guid.Empty)
        {
            throw new ArgumentException("Successful audio adapter results cannot use an empty instance id.", nameof(instanceId));
        }

        if (status == AudioPlaybackAdapterStatus.Failed && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed audio adapter results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        InstanceId = instanceId;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether adapter playback started.</summary>
    public bool Succeeded => Status == AudioPlaybackAdapterStatus.Playing;

    /// <summary>Gets the adapter status.</summary>
    public AudioPlaybackAdapterStatus Status { get; }

    /// <summary>Gets an optional framework instance id selected by the adapter.</summary>
    public Guid? InstanceId { get; }

    /// <summary>Gets a stable diagnostic code when adapter playback failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful adapter playback result.</summary>
    public static AudioPlaybackAdapterResult Playing(Guid? instanceId = null, string message = "Audio adapter started playback.")
    {
        return new AudioPlaybackAdapterResult(AudioPlaybackAdapterStatus.Playing, instanceId, errorCode: null, message);
    }

    /// <summary>Creates a failed adapter playback result.</summary>
    public static AudioPlaybackAdapterResult Failed(string errorCode, string message)
    {
        return new AudioPlaybackAdapterResult(AudioPlaybackAdapterStatus.Failed, instanceId: null, errorCode, message);
    }
}
