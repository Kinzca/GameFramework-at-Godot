namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local status returned by a FairyGUI UIForm host operation.
/// </summary>
public enum FairyGuiUiFormSurfaceStatus
{
    /// <summary>The host opened a UIForm surface.</summary>
    Opened,

    /// <summary>The host closed a UIForm surface.</summary>
    Closed,

    /// <summary>The FairyGUI plugin/runtime is unavailable.</summary>
    PluginUnavailable,

    /// <summary>The requested FairyGUI package is missing.</summary>
    MissingPackage,

    /// <summary>The requested FairyGUI component is missing.</summary>
    MissingComponent,

    /// <summary>The generated binding metadata does not match the runtime component.</summary>
    BindingMismatch,

    /// <summary>The host does not own the requested UIForm instance.</summary>
    UnknownInstance,

    /// <summary>The host failed for another adapter-local reason.</summary>
    Failed
}
