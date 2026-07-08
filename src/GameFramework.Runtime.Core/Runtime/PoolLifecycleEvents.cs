namespace GameFrameworkAtGodot.Core;

/// <summary>Published when an object-pool descriptor is registered.</summary>
public sealed record PoolRegisteredEvent(
    string PoolId,
    PoolObjectKind Kind,
    int InitialCapacity,
    int MaxCapacity,
    PoolOverflowPolicy OverflowPolicy,
    PoolResetPolicy ResetPolicy,
    string DiagnosticCode);

/// <summary>Published before a concrete pool starts prewarming items.</summary>
public sealed record PoolPrewarmStartedEvent(
    string PoolId,
    int RequestedCount,
    int AvailableCount,
    int Capacity,
    string DiagnosticCode);

/// <summary>Published after a concrete pool completes a prewarm request.</summary>
public sealed record PoolPrewarmCompletedEvent(
    string PoolId,
    PoolCommandStatus Status,
    int RequestedCount,
    int AffectedCount,
    int AvailableCount,
    int Capacity,
    string? ErrorCode,
    string DiagnosticCode);

/// <summary>Published when a rent request fails.</summary>
public sealed record PoolRentFailedEvent(
    string PoolId,
    PoolCommandStatus Status,
    string RequestedType,
    string? OwnerId,
    string? ErrorCode,
    string Message,
    long RentMisses);

/// <summary>Published when an item is rented from a pool.</summary>
public sealed record PoolItemRentedEvent(
    string PoolId,
    PoolHandle Handle,
    string? OwnerId,
    bool IsTransientUnpooled,
    int RentedCount,
    int AvailableCount,
    int OwnerCount,
    string DiagnosticCode);

/// <summary>Published when a lease returns to a pool or deterministic cleanup path.</summary>
public sealed record PoolItemReturnedEvent(
    string PoolId,
    PoolHandle Handle,
    string? OwnerId,
    PoolReturnReason Reason,
    PoolCommandStatus Status,
    int RentedCount,
    int AvailableCount,
    int OwnerCount,
    string DiagnosticCode);

/// <summary>Published when a pooled item is retired instead of becoming available again.</summary>
public sealed record PoolItemRetiredEvent(
    string PoolId,
    PoolHandle? Handle,
    string? OwnerId,
    PoolReturnReason Reason,
    string RetireReason,
    bool WasTransientUnpooled,
    long TotalRetired,
    string DiagnosticCode);

/// <summary>Published when a pool sees active leases during disposal or leak-sensitive cleanup.</summary>
public sealed record PoolLeakDetectedEvent(
    string PoolId,
    int RentedCount,
    int OwnerCount,
    int OwnerlessCount,
    PoolReturnReason Reason,
    string DiagnosticCode);

/// <summary>Published when a pool is disposed.</summary>
public sealed record PoolDisposedEvent(
    string PoolId,
    PoolCommandStatus Status,
    int AffectedCount,
    int RetiredCount,
    int RentedLeakCount,
    string DiagnosticCode);
