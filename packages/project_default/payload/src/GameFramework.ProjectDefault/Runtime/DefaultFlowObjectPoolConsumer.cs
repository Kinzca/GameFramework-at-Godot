using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Status for the Project Default object-pool consumer smoke.
/// </summary>
public enum DefaultFlowObjectPoolConsumerStatus
{
    /// <summary>The consumer registered, rented, and owner-cleaned a pooled item.</summary>
    Completed,

    /// <summary>No concrete object-pool service is available, so the proof stayed fallback-only.</summary>
    FallbackUnavailable,

    /// <summary>The descriptor could not be registered.</summary>
    RegisterFailed,

    /// <summary>The pool could not be prewarmed.</summary>
    PrewarmFailed,

    /// <summary>The consumer could not rent a pooled item.</summary>
    RentFailed,

    /// <summary>The owner cleanup path did not return the active lease.</summary>
    CleanupFailed
}

/// <summary>
/// Plain report produced by the Default Flow object-pool consumer smoke.
/// </summary>
public sealed record DefaultFlowObjectPoolConsumerReport
{
    /// <summary>Creates a Default Flow object-pool consumer report.</summary>
    public DefaultFlowObjectPoolConsumerReport(
        DefaultFlowObjectPoolConsumerStatus status,
        string poolId,
        string ownerId,
        PoolCommandStatus? registerStatus,
        PoolCommandStatus? prewarmStatus,
        PoolCommandStatus? rentStatus,
        PoolCommandStatus? cleanupStatus,
        PoolSnapshot? beforeRentSnapshot,
        PoolSnapshot? rentedSnapshot,
        PoolSnapshot? afterCleanupSnapshot,
        IReadOnlyList<string> deferredProductionConsumers,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported Default Flow object-pool consumer status.");
        }

        PoolId = GameFrameworkAtGodot.Core.PoolId.Require(poolId);
        if (!PoolRentOptions.TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            throw new ArgumentException("Default Flow object-pool owner id must be normalized.", nameof(ownerId));
        }

        ArgumentNullException.ThrowIfNull(deferredProductionConsumers);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status == DefaultFlowObjectPoolConsumerStatus.Completed && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Completed Default Flow object-pool reports cannot include an error code.", nameof(errorCode));
        }

        if (status != DefaultFlowObjectPoolConsumerStatus.Completed && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed or fallback Default Flow object-pool reports require an error code.", nameof(errorCode));
        }

        Status = status;
        OwnerId = normalizedOwnerId;
        RegisterStatus = registerStatus;
        PrewarmStatus = prewarmStatus;
        RentStatus = rentStatus;
        CleanupStatus = cleanupStatus;
        BeforeRentSnapshot = beforeRentSnapshot;
        RentedSnapshot = rentedSnapshot;
        AfterCleanupSnapshot = afterCleanupSnapshot;
        DeferredProductionConsumers = Array.AsReadOnly(
            deferredProductionConsumers
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray());
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the consumer completed.</summary>
    public bool Succeeded => Status == DefaultFlowObjectPoolConsumerStatus.Completed;

    /// <summary>Gets the consumer status.</summary>
    public DefaultFlowObjectPoolConsumerStatus Status { get; }

    /// <summary>Gets the normalized pool id.</summary>
    public string PoolId { get; }

    /// <summary>Gets the stable owner token used by the Default Flow proof.</summary>
    public string OwnerId { get; }

    /// <summary>Gets descriptor registration status.</summary>
    public PoolCommandStatus? RegisterStatus { get; }

    /// <summary>Gets prewarm status.</summary>
    public PoolCommandStatus? PrewarmStatus { get; }

    /// <summary>Gets rent status.</summary>
    public PoolCommandStatus? RentStatus { get; }

    /// <summary>Gets owner-cleanup status.</summary>
    public PoolCommandStatus? CleanupStatus { get; }

    /// <summary>Gets the snapshot before the consumer rents an item.</summary>
    public PoolSnapshot? BeforeRentSnapshot { get; }

    /// <summary>Gets the snapshot while the consumer owns an active lease.</summary>
    public PoolSnapshot? RentedSnapshot { get; }

    /// <summary>Gets the snapshot after owner-scoped cleanup.</summary>
    public PoolSnapshot? AfterCleanupSnapshot { get; }

    /// <summary>Gets production-grade consumers intentionally deferred by this smoke story.</summary>
    public IReadOnlyList<string> DeferredProductionConsumers { get; }

    /// <summary>Gets the stable error code for failed or fallback reports.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the readable report message.</summary>
    public string Message { get; }
}

