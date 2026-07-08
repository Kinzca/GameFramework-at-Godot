using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local host boundary for opening, binding, and closing the Godot-native Loading UI surface.
/// </summary>
public interface IGodotLoadingUiSurfaceHost
{
    /// <summary>Gets a stable host name for diagnostics and evidence.</summary>
    string HostName { get; }

    /// <summary>Gets the number of adapter-owned active UI/signal connections.</summary>
    int ActiveConnectionCount { get; }

    /// <summary>Opens the concrete Loading UI surface for a framework handle.</summary>
    Task<GodotLoadingUiSurfaceResult> OpenAsync(
        UiHandle handle,
        object loadedResource,
        CancellationToken cancellationToken);

    /// <summary>Binds a plain loading status snapshot to the concrete UI surface.</summary>
    Task<GodotLoadingUiSurfaceResult> BindStatusAsync(
        UiHandle handle,
        GodotLoadingUiStatusSnapshot snapshot,
        CancellationToken cancellationToken);

    /// <summary>Closes a concrete Loading UI surface owned by the host.</summary>
    Task<GodotLoadingUiSurfaceResult> CloseAsync(
        UiHandle handle,
        CancellationToken cancellationToken);

    /// <summary>Releases all host-owned UI surfaces and signal connections.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}
