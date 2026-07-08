using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot-native host that reads Input and InputMap through Godot 4.7 APIs.
/// </summary>
public sealed class GodotNativeInputHost : IGodotNativeInputHost
{
    /// <inheritdoc />
    public string HostName => "godot.input";

    /// <inheritdoc />
    public InputDeviceFamily CurrentDeviceFamily =>
        Input.GetConnectedJoypads().Count > 0
            ? InputDeviceFamily.Gamepad
            : InputDeviceFamily.KeyboardMouse;

    /// <inheritdoc />
    public bool HasAction(string godotActionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(godotActionName);
        return InputMap.HasAction(new StringName(godotActionName.Trim()));
    }

    /// <inheritdoc />
    public GodotNativeInputHostActionState ReadAction(string godotActionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(godotActionName);
        var actionName = new StringName(godotActionName.Trim());
        return new GodotNativeInputHostActionState(
            Input.IsActionPressed(actionName),
            Input.IsActionJustPressed(actionName),
            Input.IsActionJustReleased(actionName),
            Math.Clamp(Input.GetActionStrength(actionName), 0f, 1f));
    }
}
