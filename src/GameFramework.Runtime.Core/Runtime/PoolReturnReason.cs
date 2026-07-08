namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Describes why a lease is returned to the pool.
/// </summary>
public enum PoolReturnReason
{
    /// <summary>The caller finished using the lease normally.</summary>
    Completed = 0,

    /// <summary>An owner-scoped cleanup returned the lease.</summary>
    OwnerCleanup = 1,

    /// <summary>A procedure exited and returned its owned leases.</summary>
    ProcedureExit = 2,

    /// <summary>A user-interface surface closed and returned its leases.</summary>
    UiClosed = 3,

    /// <summary>A scene unloaded and returned its leases.</summary>
    SceneUnloaded = 4,

    /// <summary>An adapter shut down and returned its leases.</summary>
    AdapterShutdown = 5,

    /// <summary>The pool was disposed.</summary>
    PoolDisposed = 6,

    /// <summary>An error path returned or retired the lease.</summary>
    Error = 7
}
