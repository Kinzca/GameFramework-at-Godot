namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter result for stopping audio playback.
/// </summary>
public sealed record AudioStopAdapterResult
{
    private AudioStopAdapterResult(AudioStopAdapterStatus status, string? errorCode, string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported audio stop adapter status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status != AudioStopAdapterStatus.Stopped && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed audio stop adapter results must include a stable error code.", nameof(errorCode));
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether adapter stop completed.</summary>
    public bool Succeeded => Status == AudioStopAdapterStatus.Stopped;

    /// <summary>Gets the adapter stop status.</summary>
    public AudioStopAdapterStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when adapter stop failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a stopped adapter result.</summary>
    public static AudioStopAdapterResult Stopped(string message = "Audio adapter stopped playback.")
    {
        return new AudioStopAdapterResult(AudioStopAdapterStatus.Stopped, errorCode: null, message);
    }

    /// <summary>Creates an unsupported adapter result.</summary>
    public static AudioStopAdapterResult Unsupported(string message = "Audio adapter does not support this stop request.")
    {
        return new AudioStopAdapterResult(AudioStopAdapterStatus.Unsupported, "gf.audio.command.unsupported", message);
    }

    /// <summary>Creates a failed adapter result.</summary>
    public static AudioStopAdapterResult Failed(string errorCode, string message)
    {
        return new AudioStopAdapterResult(AudioStopAdapterStatus.Failed, errorCode, message);
    }
}
