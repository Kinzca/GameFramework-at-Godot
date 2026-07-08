namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Classifies whether a resource catalog validation problem blocks Core boot or only degrades a higher-level proof path.
/// </summary>
public enum ResourceCatalogBootImpact
{
    /// <summary>The entry belongs to the required Core resource boundary and may block Core readiness.</summary>
    CoreRequired,

    /// <summary>The entry belongs to the Project Default proof path and must not block Core-only boot.</summary>
    ProjectDefault,

    /// <summary>The entry is optional and may degrade a feature without blocking boot.</summary>
    Optional
}
