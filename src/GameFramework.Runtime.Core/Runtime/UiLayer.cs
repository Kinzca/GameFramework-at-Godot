namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Framework-level UI ordering intent.
/// </summary>
public enum UiLayer
{
    /// <summary>Background presentation below interactive screens.</summary>
    Background,

    /// <summary>Heads-up display presentation.</summary>
    Hud,

    /// <summary>Primary screen presentation.</summary>
    Screen,

    /// <summary>Popup presentation above primary screens.</summary>
    Popup,

    /// <summary>Overlay presentation above transient surfaces.</summary>
    Overlay,

    /// <summary>Startup or transition loading presentation.</summary>
    Loading
}
