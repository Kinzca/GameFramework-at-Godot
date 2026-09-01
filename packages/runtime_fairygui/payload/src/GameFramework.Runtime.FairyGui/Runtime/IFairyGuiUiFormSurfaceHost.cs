using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Adapter-local host boundary for concrete FairyGUI UIForm runtime operations.
/// </summary>
public interface IFairyGuiUiFormSurfaceHost
{
    /// <summary>Gets a stable host name for diagnostics and evidence.</summary>
    string HostName { get; }

    /// <summary>Gets the number of active concrete FairyGUI UIForm surfaces owned by the host.</summary>
    int ActiveSurfaceCount { get; }

    /// <summary>Opens a concrete FairyGUI UIForm surface.</summary>
    Task<FairyGuiUiFormSurfaceResult> OpenAsync(
        FairyGuiUiFormSurfaceRequest request,
        CancellationToken cancellationToken);

    /// <summary>Closes a concrete FairyGUI UIForm surface.</summary>
    Task<FairyGuiUiFormSurfaceResult> CloseAsync(
        UiHandle handle,
        CancellationToken cancellationToken);

    /// <summary>Releases all host-owned FairyGUI UIForm surfaces and signal connections.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}
