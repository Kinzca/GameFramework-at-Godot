namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status describing whether the resolved input service is a fallback.
/// </summary>
public enum InputFallbackStatus
{
    /// <summary>A concrete input adapter is active.</summary>
    ConcreteAdapter = 0,

    /// <summary>The Core fallback input service is active.</summary>
    FallbackActive = 1
}
