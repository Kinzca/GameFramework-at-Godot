namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter kind reported by camera state snapshots.
/// </summary>
public enum CameraAdapterKind
{
    /// <summary>No adapter kind is available.</summary>
    Unknown = 0,

    /// <summary>The Core fallback camera service is active.</summary>
    Fallback = 1,

    /// <summary>A concrete replaceable camera adapter is active.</summary>
    Concrete = 2
}
