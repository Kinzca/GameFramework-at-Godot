namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Severity for a version compatibility issue.
/// </summary>
public enum VersionCompatibilitySeverity
{
    /// <summary>Informational issue that does not affect runtime behavior.</summary>
    Info = 0,

    /// <summary>Warning issue that may degrade diagnostics or release evidence.</summary>
    Warning = 1,

    /// <summary>Error issue that blocks the checked compatibility boundary.</summary>
    Error = 2,

    /// <summary>Critical issue that can block boot or release validation.</summary>
    Critical = 3
}
