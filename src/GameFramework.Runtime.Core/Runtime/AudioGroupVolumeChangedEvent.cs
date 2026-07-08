namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published after an audio group volume value changes.
/// </summary>
public sealed record AudioGroupVolumeChangedEvent(
    AudioGroup Group,
    float NormalizedVolume,
    bool Muted,
    AudioSettingsChangeSource Source,
    AudioCommandStatus Status);
