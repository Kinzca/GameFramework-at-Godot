namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes whether network requests are handled by fallback or concrete adapter behavior.
/// </summary>
public enum NetworkRequestFallbackStatus
{
    /// <summary>A Core fallback is active and no live network request adapter is registered.</summary>
    FallbackActive,

    /// <summary>A concrete request adapter is active behind the Core contract.</summary>
    ConcreteAdapter
}
