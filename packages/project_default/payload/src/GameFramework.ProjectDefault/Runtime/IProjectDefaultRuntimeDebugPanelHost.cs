using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Adapter-local host that renders read-only GF-DEBUG reports in Project Default.
/// </summary>
public interface IProjectDefaultRuntimeDebugPanelHost
{
    /// <summary>Gets a stable host id for diagnostics and evidence.</summary>
    string HostName { get; }

    /// <summary>Gets the count of adapter-owned active panel surfaces.</summary>
    int ActivePanelCount { get; }

    /// <summary>Opens and renders a new panel surface.</summary>
    Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
        Guid panelId,
        string panelTitle,
        RuntimeDebugPanelReport report,
        CancellationToken cancellationToken);

    /// <summary>Refreshes an existing panel surface with a fresh report.</summary>
    Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
        Guid panelId,
        RuntimeDebugPanelReport report,
        CancellationToken cancellationToken);

    /// <summary>Closes an existing panel surface.</summary>
    Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken);

    /// <summary>Closes every adapter-owned panel surface.</summary>
    Task ShutdownAsync(CancellationToken cancellationToken);
}
