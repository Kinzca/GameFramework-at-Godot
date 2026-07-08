namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Identifies whether a realtime connection service is the offline fallback or a concrete adapter.
/// </summary>
public enum RealtimeConnectionFallbackStatus
{
    /// <summary>The Core offline fallback service is active.</summary>
    FallbackActive,

    /// <summary>A Project Default, Optional, or project-specific concrete adapter is active.</summary>
    ConcreteAdapter
}
