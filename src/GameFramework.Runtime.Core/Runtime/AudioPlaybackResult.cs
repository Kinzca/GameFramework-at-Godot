namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by audio playback operations.
/// </summary>
public sealed record AudioPlaybackResult
{
    private const string RedactedKey = "[redacted]";

    /// <summary>Creates an audio playback result.</summary>
    public AudioPlaybackResult(
        AudioPlaybackStatus status,
        string audioKey,
        AudioHandle? handle,
        AudioGroup group,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Audio playback status must be defined.");
        }

        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateInvariants(status, audioKey, handle, group, errorCode);

        Status = status;
        AudioKey = GameFrameworkAtGodot.Core.AudioKey.TryNormalize(audioKey, out var normalizedKey) ? normalizedKey : RedactedKey;
        Handle = handle;
        Group = group;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether playback started.</summary>
    public bool Succeeded => Status == AudioPlaybackStatus.Playing;

    /// <summary>Gets the operation status.</summary>
    public AudioPlaybackStatus Status { get; }

    /// <summary>Gets the normalized audio key or a redacted placeholder for invalid input.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the playback handle when playback started.</summary>
    public AudioHandle? Handle { get; }

    /// <summary>Gets the target framework audio group.</summary>
    public AudioGroup Group { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates a successful playback result.</summary>
    public static AudioPlaybackResult Playing(AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioPlaybackResult(
            AudioPlaybackStatus.Playing,
            handle.AudioKey,
            handle,
            handle.Group,
            errorCode: null,
            "Audio playback started.",
            elapsed);
    }

    /// <summary>Creates an invalid-key playback result.</summary>
    public static AudioPlaybackResult InvalidKey(string? audioKey, AudioGroup group, TimeSpan elapsed)
    {
        return new AudioPlaybackResult(
            AudioPlaybackStatus.InvalidKey,
            audioKey ?? string.Empty,
            handle: null,
            group,
            "gf.audio.key.invalid",
            "Audio key is invalid.",
            elapsed);
    }

    /// <summary>Creates a fallback playback result.</summary>
    public static AudioPlaybackResult Fallback(string audioKey, AudioGroup group, TimeSpan elapsed)
    {
        return new AudioPlaybackResult(
            AudioPlaybackStatus.Fallback,
            audioKey,
            handle: null,
            group,
            "gf.audio.adapter.unavailable",
            "No concrete audio adapter is registered for this audio key.",
            elapsed);
    }

    /// <summary>Creates a disabled playback result.</summary>
    public static AudioPlaybackResult Disabled(string audioKey, AudioGroup group, TimeSpan elapsed)
    {
        return new AudioPlaybackResult(
            AudioPlaybackStatus.Disabled,
            audioKey,
            handle: null,
            group,
            "gf.audio.disabled",
            "Audio playback is disabled by runtime policy.",
            elapsed);
    }

    /// <summary>Creates a failed playback result.</summary>
    public static AudioPlaybackResult Failed(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentNullException.ThrowIfNull(message);
        return new AudioPlaybackResult(AudioPlaybackStatus.Failed, audioKey, handle: null, group, errorCode, message, elapsed);
    }

    /// <summary>Creates an unknown-key playback result.</summary>
    public static AudioPlaybackResult UnknownKey(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.UnknownKey, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates an audio-group-mismatch playback result.</summary>
    public static AudioPlaybackResult GroupMismatch(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.GroupMismatch, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates an invalid-resource playback result.</summary>
    public static AudioPlaybackResult ResourceInvalid(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.ResourceInvalid, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates a resource-type-mismatch playback result.</summary>
    public static AudioPlaybackResult ResourceTypeMismatch(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.ResourceTypeMismatch, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates a disallowed-resource-load-mode playback result.</summary>
    public static AudioPlaybackResult ResourceLoadModeDisallowed(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.ResourceLoadModeDisallowed, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates a resource-load-failed playback result.</summary>
    public static AudioPlaybackResult ResourceLoadFailed(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.ResourceLoadFailed, audioKey, group, errorCode, message, elapsed);
    }

    /// <summary>Creates an adapter-failed playback result.</summary>
    public static AudioPlaybackResult AdapterFailed(string audioKey, AudioGroup group, string errorCode, string message, TimeSpan elapsed)
    {
        return FailedWithStatus(AudioPlaybackStatus.AdapterFailed, audioKey, group, errorCode, message, elapsed);
    }

    private static AudioPlaybackResult FailedWithStatus(
        AudioPlaybackStatus status,
        string audioKey,
        AudioGroup group,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        ArgumentNullException.ThrowIfNull(message);
        return new AudioPlaybackResult(status, audioKey, handle: null, group, errorCode, message, elapsed);
    }

    private static void ValidateInvariants(
        AudioPlaybackStatus status,
        string audioKey,
        AudioHandle? handle,
        AudioGroup group,
        string? errorCode)
    {
        if (status == AudioPlaybackStatus.Playing)
        {
            if (handle is null)
            {
                throw new ArgumentException("Successful audio playback results must include a handle.", nameof(handle));
            }

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful audio playback results cannot include an error code.", nameof(errorCode));
            }

            EnsureHandleMatchesRequest(audioKey, handle, group);
            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed audio playback results must include a stable error code.", nameof(errorCode));
        }

        if (handle is not null)
        {
            throw new ArgumentException("Failed audio playback results cannot include a handle.", nameof(handle));
        }
    }

    private static void EnsureHandleMatchesRequest(string audioKey, AudioHandle handle, AudioGroup group)
    {
        if (!GameFrameworkAtGodot.Core.AudioKey.TryNormalize(audioKey, out var normalizedKey) || normalizedKey != handle.AudioKey)
        {
            throw new ArgumentException("Audio playback result handle must match the requested audio key.", nameof(audioKey));
        }

        if (handle.Group != group)
        {
            throw new ArgumentException("Audio playback result handle group must match the result group.", nameof(group));
        }
    }
}
