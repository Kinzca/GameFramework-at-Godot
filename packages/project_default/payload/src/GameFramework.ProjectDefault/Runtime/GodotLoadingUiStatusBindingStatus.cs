namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain status for binding Project Default loading state to a Godot-native UI surface.
/// </summary>
public enum GodotLoadingUiStatusBindingStatus
{
    /// <summary>The status snapshot was bound to the UI surface.</summary>
    Bound,

    /// <summary>The requested UI handle is not owned by the adapter.</summary>
    UnknownHandle,

    /// <summary>The host rejected the status binding request.</summary>
    Failed
}
