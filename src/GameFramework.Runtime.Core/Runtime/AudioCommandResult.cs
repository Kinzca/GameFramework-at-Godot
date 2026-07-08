namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by audio commands.
/// </summary>
public sealed record AudioCommandResult
{
    /// <summary>Creates an audio command result.</summary>
    public AudioCommandResult(
        AudioCommand command,
        AudioCommandStatus status,
        AudioHandle? handle,
        AudioGroup? group,
        float? volume,
        bool? muted,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(command))
        {
            throw new ArgumentOutOfRangeException(nameof(command), "Audio command must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Audio command status must be defined.");
        }

        if (group is not null && !Enum.IsDefined(group.Value))
        {
            throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.");
        }

        if (volume is not null && (float.IsNaN(volume.Value) || volume.Value < 0f || volume.Value > 1f))
        {
            throw new ArgumentOutOfRangeException(nameof(volume), "Audio volume must be in the 0..1 range.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateInvariants(command, status, handle, group, volume, muted, errorCode);

        Command = command;
        Status = status;
        Handle = handle;
        Group = group;
        Volume = volume;
        Muted = muted;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the command that was requested.</summary>
    public AudioCommand Command { get; }

    /// <summary>Gets the command status.</summary>
    public AudioCommandStatus Status { get; }

    /// <summary>Gets whether the command was applied.</summary>
    public bool Succeeded => Status == AudioCommandStatus.Applied;

    /// <summary>Gets the target handle when relevant.</summary>
    public AudioHandle? Handle { get; }

    /// <summary>Gets the target audio group when relevant.</summary>
    public AudioGroup? Group { get; }

    /// <summary>Gets the requested volume when relevant.</summary>
    public float? Volume { get; }

    /// <summary>Gets the requested mute state when relevant.</summary>
    public bool? Muted { get; }

    /// <summary>Gets the stable diagnostic code when the operation failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates an applied command result.</summary>
    public static AudioCommandResult Applied(
        AudioCommand command,
        AudioHandle? handle,
        AudioGroup? group,
        float? volume,
        bool? muted,
        TimeSpan elapsed)
    {
        return new AudioCommandResult(
            command,
            AudioCommandStatus.Applied,
            handle,
            group,
            volume,
            muted,
            errorCode: null,
            "Audio command applied.",
            elapsed);
    }

    /// <summary>Creates an unknown-handle command result.</summary>
    public static AudioCommandResult UnknownHandle(AudioCommand command, AudioHandle handle, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(handle);
        return new AudioCommandResult(
            command,
            AudioCommandStatus.UnknownHandle,
            handle: null,
            group: handle.Group,
            volume: null,
            muted: null,
            "gf.audio.handle.unknown",
            "Audio handle is not known by the active audio service.",
            elapsed);
    }

    /// <summary>Creates a fallback command result.</summary>
    public static AudioCommandResult Fallback(
        AudioCommand command,
        AudioGroup? group,
        float? volume,
        bool? muted,
        TimeSpan elapsed)
    {
        return new AudioCommandResult(
            command,
            AudioCommandStatus.Fallback,
            handle: null,
            group,
            volume,
            muted,
            "gf.audio.adapter.unavailable",
            "No concrete audio adapter is registered for this command.",
            elapsed);
    }

    /// <summary>Creates an invalid-group command result.</summary>
    public static AudioCommandResult InvalidGroup(AudioCommand command, TimeSpan elapsed)
    {
        return new AudioCommandResult(
            command,
            AudioCommandStatus.InvalidGroup,
            handle: null,
            group: null,
            volume: null,
            muted: null,
            "gf.audio.group.invalid",
            "Audio group is invalid.",
            elapsed);
    }

    /// <summary>Creates an invalid-value command result.</summary>
    public static AudioCommandResult InvalidValue(AudioCommand command, AudioGroup group, float volume, TimeSpan elapsed)
    {
        var sanitizedVolume = float.IsNaN(volume) ? 0f : Math.Clamp(volume, 0f, 1f);
        return new AudioCommandResult(
            command,
            AudioCommandStatus.InvalidValue,
            handle: null,
            group,
            sanitizedVolume,
            muted: null,
            "gf.audio.volume.invalid",
            "Audio command value is invalid.",
            elapsed);
    }

    /// <summary>Creates an unsupported command result.</summary>
    public static AudioCommandResult Unsupported(AudioCommand command, AudioHandle? handle, AudioGroup? group, TimeSpan elapsed)
    {
        return new AudioCommandResult(
            command,
            AudioCommandStatus.Unsupported,
            handle: null,
            group: group ?? handle?.Group,
            volume: null,
            muted: null,
            "gf.audio.command.unsupported",
            "The active audio service does not support this command.",
            elapsed);
    }

    private static void ValidateInvariants(
        AudioCommand command,
        AudioCommandStatus status,
        AudioHandle? handle,
        AudioGroup? group,
        float? volume,
        bool? muted,
        string? errorCode)
    {
        if (status == AudioCommandStatus.Applied)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful audio command results cannot include an error code.", nameof(errorCode));
            }

            ValidateAppliedCommand(command, handle, group, volume, muted);
            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed audio command results must include a stable error code.", nameof(errorCode));
        }

        if (handle is not null)
        {
            throw new ArgumentException("Failed audio command results cannot include a handle.", nameof(handle));
        }
    }

    private static void ValidateAppliedCommand(
        AudioCommand command,
        AudioHandle? handle,
        AudioGroup? group,
        float? volume,
        bool? muted)
    {
        switch (command)
        {
            case AudioCommand.Pause:
            case AudioCommand.Resume:
                if (handle is null)
                {
                    throw new ArgumentException("Applied pause/resume commands must include a playback handle.", nameof(handle));
                }

                if (group is not null && group != handle.Group)
                {
                    throw new ArgumentException("Applied pause/resume command group must match the playback handle group.", nameof(group));
                }

                if (volume is not null || muted is not null)
                {
                    throw new ArgumentException("Applied pause/resume commands cannot include volume or mute values.", volume is not null ? nameof(volume) : nameof(muted));
                }

                break;
            case AudioCommand.SetVolume:
                if (handle is not null)
                {
                    throw new ArgumentException("Applied set-volume commands cannot include a playback handle.", nameof(handle));
                }

                if (group is null)
                {
                    throw new ArgumentException("Applied set-volume commands must include an audio group.", nameof(group));
                }

                if (volume is null)
                {
                    throw new ArgumentException("Applied set-volume commands must include a volume value.", nameof(volume));
                }

                if (muted is not null)
                {
                    throw new ArgumentException("Applied set-volume commands cannot include a mute value.", nameof(muted));
                }

                break;
            case AudioCommand.SetMuted:
                if (handle is not null)
                {
                    throw new ArgumentException("Applied set-muted commands cannot include a playback handle.", nameof(handle));
                }

                if (group is null)
                {
                    throw new ArgumentException("Applied set-muted commands must include an audio group.", nameof(group));
                }

                if (muted is null)
                {
                    throw new ArgumentException("Applied set-muted commands must include a mute value.", nameof(muted));
                }

                if (volume is not null)
                {
                    throw new ArgumentException("Applied set-muted commands cannot include a volume value.", nameof(volume));
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(command), "Audio command must be defined.");
        }
    }
}
