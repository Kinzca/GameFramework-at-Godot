namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable Core-owned settings keys and defaults for framework audio groups.
/// </summary>
public static class AudioSettingsKeys
{
    /// <summary>Default normalized volume used when no setting exists or a setting is invalid.</summary>
    public const float DefaultVolume = 1f;

    /// <summary>Default mute value used when no setting exists or a setting is invalid.</summary>
    public const bool DefaultMuted = false;

    private static readonly AudioGroup[] Groups =
    [
        AudioGroup.Master,
        AudioGroup.Music,
        AudioGroup.Sfx,
        AudioGroup.Ui,
        AudioGroup.Ambience,
        AudioGroup.Voice
    ];
    private static readonly IReadOnlyList<AudioGroup> ReadOnlyGroups = Array.AsReadOnly(Groups);

    /// <summary>Gets the framework audio groups with persisted settings in deterministic order.</summary>
    public static IReadOnlyList<AudioGroup> DefaultGroups => ReadOnlyGroups;

    /// <summary>Gets the stable volume setting key for an audio group.</summary>
    public static string VolumeKey(AudioGroup group)
    {
        return "audio." + Segment(group) + "_volume";
    }

    /// <summary>Gets the stable mute setting key for an audio group.</summary>
    public static string MutedKey(AudioGroup group)
    {
        return "audio." + Segment(group) + "_muted";
    }

    private static string Segment(AudioGroup group)
    {
        return group switch
        {
            AudioGroup.Master => "master",
            AudioGroup.Music => "music",
            AudioGroup.Sfx => "sfx",
            AudioGroup.Ui => "ui",
            AudioGroup.Ambience => "ambience",
            AudioGroup.Voice => "voice",
            _ => throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.")
        };
    }
}
