namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status values for UI open operations.
/// </summary>
public enum UiOpenStatus
{
    /// <summary>The UI surface opened successfully.</summary>
    Opened,

    /// <summary>The requested key is not a valid stable UI key.</summary>
    InvalidKey,

    /// <summary>The requested UI key is already open and duplicates were not allowed.</summary>
    AlreadyOpen,

    /// <summary>No concrete UI adapter is available for the requested UI key.</summary>
    AdapterUnavailable,

    /// <summary>The operation was canceled before completion.</summary>
    Canceled,

    /// <summary>The operation failed for a non-key, non-adapter reason.</summary>
    Failed
}
