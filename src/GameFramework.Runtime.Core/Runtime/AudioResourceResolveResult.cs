namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result for resolving an audio key to a GF-RESOURCE key.
/// </summary>
public sealed record AudioResourceResolveResult
{
    private AudioResourceResolveResult(
        AudioResourceResolveStatus status,
        string audioKey,
        string? resourceKey,
        AudioGroup? group,
        string? expectedResourceType,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported audio resource resolve status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        AudioKey = string.IsNullOrWhiteSpace(audioKey) ? string.Empty : audioKey.Trim();
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? null : resourceKey.Trim();
        Group = group;
        ExpectedResourceType = string.IsNullOrWhiteSpace(expectedResourceType) ? null : expectedResourceType.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether resolution succeeded.</summary>
    public bool Succeeded => Status == AudioResourceResolveStatus.Resolved;

    /// <summary>Gets the resolution status.</summary>
    public AudioResourceResolveStatus Status { get; }

    /// <summary>Gets the normalized audio key or a redacted placeholder.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the resolved GF-RESOURCE key when available.</summary>
    public string? ResourceKey { get; }

    /// <summary>Gets the declared audio group when available.</summary>
    public AudioGroup? Group { get; }

    /// <summary>Gets the expected resource type label when available.</summary>
    public string? ExpectedResourceType { get; }

    /// <summary>Gets a stable diagnostic code when resolution failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful audio resource resolution result.</summary>
    public static AudioResourceResolveResult Resolved(AudioResourceDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new AudioResourceResolveResult(
            AudioResourceResolveStatus.Resolved,
            definition.AudioKey,
            definition.ResourceKey,
            definition.Group,
            definition.ExpectedResourceType,
            errorCode: null,
            "Audio key resolved to a resource key.");
    }

    /// <summary>Creates a malformed audio key result.</summary>
    public static AudioResourceResolveResult Invalid(string? audioKey)
    {
        return new AudioResourceResolveResult(
            AudioResourceResolveStatus.InvalidAudioKey,
            string.IsNullOrWhiteSpace(audioKey) ? string.Empty : "[redacted]",
            resourceKey: null,
            group: null,
            expectedResourceType: null,
            "gf.audio.key.invalid",
            "Audio key is empty or malformed.");
    }

    /// <summary>Creates an unknown audio key result.</summary>
    public static AudioResourceResolveResult Unknown(string audioKey)
    {
        return new AudioResourceResolveResult(
            AudioResourceResolveStatus.UnknownAudioKey,
            GameFrameworkAtGodot.Core.AudioKey.Require(audioKey),
            resourceKey: null,
            group: null,
            expectedResourceType: null,
            "gf.audio.key.unknown",
            "Audio key is not declared in the active audio resource catalog.");
    }

    /// <summary>Creates a group mismatch result.</summary>
    public static AudioResourceResolveResult GroupMismatch(AudioResourceDefinition definition, AudioGroup requestedGroup)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!Enum.IsDefined(requestedGroup))
        {
            throw new ArgumentOutOfRangeException(nameof(requestedGroup), requestedGroup, "Audio group must be defined.");
        }

        return new AudioResourceResolveResult(
            AudioResourceResolveStatus.GroupMismatch,
            definition.AudioKey,
            definition.ResourceKey,
            definition.Group,
            definition.ExpectedResourceType,
            "gf.audio.group.mismatch",
            $"Audio key is declared for {definition.Group}, not {requestedGroup}.");
    }
}
