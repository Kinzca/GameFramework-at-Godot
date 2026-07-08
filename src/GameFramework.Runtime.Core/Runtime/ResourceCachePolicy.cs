namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Declares how long GF-RESOURCE may keep a framework-owned reference.
/// </summary>
public enum ResourceCachePolicy
{
    /// <summary>Do not keep a framework-owned reference after load completion.</summary>
    None,

    /// <summary>Keep a framework-owned reference only for the active scene transition.</summary>
    SceneTransition,

    /// <summary>Keep a framework-owned reference until explicit release or framework shutdown.</summary>
    Session,

    /// <summary>Keep a framework-owned reference for the framework process lifetime.</summary>
    Permanent
}
