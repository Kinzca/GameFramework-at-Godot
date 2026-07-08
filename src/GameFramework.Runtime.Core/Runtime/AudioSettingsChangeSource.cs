namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Identifies what caused an audio group setting change.
/// </summary>
public enum AudioSettingsChangeSource
{
    /// <summary>The change came from an audio command such as SetVolume or SetMuted.</summary>
    Command = 0,

    /// <summary>The change came from settings recovery during audio initialization.</summary>
    SettingsRecovery = 1
}
