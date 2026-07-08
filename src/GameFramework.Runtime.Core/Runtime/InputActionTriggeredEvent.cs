namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for high-level input action triggers.
/// </summary>
public sealed record InputActionTriggeredEvent(
    string ActionKey,
    InputDeviceFamily DeviceFamily,
    float Strength);
