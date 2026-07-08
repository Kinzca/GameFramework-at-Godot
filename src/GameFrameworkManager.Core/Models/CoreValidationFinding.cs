namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Plain, sanitized validation finding with stable ids and actionable guidance.
/// </summary>
public sealed class CoreValidationFinding
{
    /// <summary>Stable finding id, for example gf.boot.missing_autoload.</summary>
    public string Id { get; init; } = "";

    /// <summary>Stable system id, for example GF-BOOT or GF-EDITOR.</summary>
    public string SystemId { get; init; } = "";

    /// <summary>Finding severity.</summary>
    public CoreValidationSeverity Severity { get; init; }

    /// <summary>Report section that owns this finding.</summary>
    public CoreValidationSection Section { get; init; }

    /// <summary>Human-readable sanitized message.</summary>
    public string Message { get; init; } = "";

    /// <summary>Human-readable sanitized next action.</summary>
    public string Action { get; init; } = "";

    /// <summary>True when this finding prevents Core bootability.</summary>
    public bool BlocksCoreBoot { get; init; }

    /// <summary>Sanitized plain string context values.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
