namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event published after an audio group mute value changes.
/// </summary>
public sealed record AudioGroupMutedChangedEvent(
    AudioGroup Group,
    float NormalizedVolume,
    bool Muted,
    AudioSettingsChangeSource Source,
    AudioCommandStatus Status);
