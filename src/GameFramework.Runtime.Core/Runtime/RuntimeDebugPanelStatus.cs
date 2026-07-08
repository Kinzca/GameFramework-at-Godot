namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Presentation-neutral state for a runtime debug panel section or row.
/// </summary>
public enum RuntimeDebugPanelStatus
{
    /// <summary>The item is supported and may be shown.</summary>
    Visible,

    /// <summary>The item is intentionally hidden by configuration or policy.</summary>
    Hidden,

    /// <summary>The item is not supported by the active runtime boundary.</summary>
    Unsupported,

    /// <summary>The item is available but reports warnings or partial data.</summary>
    Degraded,

    /// <summary>The item failed to capture or cannot provide trustworthy data.</summary>
    Failed,

    /// <summary>The item is disabled by release-build policy.</summary>
    ReleaseDisabled
}
