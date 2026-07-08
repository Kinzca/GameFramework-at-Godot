namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes whether downloads are handled by fallback or concrete adapter behavior.
/// </summary>
public enum DownloadFallbackStatus
{
    /// <summary>A Core fallback is active and no live download adapter is registered.</summary>
    FallbackActive,

    /// <summary>A concrete download adapter is active behind the Core contract.</summary>
    ConcreteAdapter
}
