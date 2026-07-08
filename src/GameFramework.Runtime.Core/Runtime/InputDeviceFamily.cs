namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain framework-facing input device family.
/// </summary>
public enum InputDeviceFamily
{
    /// <summary>No concrete input device is known.</summary>
    Unknown = 0,

    /// <summary>Keyboard and mouse input.</summary>
    KeyboardMouse = 1,

    /// <summary>Gamepad or controller input.</summary>
    Gamepad = 2,

    /// <summary>Touch input.</summary>
    Touch = 3
}