/// <summary>
/// Small Project Default status token used to prove Default Flow consumes GF-POOL without gameplay content.
/// </summary>
public sealed class DefaultFlowPooledStatusToken : IPooledObject
{
    /// <summary>Gets how many times this token has been rented.</summary>
    public int RentCount { get; private set; }

    /// <summary>Gets how many times this token has been reset on return.</summary>
    public int ResetCount { get; private set; }

    /// <summary>Gets whether this token is currently rented.</summary>
    public bool IsRented { get; private set; }

    /// <summary>Gets the last owner id seen by the token.</summary>
    public string? LastOwnerId { get; private set; }

    /// <summary>Gets the last route path attached by the consumer.</summary>
    public string? LastRoutePath { get; private set; }

    /// <inheritdoc />
    public void OnRent(PoolRentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        RentCount++;
        IsRented = true;
        LastOwnerId = context.OwnerId;
        LastRoutePath = context.Reason;
    }

    /// <inheritdoc />
    public bool TryResetOnReturn(PoolReturnContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ResetCount++;
        IsRented = false;
        LastOwnerId = context.OwnerId;
        return true;
    }

    /// <summary>Records the current Default Flow route path on the rented token.</summary>
    public void RecordRoutePath(IReadOnlyList<string> visualPath)
    {
        ArgumentNullException.ThrowIfNull(visualPath);
        LastRoutePath = visualPath.Count == 0
            ? "Default Flow"
            : string.Join(" -> ", visualPath);
    }
}

/// <summary>
/// Project Default integration proof that consumes GF-POOL through the runtime Default Flow path.
/// </summary>
public sealed class DefaultFlowObjectPoolConsumer
{
    /// <summary>Stable pool id for the Default Flow smoke token.</summary>
    public const string PoolId = "pool.default.flow.status_token";

    /// <summary>Stable owner token used for owner-scoped cleanup.</summary>
    public const string OwnerId = "projectdefault.default_flow.pool_consumer";

    /// <summary>Diagnostic emitted when the consumer completes.</summary>
    public const string CompletedDiagnosticCode = "gf.pool.default_flow.consumer_completed";

    /// <summary>Diagnostic emitted when the consumer is skipped because only fallback is available.</summary>
    public const string FallbackDiagnosticCode = "gf.pool.default_flow.consumer_fallback";

    /// <summary>Diagnostic emitted when the consumer fails before cleanup completes.</summary>
    public const string FailedDiagnosticCode = "gf.pool.default_flow.consumer_failed";

    private static readonly IReadOnlyList<string> DeferredProductionConsumers = Array.AsReadOnly(
    [
        "projectile",
        "vfx",
        "ui_virtual_list",
        "gameplay_entity"
    ]);

    private readonly IObjectPoolService _poolService;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly Action<string> _probeSink;

    /// <summary>Creates a Default Flow object-pool consumer.</summary>
    public DefaultFlowObjectPoolConsumer(
        IObjectPoolService poolService,
        IFrameworkDiagnostics? diagnostics = null,
        Action<string>? probeSink = null)
    {
        _poolService = poolService ?? throw new ArgumentNullException(nameof(poolService));
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _probeSink = probeSink ?? Console.WriteLine;
    }

    /// <summary>Runs the Default Flow pool consumer smoke and returns an honest report.</summary>
    public async Task<DefaultFlowObjectPoolConsumerReport> RunAsync(
        IReadOnlyList<string> visualPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visualPath);
        cancellationToken.ThrowIfCancellationRequested();

        if (_poolService.FallbackStatus != PoolFallbackStatus.ConcretePoolService)
        {
            return EmitAndReturn(new DefaultFlowObjectPoolConsumerReport(
                DefaultFlowObjectPoolConsumerStatus.FallbackUnavailable,
                PoolId,
                OwnerId,
                registerStatus: null,
                prewarmStatus: null,
                rentStatus: null,
                cleanupStatus: null,
                beforeRentSnapshot: null,
                rentedSnapshot: null,
                afterCleanupSnapshot: null,
                DeferredProductionConsumers,
                "gf.pool.service.unavailable",
                "Default Flow object-pool consumer skipped because only the Core fallback pool service is available."));
        }

