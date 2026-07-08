namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Diagnostic redaction outcome for GF-NETWORK contexts.
/// </summary>
public enum NetworkDiagnosticRedactionStatus
{
    /// <summary>The redaction state has not been evaluated.</summary>
    Unknown = 0,

    /// <summary>No sensitive fields were found.</summary>
    Clear = 1,

    /// <summary>Sensitive fields were replaced with a stable redacted marker.</summary>
    Redacted = 2,

    /// <summary>Sensitive fields were found in a context that must be rejected.</summary>
    Rejected = 3
}
