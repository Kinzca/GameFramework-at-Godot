namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes the coarse bootstrap state owned by the framework root.
/// </summary>
public enum FrameworkBootState
{
    /// <summary>The framework has not started its bootstrap flow.</summary>
    NotBooted,

    /// <summary>The framework is entering its bootstrap flow.</summary>
    Booting,

    /// <summary>The framework has completed bootstrap.</summary>
    Booted,

    /// <summary>The framework bootstrap failed before reaching runtime-ready state.</summary>
    Failed,

    /// <summary>The framework is shutting down registered runtime state.</summary>
    ShuttingDown,

    /// <summary>The framework has completed shutdown.</summary>
    ShutDown
}
