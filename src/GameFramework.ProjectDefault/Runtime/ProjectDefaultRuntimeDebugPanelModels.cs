using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Result state for Project Default runtime debug panel adapter operations.
/// </summary>
public enum ProjectDefaultRuntimeDebugPanelOperationStatus
{
    /// <summary>The panel is disabled by Project Default options.</summary>
    Disabled,

    /// <summary>The panel was opened and rendered.</summary>
    Opened,

    /// <summary>The panel was already open.</summary>
    AlreadyOpen,

    /// <summary>The open panel was refreshed with a new read-only report.</summary>
    Refreshed,

    /// <summary>The panel was closed.</summary>
    Closed,

    /// <summary>The requested panel operation requires an open panel.</summary>
    NotOpen,

    /// <summary>The panel operation failed.</summary>
    Failed
}

/// <summary>
/// Result state for the adapter-local host that renders a runtime debug panel.
/// </summary>
public enum ProjectDefaultRuntimeDebugPanelHostStatus
{
    /// <summary>The host opened a panel surface.</summary>
    Opened,

    /// <summary>The host refreshed an existing panel surface.</summary>
    Refreshed,

    /// <summary>The host closed an existing panel surface.</summary>
    Closed,

    /// <summary>The host could not find the requested panel surface.</summary>
    UnknownPanel,

    /// <summary>The host failed to render or mutate the adapter-owned panel surface.</summary>
    Failed
}

/// <summary>
/// Local-development options for the Project Default runtime debug panel adapter.
/// </summary>
public sealed record ProjectDefaultRuntimeDebugPanelOptions
{
    /// <summary>Creates local-development runtime debug panel options.</summary>
    public ProjectDefaultRuntimeDebugPanelOptions(
        bool enabled = true,
        string? panelTitle = null,
        VersionBuildMode buildMode = VersionBuildMode.Development,
        bool allowReleaseDebugPanel = false)
    {
        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Version build mode must be defined.");
        }

        Enabled = enabled;
        PanelTitle = string.IsNullOrWhiteSpace(panelTitle)
            ? "GameFramework Runtime Debug"
            : panelTitle.Trim();
        BuildMode = buildMode;
        AllowReleaseDebugPanel = allowReleaseDebugPanel;
    }

    /// <summary>Whether the Project Default runtime debug panel can open.</summary>
    public bool Enabled { get; }

    /// <summary>Display title used by host implementations.</summary>
    public string PanelTitle { get; }

    /// <summary>Build mode used for release-gating the debug panel surface.</summary>
    public VersionBuildMode BuildMode { get; }

    /// <summary>Whether a controlled release build may expose the panel.</summary>
    public bool AllowReleaseDebugPanel { get; }
}

/// <summary>
/// Result returned by Project Default runtime debug panel host operations.
/// </summary>
public sealed record ProjectDefaultRuntimeDebugPanelHostResult
{
    /// <summary>Creates a host result.</summary>
    public ProjectDefaultRuntimeDebugPanelHostResult(
        ProjectDefaultRuntimeDebugPanelHostStatus status,
        string? errorCode = null,
        string? message = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Runtime debug panel host status must be defined.");
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? string.Empty : errorCode.Trim();
        Message = string.IsNullOrWhiteSpace(message) ? string.Empty : message.Trim();
    }

    /// <summary>Gets whether the host operation succeeded.</summary>
    public bool Succeeded => Status is
        ProjectDefaultRuntimeDebugPanelHostStatus.Opened or
        ProjectDefaultRuntimeDebugPanelHostStatus.Refreshed or
        ProjectDefaultRuntimeDebugPanelHostStatus.Closed;

    /// <summary>Host operation status.</summary>
    public ProjectDefaultRuntimeDebugPanelHostStatus Status { get; }

    /// <summary>Stable error code when the host operation failed.</summary>
    public string ErrorCode { get; }

    /// <summary>Display-ready host message.</summary>
    public string Message { get; }

    /// <summary>Creates an opened host result.</summary>
    public static ProjectDefaultRuntimeDebugPanelHostResult Opened()
    {
        return new ProjectDefaultRuntimeDebugPanelHostResult(ProjectDefaultRuntimeDebugPanelHostStatus.Opened);
    }

    /// <summary>Creates a refreshed host result.</summary>
    public static ProjectDefaultRuntimeDebugPanelHostResult Refreshed()
    {
        return new ProjectDefaultRuntimeDebugPanelHostResult(ProjectDefaultRuntimeDebugPanelHostStatus.Refreshed);
    }

    /// <summary>Creates a closed host result.</summary>
    public static ProjectDefaultRuntimeDebugPanelHostResult Closed()
    {
        return new ProjectDefaultRuntimeDebugPanelHostResult(ProjectDefaultRuntimeDebugPanelHostStatus.Closed);
    }

    /// <summary>Creates an unknown-panel host result.</summary>
    public static ProjectDefaultRuntimeDebugPanelHostResult UnknownPanel()
    {
        return new ProjectDefaultRuntimeDebugPanelHostResult(
            ProjectDefaultRuntimeDebugPanelHostStatus.UnknownPanel,
            "gf.debug.panel.host.unknown_panel",
            "Runtime debug panel host does not own the requested panel.");
    }

    /// <summary>Creates a failed host result.</summary>
    public static ProjectDefaultRuntimeDebugPanelHostResult Failed(string errorCode, string message)
    {
        return new ProjectDefaultRuntimeDebugPanelHostResult(
            ProjectDefaultRuntimeDebugPanelHostStatus.Failed,
            errorCode,
            message);
    }
}

/// <summary>
/// Result returned by Project Default runtime debug panel adapter operations.
/// </summary>
public sealed record ProjectDefaultRuntimeDebugPanelResult
{
    /// <summary>Creates an adapter operation result.</summary>
    public ProjectDefaultRuntimeDebugPanelResult(
        ProjectDefaultRuntimeDebugPanelOperationStatus status,
        Guid? panelId,
        RuntimeDebugPanelReport? report,
        string? errorCode = null,
        string? message = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Runtime debug panel operation status must be defined.");
        }

        Status = status;
        PanelId = panelId;
        Report = report;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? string.Empty : errorCode.Trim();
        Message = string.IsNullOrWhiteSpace(message) ? string.Empty : message.Trim();
    }

    /// <summary>Gets whether the adapter operation succeeded.</summary>
    public bool Succeeded => Status is
        ProjectDefaultRuntimeDebugPanelOperationStatus.Opened or
        ProjectDefaultRuntimeDebugPanelOperationStatus.AlreadyOpen or
        ProjectDefaultRuntimeDebugPanelOperationStatus.Refreshed or
        ProjectDefaultRuntimeDebugPanelOperationStatus.Closed;

    /// <summary>Adapter operation status.</summary>
    public ProjectDefaultRuntimeDebugPanelOperationStatus Status { get; }

    /// <summary>Stable panel id when an operation targets a panel instance.</summary>
    public Guid? PanelId { get; }

    /// <summary>Last read-only report rendered by the operation.</summary>
    public RuntimeDebugPanelReport? Report { get; }

    /// <summary>Stable error code when the operation failed or was disabled.</summary>
    public string ErrorCode { get; }

    /// <summary>Display-ready operation message.</summary>
    public string Message { get; }
}
