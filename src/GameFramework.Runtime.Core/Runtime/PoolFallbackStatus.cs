namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Indicates whether the object-pool contract is backed by a real implementation.
/// </summary>
public enum PoolFallbackStatus
{
    /// <summary>Only the safe Core fallback boundary is registered.</summary>
    FallbackActive = 0,

    /// <summary>A concrete pool implementation has replaced the fallback boundary.</summary>
    ConcretePoolService = 1
}
