namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes whether camera operations are backed by a concrete adapter.
/// </summary>
public enum CameraFallbackStatus
{
    /// <summary>No status is available.</summary>
    Unknown = 0,

    /// <summary>Core fallback camera service is active.</summary>
    FallbackActive = 1,

    /// <summary>A concrete camera adapter is active.</summary>
    ConcreteAdapter = 2
}
