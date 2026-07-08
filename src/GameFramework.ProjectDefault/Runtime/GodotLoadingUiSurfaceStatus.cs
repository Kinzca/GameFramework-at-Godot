namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local status for Godot Loading UI host operations.
/// </summary>
public enum GodotLoadingUiSurfaceStatus
{
    /// <summary>The concrete UI surface opened.</summary>
    Opened,

    /// <summary>The concrete UI surface received a status snapshot.</summary>
    Bound,

    /// <summary>The concrete UI surface closed.</summary>
    Closed,

    /// <summary>The loaded resource cannot be rendered as a Loading UI surface.</summary>
    InvalidResource,

    /// <summary>The requested framework handle is not owned by the host.</summary>
    UnknownInstance,

    /// <summary>The host operation failed for an adapter-local reason.</summary>
    Failed
}
