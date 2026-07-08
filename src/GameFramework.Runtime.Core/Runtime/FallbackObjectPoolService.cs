namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback object-pool service that preserves boot when no concrete pool implementation is installed.
/// </summary>
public sealed class FallbackObjectPoolService : IObjectPoolService
{
    private static readonly IReadOnlyList<PoolSnapshot> EmptySnapshots = Array.Empty<PoolSnapshot>();
    private readonly object _diagnosticSync = new();
    private readonly HashSet<string> _emittedDiagnosticKeys = new(StringComparer.Ordinal);
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();

    /// <inheritdoc />
    public string ServiceName => "GF-POOL";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public PoolFallbackStatus FallbackStatus => PoolFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public IReadOnlyList<PoolSnapshot> Snapshots => EmptySnapshots;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        lock (_diagnosticSync)
        {
            _emittedDiagnosticKeys.Clear();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public PoolCommandResult RegisterPool(ObjectPoolDescriptor descriptor)
    {
        if (descriptor is null)
        {
            var invalid = PoolCommandResult.InvalidDescriptor(string.Empty, "Pool descriptor is required.");
            EmitCommandDiagnostic(invalid, "Object pool descriptor rejected");
            return invalid;
        }

        var result = PoolCommandResult.FallbackUnavailable(descriptor.PoolId);
        EmitCommandDiagnostic(result, "Object pool registration fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public Task<PoolCommandResult> PrewarmAsync(
        string poolId,
        int count,
        PoolWarmupOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelledPoolId = PoolId.TryNormalize(poolId, out var normalizedCancelledPoolId)
                ? normalizedCancelledPoolId
                : "pool.cancelled";
            var cancelled = PoolCommandResult.Cancelled(cancelledPoolId);
            EmitCommandDiagnostic(cancelled, "Object pool prewarm cancelled");
            return Task.FromResult(cancelled);
        }

        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalidPoolId = PoolCommandResult.InvalidPoolId(poolId);
            EmitCommandDiagnostic(invalidPoolId, "Object pool command rejected");
            return Task.FromResult(invalidPoolId);
        }

        if (count < 0)
        {
            var invalidCount = PoolCommandResult.InvalidCount(normalizedPoolId, "Prewarm count cannot be negative.");
            EmitCommandDiagnostic(invalidCount, "Object pool prewarm rejected");
            return Task.FromResult(invalidCount);
        }

        _ = options ?? new PoolWarmupOptions();
        var result = PoolCommandResult.FallbackUnavailable(normalizedPoolId);
        EmitCommandDiagnostic(result, "Object pool prewarm fallback no-op");
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public PoolRentResult<T> Rent<T>(
        string poolId,
        PoolRentOptions? options = null)
        where T : class
    {
        _ = options ?? new PoolRentOptions();
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalidPoolId = PoolRentResult<T>.InvalidPoolId(poolId);
            EmitRentDiagnostic(invalidPoolId, "Object pool rent rejected");
            return invalidPoolId;
        }

        var result = PoolRentResult<T>.FallbackUnavailable(normalizedPoolId);
        EmitRentDiagnostic(result, "Object pool rent fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public PoolReturnResult Return<T>(
        PoolLease<T> lease,
        PoolReturnOptions? options = null)
        where T : class
    {
        var effectiveOptions = options ?? new PoolReturnOptions();
        if (lease is null || !lease.Handle.IsValid)
        {
            var invalidLease = PoolReturnResult.InvalidLease(effectiveOptions.Reason);
            EmitReturnDiagnostic(invalidLease, "Object pool return rejected");
            return invalidLease;
        }

        var result = PoolReturnResult.FallbackUnavailable(lease.Handle, lease.OwnerId, effectiveOptions.Reason);
        EmitReturnDiagnostic(result, "Object pool return fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public PoolCommandResult ReturnOwner(
        string ownerId,
        PoolReturnOptions? options = null)
    {
        _ = options ?? new PoolReturnOptions(PoolReturnReason.OwnerCleanup);
        if (!PoolRentOptions.TryNormalizeOwner(ownerId, out _))
        {
            var invalidOwner = PoolCommandResult.InvalidOwner(ownerId);
            EmitOwnerDiagnostic(invalidOwner, "Object pool owner cleanup rejected", ownerId);
            return invalidOwner;
        }

        var result = PoolCommandResult.FallbackUnavailable("pool.owner.cleanup");
        EmitOwnerDiagnostic(result, "Object pool owner cleanup fallback no-op", ownerId);
        return result;
    }

    /// <inheritdoc />
    public bool TryGetSnapshot(string poolId, out PoolSnapshot snapshot)
    {
        snapshot = null!;
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            EmitCommandDiagnostic(PoolCommandResult.InvalidPoolId(poolId), "Object pool snapshot query rejected");
            return false;
        }

        EmitCommandDiagnostic(PoolCommandResult.FallbackUnavailable(normalizedPoolId), "Object pool snapshot query fallback no-op");
        return false;
    }

    /// <inheritdoc />
    public IReadOnlyList<PoolSnapshot> GetAllSnapshots()
    {
        return EmptySnapshots;
    }

    /// <inheritdoc />
    public PoolCommandResult Trim(
        string poolId,
        PoolTrimOptions? options = null)
    {
        _ = options ?? new PoolTrimOptions();
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalidPoolId = PoolCommandResult.InvalidPoolId(poolId);
            EmitCommandDiagnostic(invalidPoolId, "Object pool trim rejected");
            return invalidPoolId;
        }

        var result = PoolCommandResult.FallbackUnavailable(normalizedPoolId);
        EmitCommandDiagnostic(result, "Object pool trim fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public PoolCommandResult DisposePool(
        string poolId,
        PoolDisposeOptions? options = null)
    {
        _ = options ?? new PoolDisposeOptions();
        if (!PoolId.TryNormalize(poolId, out var normalizedPoolId))
        {
            var invalidPoolId = PoolCommandResult.InvalidPoolId(poolId);
            EmitCommandDiagnostic(invalidPoolId, "Object pool dispose rejected");
            return invalidPoolId;
        }

        var result = PoolCommandResult.FallbackUnavailable(normalizedPoolId);
        EmitCommandDiagnostic(result, "Object pool dispose fallback no-op");
        return result;
    }

    private void EmitCommandDiagnostic(PoolCommandResult result, string title)
    {
        Emit(
            result.ErrorCode ?? "gf.pool.unknown",
            title,
            result.Message,
            new Dictionary<string, string>
            {
                ["pool_id"] = result.PoolId,
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitOwnerDiagnostic(PoolCommandResult result, string title, string? rejectedOwnerId)
    {
        Emit(
            result.ErrorCode ?? "gf.pool.unknown",
            title,
            result.Message,
            new Dictionary<string, string>
            {
                ["owner_id"] = PoolRentOptions.TryNormalizeOwner(rejectedOwnerId, out var ownerId) ? ownerId : "",
                ["rejected_owner_id"] = string.IsNullOrWhiteSpace(rejectedOwnerId) ? "" : rejectedOwnerId.Trim(),
                ["pool_id"] = result.PoolId,
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitRentDiagnostic<T>(PoolRentResult<T> result, string title)
        where T : class
    {
        Emit(
            result.ErrorCode ?? "gf.pool.unknown",
            title,
            result.Message,
            new Dictionary<string, string>
            {
                ["pool_id"] = result.PoolId,
                ["requested_type"] = result.RequestedType.FullName ?? result.RequestedType.Name,
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitReturnDiagnostic(PoolReturnResult result, string title)
    {
        Emit(
            result.ErrorCode ?? "gf.pool.unknown",
            title,
            result.Message,
            new Dictionary<string, string>
            {
                ["owner_id"] = result.OwnerId ?? "",
                ["pool_id"] = result.PoolId,
                ["reason"] = result.Reason.ToString(),
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void Emit(
        string code,
        string title,
        string message,
        IReadOnlyDictionary<string, string> context)
    {
        var dedupeKey = code + "|" + string.Join("|", context.OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
        lock (_diagnosticSync)
        {
            if (!_emittedDiagnosticKeys.Add(dedupeKey))
            {
                return;
            }
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            code,
            title,
            message,
            blocksBoot: false,
            context: context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register concrete object pool service",
                    "Register a concrete IObjectPoolService implementation before relying on prewarm, rent, return, trim, or dispose behavior.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0014-object-pool-lifecycle-policy.md")
            ],
            relatedAdrIds: ["ADR-0014", "ADR-0003", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-003", "TR-systems-index-017", "TR-game-concept-002"]);
    }
}
