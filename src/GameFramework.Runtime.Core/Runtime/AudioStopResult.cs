namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by audio stop operations.
/// </summary>
public sealed record AudioStopResult
{
    private const string RedactedKey = "[redacted]";

    /// <summary>Creates an audio stop result.</summary>
    public AudioStopResult(
        AudioStopStatus status,
        string audioKey,
        AudioHandle? handle,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Audio stop status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateInvariants(status, audioKey, handle, errorCode);

        Status = status;
        AudioKey = GameFrameworkAtGodot.Core.AudioKey.TryNormalize(audioKey, out var normalizedKey) ? normalizedKey : RedactedKey;
        Handle = handle;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether playback stopped.</summary>
    public bool Succeeded => Status == AudioStopStatus.Stopped;

    /// <summary>Gets the operation status.</summary>
    public AudioStopStatus Status { get; }

    /// <summary>Gets the normalized audio key or a redacted placeholder for invalid input.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the playback handle when relevant.</summary>
    public AudioHandle? Handle { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates a successful stop result.</summary>
    public static AudioStopResult Stopped(AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioStopResult(
            AudioStopStatus.Stopped,
            handle.AudioKey,
            handle,
            errorCode: null,
            "Audio playback stopped.",
            elapsed);
    }

    /// <summary>Creates an unknown-handle stop result.</summary>
    public static AudioStopResult UnknownHandle(AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioStopResult(
            AudioStopStatus.UnknownHandle,
            handle.AudioKey,
            handle: null,
            "gf.audio.handle.unknown",
            "Audio handle is not known by the active audio service.",
            elapsed);
    }

    /// <summary>Creates a fallback stop result.</summary>
    public static AudioStopResult Fallback(AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioStopResult(
            AudioStopStatus.Fallback,
            handle.AudioKey,
            handle: null,
            "gf.audio.adapter.unavailable",
            "No concrete audio adapter is registered for this audio handle.",
            elapsed);
    }

    /// <summary>Creates an unsupported stop result.</summary>
    public static AudioStopResult Unsupported(AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioStopResult(
            AudioStopStatus.Unsupported,
            handle.AudioKey,
            handle: null,
            "gf.audio.command.unsupported",
            "The active audio service does not support this command.",
            elapsed);
    }

    private static void ValidateInvariants(
        AudioStopStatus status,
        string audioKey,
        AudioHandle? handle,
        string? errorCode)
    {
        if (status == AudioStopStatus.Stopped)
        {
            if (handle is null)
            {
                throw new ArgumentException("Successful audio stop results must include a handle.", nameof(handle));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful audio stop results cannot include an error code.", nameof(errorCode));
            }

            EnsureHandleMatchesRequest(audioKey, handle);
            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed audio stop results must include a stable error code.", nameof(errorCode));
        }

        if (handle is not null)
        {
            throw new ArgumentException("Failed audio stop results cannot include a handle.", nameof(handle));
        }
    }

    private static void EnsureHandleMatchesRequest(string audioKey, AudioHandle handle)
    {
        if (!GameFrameworkAtGodot.Core.AudioKey.TryNormalize(audioKey, out var normalizedKey) || normalizedKey != handle.AudioKey)
        {
            throw new ArgumentException("Audio stop result handle must match the requested audio key.", nameof(audioKey));
        }
    }
}
