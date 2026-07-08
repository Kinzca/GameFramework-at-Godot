namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Identifies the approved architectural package category for a framework service.
/// </summary>
public enum FrameworkPackageCategory
{
    /// <summary>Reusable framework code required to support Core boot.</summary>
    Core,

    /// <summary>Ready-to-use default project workflow built on Core contracts.</summary>
    ProjectDefault,

    /// <summary>Feature-specific extension that must remain absent-safe for Core boot.</summary>
    Optional,

    /// <summary>Target-platform integration isolated behind Core platform contracts.</summary>
    PlatformSdk
}
