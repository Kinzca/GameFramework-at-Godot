namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Represents the approved lifecycle state for a framework-managed service.
/// </summary>
public enum ServiceLifecycleState
{
    /// <summary>The service has been registered but has not started initialization.</summary>
    Registered,

    /// <summary>The service is currently running its initialization routine.</summary>
    Initializing,

    /// <summary>The service initialized successfully and can be consumed.</summary>
    Ready,

    /// <summary>The service failed validation, initialization, or shutdown.</summary>
    Failed,

    /// <summary>The service is currently shutting down.</summary>
    ShuttingDown,

    /// <summary>The service has completed shutdown.</summary>
    ShutDown
}
