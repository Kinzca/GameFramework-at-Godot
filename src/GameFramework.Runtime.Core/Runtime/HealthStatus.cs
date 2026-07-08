namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Summarizes framework readiness for tests, tooling, and future debug surfaces.
/// </summary>
public enum HealthStatus
{
    /// <summary>All executed checks passed and no blocking diagnostics are present.</summary>
    Healthy,

    /// <summary>The framework can continue, but one or more checks or diagnostics need attention.</summary>
    Degraded,

    /// <summary>A blocking diagnostic or failed reporter result prevents readiness.</summary>
    Failed,

    /// <summary>Readiness cannot be determined from the currently registered reporters.</summary>
    Unknown
}
