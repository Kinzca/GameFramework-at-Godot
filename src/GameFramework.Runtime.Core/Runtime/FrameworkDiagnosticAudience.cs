namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Intended primary reader for a framework diagnostic.
/// </summary>
public enum FrameworkDiagnosticAudience
{
    /// <summary>Developer-facing framework or game implementation issue.</summary>
    Developer,

    /// <summary>Technical-art setup issue such as import or resource pipeline state.</summary>
    TechnicalArtist,

    /// <summary>Designer-facing data or configuration issue.</summary>
    Designer,

    /// <summary>QA-facing validation or regression evidence issue.</summary>
    QA,

    /// <summary>Release-management issue such as build or packaging readiness.</summary>
    ReleaseManager
}
