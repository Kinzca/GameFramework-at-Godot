namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for input device family changes.
/// </summary>
public sealed record InputDeviceChangedEvent(
    InputDeviceFamily PreviousDeviceFamily,
    InputDeviceFamily CurrentDeviceFamily);
