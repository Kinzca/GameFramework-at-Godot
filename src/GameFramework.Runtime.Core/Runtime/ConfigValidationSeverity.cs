namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Severity for generated configuration validation issues.
/// </summary>
public enum ConfigValidationSeverity
{
    /// <summary>Informational validation note.</summary>
    Info,

    /// <summary>Recoverable validation warning.</summary>
    Warning,

    /// <summary>Validation error that prevents the affected config path from being used.</summary>
    Error
}
