namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain value shape for runtime debug panel rows.
/// </summary>
public enum RuntimeDebugPanelValueKind
{
    /// <summary>Human-readable text.</summary>
    Text,

    /// <summary>Numeric text that was formatted before the UI layer.</summary>
    Number,

    /// <summary>Boolean text that was formatted before the UI layer.</summary>
    Boolean,

    /// <summary>UTC timestamp text that was formatted before the UI layer.</summary>
    Timestamp,

    /// <summary>Duration text that was formatted before the UI layer.</summary>
    Duration,

    /// <summary>Status text that was formatted before the UI layer.</summary>
    Status,

    /// <summary>Count text that was formatted before the UI layer.</summary>
    Count,

    /// <summary>A sensitive value that has been replaced before UI rendering.</summary>
    Redacted
}
