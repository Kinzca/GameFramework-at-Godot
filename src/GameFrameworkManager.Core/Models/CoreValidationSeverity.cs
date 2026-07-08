namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable finding severity values for Core validation output.
/// </summary>
public enum CoreValidationSeverity
{
    /// <summary>Informational finding.</summary>
    Info,

    /// <summary>Non-blocking warning finding.</summary>
    Warning,

    /// <summary>Error finding; inspect BlocksCoreBoot to determine boot impact.</summary>
    Error
}
