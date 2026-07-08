namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Severity level for bootstrap diagnostics emitted before the full diagnostics service exists.
/// </summary>
public enum FrameworkDiagnosticSeverity
{
    /// <summary>Low-volume diagnostic detail used only for explicit debug capture.</summary>
    Trace,

    /// <summary>Informational lifecycle note.</summary>
    Info,

    /// <summary>Recoverable invalid usage or degraded state.</summary>
    Warning,

    /// <summary>Framework lifecycle failure or invalid state transition.</summary>
    Error,

    /// <summary>Critical framework failure that prevents or invalidates Core readiness.</summary>
    Critical
}
