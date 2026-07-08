namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Build mode declared by authoritative version metadata.
/// </summary>
public enum VersionBuildMode
{
    /// <summary>Build mode has not been resolved yet.</summary>
    Unknown = 0,

    /// <summary>Editor-only local build.</summary>
    Editor = 1,

    /// <summary>Development build with full local diagnostics.</summary>
    Development = 2,

    /// <summary>QA validation build.</summary>
    Qa = 3,

    /// <summary>Release candidate or shipped build.</summary>
    Release = 4
}
