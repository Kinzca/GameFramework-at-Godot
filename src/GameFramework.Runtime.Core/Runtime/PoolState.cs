namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain lifecycle state for one object pool.
/// </summary>
public enum PoolState
{
    /// <summary>No concrete pool implementation is available.</summary>
    Unavailable = 0,

    /// <summary>The pool descriptor is registered but no item has been created.</summary>
    Registered = 1,

    /// <summary>The pool is creating initial available items.</summary>
    Warming = 2,

    /// <summary>The pool can serve rent and return requests.</summary>
    Ready = 3,

    /// <summary>The pool is trimming available items.</summary>
    Trimming = 4,

    /// <summary>The pool is disposing owned items.</summary>
    Disposing = 5,

    /// <summary>The pool has been disposed.</summary>
    Disposed = 6,

    /// <summary>The pool is unavailable because an explicit failure occurred.</summary>
    Failed = 7
}
