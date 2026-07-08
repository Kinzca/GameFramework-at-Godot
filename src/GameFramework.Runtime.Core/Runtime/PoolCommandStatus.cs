namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status values shared by object-pool command results.
/// </summary>
public enum PoolCommandStatus
{
    /// <summary>A descriptor was registered.</summary>
    Registered = 0,

    /// <summary>Items were prewarmed.</summary>
    Warmed = 1,

    /// <summary>An item was rented.</summary>
    Rented = 2,

    /// <summary>An item was returned.</summary>
    Returned = 3,

    /// <summary>Owner-scoped leases were returned.</summary>
    OwnerReturned = 4,

    /// <summary>Available items were trimmed.</summary>
    Trimmed = 5,

    /// <summary>The pool was disposed.</summary>
    Disposed = 6,

    /// <summary>The command had no work but completed successfully.</summary>
    NoOp = 7,

    /// <summary>The descriptor already exists.</summary>
    AlreadyRegistered = 8,

    /// <summary>The descriptor is invalid.</summary>
    InvalidDescriptor = 9,

    /// <summary>The pool id is empty or malformed.</summary>
    InvalidPoolId = 10,

    /// <summary>A numeric count or capacity argument is invalid.</summary>
    InvalidCount = 11,

    /// <summary>The lease or handle is invalid.</summary>
    InvalidLease = 12,

    /// <summary>The owner id is empty or malformed.</summary>
    InvalidOwner = 13,

    /// <summary>The requested pool is not registered.</summary>
    PoolNotFound = 14,

    /// <summary>The requested type does not match the descriptor.</summary>
    TypeMismatch = 15,

    /// <summary>The pool cannot rent because configured capacity is exhausted.</summary>
    CapacityExhausted = 16,

    /// <summary>No concrete pool implementation is available for the command.</summary>
    FallbackUnavailable = 17,

    /// <summary>The command was cancelled before it could complete.</summary>
    Cancelled = 18,

    /// <summary>A pooled object lifecycle hook failed and the affected item was retired.</summary>
    HookFailed = 19,

    /// <summary>A resource-backed pool could not load its catalog resource.</summary>
    ResourceLoadFailed = 20
}
