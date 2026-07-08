namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes the lifecycle state of the Procedure service.
/// </summary>
public enum ProcedureServiceState
{
    /// <summary>The service has not initialized.</summary>
    NotInitialized,

    /// <summary>The service is ready to start or transition procedures.</summary>
    Ready,

    /// <summary>A procedure transition is running.</summary>
    Transitioning,

    /// <summary>The service failed while starting or transitioning.</summary>
    Failed,

    /// <summary>The service is shutting down.</summary>
    ShuttingDown,

    /// <summary>The service has shut down.</summary>
    ShutDown
}
