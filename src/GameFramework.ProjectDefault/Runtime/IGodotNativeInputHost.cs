using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local host for Godot-native Input and InputMap reads.
/// </summary>
public interface IGodotNativeInputHost
{
    /// <summary>Gets a stable host name for diagnostics and evidence.</summary>
    string HostName { get; }

    /// <summary>Gets the current device family observed by the host.</summary>
    InputDeviceFamily CurrentDeviceFamily { get; }

    /// <summary>Returns whether the adapter-local Godot InputMap action exists.</summary>
    bool HasAction(string godotActionName);

    /// <summary>Reads one Godot InputMap action into a plain host action state.</summary>
    GodotNativeInputHostActionState ReadAction(string godotActionName);
}

/// <summary>
/// Plain state returned by the adapter-local Godot input host.
/// </summary>
public sealed record GodotNativeInputHostActionState
{
    /// <summary>Creates a host action state.</summary>
    public GodotNativeInputHostActionState(
        bool pressed,
        bool pressedThisFrame,
        bool releasedThisFrame,
        float strength)
    {
        if (float.IsNaN(strength) || strength < 0f || strength > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(strength), "Input host strength must be finite and normalized.");
        }

        Pressed = pressed;
        PressedThisFrame = pressedThisFrame;
        ReleasedThisFrame = releasedThisFrame;
        Strength = strength;
    }

    /// <summary>Gets whether the host action is pressed.</summary>
    public bool Pressed { get; }

    /// <summary>Gets whether the host action was pressed in this frame.</summary>
    public bool PressedThisFrame { get; }

    /// <summary>Gets whether the host action was released in this frame.</summary>
    public bool ReleasedThisFrame { get; }

    /// <summary>Gets the normalized host action strength.</summary>
    public float Strength { get; }
}
