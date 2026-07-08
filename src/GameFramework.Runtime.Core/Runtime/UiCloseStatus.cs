namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status values for UI close operations.
/// </summary>
public enum UiCloseStatus
{
    /// <summary>The UI surface closed successfully.</summary>
    Closed,

    /// <summary>The requested key is not a valid stable UI key.</summary>
    InvalidKey,

    /// <summary>The requested UI handle is not known by the service.</summary>
    UnknownHandle,

    /// <summary>No open UI surface was found for the requested key.</summary>
    NotOpen,

    /// <summary>No concrete UI adapter is available for the requested operation.</summary>
    AdapterUnavailable,

    /// <summary>The operation was canceled before completion.</summary>
    Canceled,

    /// <summary>The operation failed for a non-key, non-adapter reason.</summary>
    Failed
}
