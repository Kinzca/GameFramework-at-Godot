namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Overall status returned by a GF-VERSION compatibility check.
/// </summary>
public enum VersionCompatibilityStatus
{
    /// <summary>The compatibility state is not known.</summary>
    Unknown = 0,

    /// <summary>The checked input is compatible with the current runtime identity.</summary>
    Compatible = 1,

    /// <summary>The checked input is compatible but has warnings.</summary>
    CompatibleWithWarnings = 2,

    /// <summary>The checked input is incompatible with the current runtime identity.</summary>
    Incompatible = 3
}
