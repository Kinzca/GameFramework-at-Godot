namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain snapshot of a framework audio group's mutable user settings.
/// </summary>
public sealed record AudioGroupState
{
    /// <summary>Creates an audio group state snapshot.</summary>
    public AudioGroupState(
        AudioGroup group,
        float normalizedVolume,
        bool muted,
        string volumeSettingKey,
        string mutedSettingKey)
    {
        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), "Audio group must be defined.");
        }

        if (float.IsNaN(normalizedVolume) || normalizedVolume < 0f || normalizedVolume > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(normalizedVolume), "Audio volume must be in the 0..1 range.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(volumeSettingKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(mutedSettingKey);

        Group = group;
        NormalizedVolume = normalizedVolume;
        Muted = muted;
        VolumeSettingKey = volumeSettingKey.Trim();
        MutedSettingKey = mutedSettingKey.Trim();
    }

    /// <summary>Gets the framework audio group.</summary>
    public AudioGroup Group { get; }

    /// <summary>Gets the normalized group volume.</summary>
    public float NormalizedVolume { get; }

    /// <summary>Gets whether the group is muted.</summary>
    public bool Muted { get; }

    /// <summary>Gets the stable settings key used for the volume value.</summary>
    public string VolumeSettingKey { get; }

    /// <summary>Gets the stable settings key used for the mute value.</summary>
    public string MutedSettingKey { get; }
}
