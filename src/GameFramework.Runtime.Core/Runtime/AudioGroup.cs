namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level audio group.
/// </summary>
public enum AudioGroup
{
    /// <summary>Master group applied to all audio.</summary>
    Master = 0,

    /// <summary>Background music group.</summary>
    Music = 1,

    /// <summary>Sound effect group.</summary>
    Sfx = 2,

    /// <summary>User interface sound group.</summary>
    Ui = 3,

    /// <summary>Ambient sound group.</summary>
    Ambience = 4,

    /// <summary>Voice or narration sound group.</summary>
    Voice = 5
}
