namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level audio command.
/// </summary>
public enum AudioCommand
{
    /// <summary>Pause a playback handle.</summary>
    Pause = 0,

    /// <summary>Resume a playback handle.</summary>
    Resume = 1,

    /// <summary>Set a group volume.</summary>
    SetVolume = 2,

    /// <summary>Set a group mute state.</summary>
    SetMuted = 3
}