        var register = EnsureDescriptorRegistered();
        if (!IsRegisterAccepted(register))
        {
            return EmitAndReturn(Failed(
                DefaultFlowObjectPoolConsumerStatus.RegisterFailed,
                register,
                prewarmStatus: null,
                rentStatus: null,
                cleanupStatus: null,
                beforeRentSnapshot: null,
                rentedSnapshot: null,
                afterCleanupSnapshot: null,
                register.ErrorCode,
                register.Message));
        }

        var prewarm = await EnsurePrewarmedAsync(cancellationToken).ConfigureAwait(false);
        if (!prewarm.Succeeded)
        {
            _poolService.TryGetSnapshot(PoolId, out var failedPrewarmSnapshot);
            return EmitAndReturn(Failed(
                DefaultFlowObjectPoolConsumerStatus.PrewarmFailed,
                register,
                prewarm.Status,
                rentStatus: null,
                cleanupStatus: null,
                beforeRentSnapshot: failedPrewarmSnapshot,
                rentedSnapshot: null,
                afterCleanupSnapshot: null,
                prewarm.ErrorCode,
                prewarm.Message));
        }

        _poolService.TryGetSnapshot(PoolId, out var beforeRent);
        var rent = _poolService.Rent<DefaultFlowPooledStatusToken>(
            PoolId,
            new PoolRentOptions(OwnerId, reason: "default-flow-pool-consumer"));
        if (!rent.Succeeded || rent.Lease is null)
        {
            return EmitAndReturn(Failed(
                DefaultFlowObjectPoolConsumerStatus.RentFailed,
                register,
                prewarm.Status,
                rent.Status,
                cleanupStatus: null,
                beforeRent,
                rentedSnapshot: null,
                afterCleanupSnapshot: null,
                rent.ErrorCode,
                rent.Message));
        }

        rent.Lease.Instance.RecordRoutePath(visualPath);
        _poolService.TryGetSnapshot(PoolId, out var rented);
        var cleanup = _poolService.ReturnOwner(
            OwnerId,
            new PoolReturnOptions(PoolReturnReason.UiClosed));
        _poolService.TryGetSnapshot(PoolId, out var afterCleanup);
        if (!cleanup.Succeeded)
        {
            return EmitAndReturn(Failed(
                DefaultFlowObjectPoolConsumerStatus.CleanupFailed,
                register,
                prewarm.Status,
                rent.Status,
                cleanup.Status,
                beforeRent,
                rented,
                afterCleanup,
                cleanup.ErrorCode,
                cleanup.Message));
        }

        return EmitAndReturn(new DefaultFlowObjectPoolConsumerReport(
            DefaultFlowObjectPoolConsumerStatus.Completed,
            PoolId,
            OwnerId,
            register.Status,
            prewarm.Status,
            rent.Status,
            cleanup.Status,
            beforeRent,
            rented,
            afterCleanup,
            DeferredProductionConsumers,
            errorCode: null,
            "Default Flow registered, rented, and owner-cleaned a GF-POOL managed status token."));
    }

    private PoolCommandResult EnsureDescriptorRegistered()
    {
        if (_poolService.TryGetSnapshot(PoolId, out _))
        {
            return PoolCommandResult.NoOp(PoolId, "Default Flow object-pool descriptor already exists.");
        }

        return _poolService.RegisterPool(new ObjectPoolDescriptor(
            PoolId,
            PoolObjectKind.ManagedObject,
            typeof(DefaultFlowPooledStatusToken),
            resourceKey: null,
            initialCapacity: 1,
            maxCapacity: 2,
            PoolOverflowPolicy.ExpandUntilMax,
            PoolResetPolicy.TryResetOnReturn,
            PoolParentPolicy.NotApplicable,
            requiredForCoreBoot: false,
            FrameworkPackageCategory.ProjectDefault));
    }

    private async Task<PoolCommandResult> EnsurePrewarmedAsync(CancellationToken cancellationToken)
    {
        if (_poolService.TryGetSnapshot(PoolId, out var snapshot) && snapshot.Capacity > 0)
        {
            return PoolCommandResult.NoOp(PoolId, "Default Flow object-pool descriptor is already warmed.");
        }

        return await _poolService.PrewarmAsync(PoolId, 1, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool IsRegisterAccepted(PoolCommandResult result)
    {
        return result.Status is PoolCommandStatus.Registered
            or PoolCommandStatus.NoOp
            or PoolCommandStatus.AlreadyRegistered;
    }

    private static DefaultFlowObjectPoolConsumerReport Failed(
        DefaultFlowObjectPoolConsumerStatus status,
        PoolCommandResult register,
        PoolCommandStatus? prewarmStatus,
        PoolCommandStatus? rentStatus,
        PoolCommandStatus? cleanupStatus,
        PoolSnapshot? beforeRentSnapshot,
        PoolSnapshot? rentedSnapshot,
        PoolSnapshot? afterCleanupSnapshot,
        string? errorCode,
        string message)
    {
        return new DefaultFlowObjectPoolConsumerReport(
            status,
            PoolId,
            OwnerId,
            register.Status,
            prewarmStatus,
            rentStatus,
            cleanupStatus,
            beforeRentSnapshot,
            rentedSnapshot,
            afterCleanupSnapshot,
            DeferredProductionConsumers,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.pool.default_flow.consumer_failed" : errorCode,
            message);
    }

    private DefaultFlowObjectPoolConsumerReport EmitAndReturn(DefaultFlowObjectPoolConsumerReport report)
    {
        EmitDiagnostic(report);
        _probeSink(
            "GF_POOL_DEFAULT_FLOW:" +
            $"status={report.Status};" +
            $"pool={report.PoolId};" +
            $"owner={report.OwnerId};" +
            $"available_before={report.BeforeRentSnapshot?.AvailableCount ?? 0};" +
            $"rented_during={report.RentedSnapshot?.RentedCount ?? 0};" +
            $"available_after={report.AfterCleanupSnapshot?.AvailableCount ?? 0};" +
            $"invalid_returns={report.AfterCleanupSnapshot?.InvalidReturns ?? 0}");
        return report;
    }

    private void EmitDiagnostic(DefaultFlowObjectPoolConsumerReport report)
    {
        var severity = report.Status switch
        {
            DefaultFlowObjectPoolConsumerStatus.Completed => FrameworkDiagnosticSeverity.Info,
            DefaultFlowObjectPoolConsumerStatus.FallbackUnavailable => FrameworkDiagnosticSeverity.Warning,
            _ => FrameworkDiagnosticSeverity.Warning
        };
        var code = report.Status switch
        {
            DefaultFlowObjectPoolConsumerStatus.Completed => CompletedDiagnosticCode,
            DefaultFlowObjectPoolConsumerStatus.FallbackUnavailable => FallbackDiagnosticCode,
            _ => FailedDiagnosticCode
        };

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            report.Status == DefaultFlowObjectPoolConsumerStatus.Completed
                ? "Default Flow consumed GF-POOL"
                : "Default Flow object-pool consumer did not complete",
            report.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["pool_id"] = report.PoolId,
                ["owner_id"] = report.OwnerId,
                ["status"] = report.Status.ToString(),
                ["register_status"] = report.RegisterStatus?.ToString() ?? "not_run",
                ["prewarm_status"] = report.PrewarmStatus?.ToString() ?? "not_run",
                ["rent_status"] = report.RentStatus?.ToString() ?? "not_run",
                ["cleanup_status"] = report.CleanupStatus?.ToString() ?? "not_run",
                ["before_available"] = (report.BeforeRentSnapshot?.AvailableCount ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["during_rented"] = (report.RentedSnapshot?.RentedCount ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["after_rented"] = (report.AfterCleanupSnapshot?.RentedCount ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["after_invalid_returns"] = (report.AfterCleanupSnapshot?.InvalidReturns ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["deferred_consumers"] = string.Join(",", report.DeferredProductionConsumers)
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect Default Flow object-pool consumer evidence",
                    "Check GF-POOL Story 006 evidence for Default Flow route snapshots, owner-scoped cleanup, and deferred production consumers.",
                    command: null,
                    documentPath: "ccgs-data/production/qa/evidence/gf-pool-default-flow-consumer.md")
            ],
            relatedAdrIds: ["ADR-0014", "ADR-0002", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-016", "TR-game-concept-002", "TR-game-concept-003", "TR-game-concept-008"]);
    }
}
