namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Root-owned GF-NETWORK health reporter that stays offline-safe and transport-free.
/// </summary>
public sealed class NetworkHealthService : INetworkHealthService, IDiagnosticReporter
{
    private const string RequestServiceId = "request";
    private const string DownloadServiceId = "download";
    private const string RealtimeServiceId = "realtime";
    private const string MissingImplementation = "missing";

    private IFrameworkContext? _context;

    /// <inheritdoc />
    public string ServiceName => "GF-NETWORK-HEALTH";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices =>
    [
        typeof(IDiagnosticsService),
        typeof(IServiceRegistry),
        typeof(INetworkRequestService),
        typeof(IDownloadService),
        typeof(IRealtimeConnectionService)
    ];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IVersionService)];

    /// <inheritdoc />
    public string ReporterId => "gf.network.health";

    /// <inheritdoc />
    public string SystemId => "GF-NETWORK";

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _context = context;
        if (context.Diagnostics is IDiagnosticsService diagnosticsService)
        {
            diagnosticsService.RegisterReporter(this);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _context = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public NetworkHealthSnapshot GetHealthSnapshot()
    {
        return _context is null
            ? CreateUnavailableSnapshot("gf.network.health.not_initialized")
            : CreateSnapshot(_context.Services, ReadRecentRecords(_context.Diagnostics));
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var snapshot = _context is null
            ? CreateUnavailableSnapshot("gf.network.health.not_initialized")
            : CreateSnapshot(_context.Services, context.RecentRecords);
        var diagnostics = CreateReporterDiagnostics(snapshot, context.CapturedAtUtc);
        var status = DetermineHealthStatus(snapshot);

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            CreateSummary(snapshot),
            diagnostics);
    }

    private static NetworkHealthSnapshot CreateSnapshot(
        IServiceRegistry services,
        IReadOnlyList<FrameworkDiagnosticRecord> recentRecords)
    {
        var networkRecords = recentRecords
            .Where(IsNetworkRecord)
            .ToArray();
        var endpointPolicyStatus = DetermineEndpointPolicyStatus(services, networkRecords);
        var lastIssueCode = networkRecords.LastOrDefault(IsWarningOrWorse)?.Code;
        var blocksBoot = networkRecords.Any(record => record.BlocksBoot);

        var snapshots = new[]
        {
            CreateServiceSnapshot<INetworkRequestService>(
                services,
                networkRecords,
                RequestServiceId,
                endpointPolicyStatus,
                IsRequestFallback),
            CreateServiceSnapshot<IDownloadService>(
                services,
                networkRecords,
                DownloadServiceId,
                endpointPolicyStatus,
                IsDownloadFallback),
            CreateServiceSnapshot<IRealtimeConnectionService>(
                services,
                networkRecords,
                RealtimeServiceId,
                endpointPolicyStatus,
                IsRealtimeFallback)
        };

        return new NetworkHealthSnapshot(snapshots, endpointPolicyStatus, lastIssueCode, blocksBoot);
    }

    private static NetworkHealthSnapshot CreateUnavailableSnapshot(string issueCode)
    {
        var services = new[]
        {
            CreateUnavailableService(RequestServiceId, typeof(INetworkRequestService), issueCode),
            CreateUnavailableService(DownloadServiceId, typeof(IDownloadService), issueCode),
            CreateUnavailableService(RealtimeServiceId, typeof(IRealtimeConnectionService), issueCode)
        };

        return new NetworkHealthSnapshot(
            services,
            NetworkHealthEndpointPolicyStatus.Unknown,
            issueCode,
            blocksBoot: false);
    }

    private static NetworkHealthServiceSnapshot CreateUnavailableService(
        string serviceId,
        Type serviceType,
        string issueCode)
    {
        return new NetworkHealthServiceSnapshot(
            serviceId,
            FormatType(serviceType),
            MissingImplementation,
            NetworkHealthAdapterKind.Unknown,
            ServiceLifecycleState.Registered,
            available: false,
            offline: false,
            NetworkHealthEndpointPolicyStatus.Unknown,
            issueCode,
            blocksBoot: false);
    }

    private static NetworkHealthServiceSnapshot CreateServiceSnapshot<TService>(
        IServiceRegistry services,
        IReadOnlyList<FrameworkDiagnosticRecord> networkRecords,
        string serviceId,
        NetworkHealthEndpointPolicyStatus endpointPolicyStatus,
        Func<TService, bool> isFallback)
        where TService : class
    {
        var descriptor = services.Descriptors.SingleOrDefault(
            candidate => candidate.ServiceType == typeof(TService));
        var hasService = services.TryGet<TService>(out var service);
        var adapterKind = DetermineAdapterKind(service, hasService, isFallback);
        var lastIssueCode = LastIssueCodeFor(serviceId, networkRecords);
        var blocksBoot = networkRecords.Any(record => record.BlocksBoot && IsRelevantToService(serviceId, record));

        return new NetworkHealthServiceSnapshot(
            serviceId,
            FormatType(typeof(TService)),
            descriptor is null ? MissingImplementation : FormatType(descriptor.ImplementationType),
            adapterKind,
            descriptor?.State ?? ServiceLifecycleState.Registered,
            available: descriptor is not null && hasService,
            offline: adapterKind == NetworkHealthAdapterKind.Fallback,
            endpointPolicyStatus,
            lastIssueCode,
            blocksBoot);
    }

    private static NetworkHealthAdapterKind DetermineAdapterKind<TService>(
        TService? service,
        bool hasService,
        Func<TService, bool> isFallback)
        where TService : class
    {
        if (!hasService || service is null)
        {
            return NetworkHealthAdapterKind.Missing;
        }

        return isFallback(service)
            ? NetworkHealthAdapterKind.Fallback
            : NetworkHealthAdapterKind.Concrete;
    }

    private static bool IsRequestFallback(INetworkRequestService service)
    {
        return service.FallbackStatus == NetworkRequestFallbackStatus.FallbackActive;
    }

    private static bool IsDownloadFallback(IDownloadService service)
    {
        return service.FallbackStatus == DownloadFallbackStatus.FallbackActive;
    }

    private static bool IsRealtimeFallback(IRealtimeConnectionService service)
    {
        return service.FallbackStatus == RealtimeConnectionFallbackStatus.FallbackActive;
    }

    private static NetworkHealthEndpointPolicyStatus DetermineEndpointPolicyStatus(
        IServiceRegistry services,
        IReadOnlyList<FrameworkDiagnosticRecord> networkRecords)
    {
        if (!services.TryGet<IVersionService>(out _))
        {
            return NetworkHealthEndpointPolicyStatus.VersionUnavailable;
        }

        var endpointRecord = networkRecords.LastOrDefault(IsEndpointPolicyRecord);
        if (endpointRecord is null)
        {
            return NetworkHealthEndpointPolicyStatus.NotEvaluated;
        }

        return endpointRecord.Code.Contains("allowed", StringComparison.OrdinalIgnoreCase)
            ? NetworkHealthEndpointPolicyStatus.Allowed
            : NetworkHealthEndpointPolicyStatus.PolicyBlocked;
    }

    private static string? LastIssueCodeFor(
        string serviceId,
        IReadOnlyList<FrameworkDiagnosticRecord> networkRecords)
    {
        var serviceRecord = networkRecords.LastOrDefault(record =>
            IsWarningOrWorse(record) &&
            IsRelevantToService(serviceId, record));
        if (serviceRecord is not null)
        {
            return serviceRecord.Code;
        }

        return networkRecords.LastOrDefault(IsWarningOrWorse)?.Code;
    }

    private static bool IsRelevantToService(string serviceId, FrameworkDiagnosticRecord record)
    {
        return serviceId switch
        {
            RequestServiceId => record.Code.StartsWith("gf.network.request.", StringComparison.Ordinal) || IsGlobalNetworkRecord(record),
            DownloadServiceId => record.Code.StartsWith("gf.network.download.", StringComparison.Ordinal) || IsGlobalNetworkRecord(record),
            RealtimeServiceId => record.Code.StartsWith("gf.network.realtime.", StringComparison.Ordinal) || IsGlobalNetworkRecord(record),
            _ => false
        };
    }

    private static bool IsGlobalNetworkRecord(FrameworkDiagnosticRecord record)
    {
        return record.Code.StartsWith("gf.network.endpoint.", StringComparison.Ordinal) ||
               record.Code.StartsWith("gf.network.config.", StringComparison.Ordinal) ||
               record.Code.StartsWith("gf.network.release.", StringComparison.Ordinal) ||
               record.Code.StartsWith("gf.network.policy.", StringComparison.Ordinal);
    }

    private static bool IsEndpointPolicyRecord(FrameworkDiagnosticRecord record)
    {
        return record.Code.StartsWith("gf.network.endpoint.", StringComparison.Ordinal) ||
               record.Code.StartsWith("gf.network.policy.endpoint.", StringComparison.Ordinal);
    }

    private static bool IsNetworkRecord(FrameworkDiagnosticRecord record)
    {
        return record.SystemId == "GF-NETWORK" ||
               record.Code.StartsWith("gf.network.", StringComparison.Ordinal);
    }

    private static bool IsWarningOrWorse(FrameworkDiagnosticRecord record)
    {
        return record.Severity >= FrameworkDiagnosticSeverity.Warning;
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> ReadRecentRecords(IFrameworkDiagnostics diagnostics)
    {
        return diagnostics is IDiagnosticsService diagnosticsService
            ? diagnosticsService.Recent()
            : Array.Empty<FrameworkDiagnosticRecord>();
    }

    private static HealthStatus DetermineHealthStatus(NetworkHealthSnapshot snapshot)
    {
        if (snapshot.BlocksBoot || snapshot.Services.Any(service => service.BlocksBoot || !service.Available))
        {
            return HealthStatus.Failed;
        }

        if (snapshot.OfflineFallbackActive ||
            snapshot.EndpointPolicyStatus is NetworkHealthEndpointPolicyStatus.PolicyBlocked or NetworkHealthEndpointPolicyStatus.VersionUnavailable ||
            snapshot.LastIssueCode is not null)
        {
            return HealthStatus.Degraded;
        }

        return HealthStatus.Healthy;
    }

    private static string CreateSummary(NetworkHealthSnapshot snapshot)
    {
        var adapterSummary = string.Join(
            ", ",
            snapshot.Services.Select(service => $"{service.ServiceId}:{service.AdapterKind}/{service.LifecycleState}"));
        return $"GF-NETWORK health {DetermineHealthStatus(snapshot)}; endpointPolicy={snapshot.EndpointPolicyStatus}; adapters={adapterSummary}; bootBlocking={snapshot.BlocksBoot}.";
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateReporterDiagnostics(
        NetworkHealthSnapshot snapshot,
        DateTimeOffset capturedAtUtc)
    {
        if (!snapshot.BlocksBoot && snapshot.Services.All(service => service.Available))
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        return
        [
            new FrameworkDiagnosticRecord(
                snapshot.BlocksBoot ? FrameworkDiagnosticSeverity.Critical : FrameworkDiagnosticSeverity.Error,
                snapshot.BlocksBoot ? "gf.network.health.boot_blocking" : "gf.network.health.service_missing",
                "GF-NETWORK",
                snapshot.BlocksBoot ? "GF-NETWORK has boot-blocking diagnostics" : "GF-NETWORK service registration is incomplete",
                CreateReporterDiagnosticMessage(snapshot),
                actions:
                [
                    new FrameworkDiagnosticAction(
                        "Inspect GF-NETWORK root registration",
                        "Verify FrameworkRootRuntime registers request, download, realtime, and network health services before Core service initialization.",
                        command: null,
                        documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")
                ],
                context: new Dictionary<string, string>
                {
                    ["endpoint_policy_status"] = snapshot.EndpointPolicyStatus.ToString(),
                    ["last_issue_code"] = snapshot.LastIssueCode ?? "none",
                    ["offline_fallback_active"] = snapshot.OfflineFallbackActive.ToString(),
                    ["missing_services"] = string.Join(",", snapshot.Services.Where(service => !service.Available).Select(service => service.ServiceId))
                },
                relatedAdrIds: ["ADR-0018", "ADR-0016", "ADR-0002", "ADR-0003"],
                relatedTraceabilityIds: ["TR-systems-index-024", "TR-systems-index-017", "TR-game-concept-008"],
                timestampUtc: capturedAtUtc,
                blocksBoot: snapshot.BlocksBoot,
                audience: FrameworkDiagnosticAudience.Developer)
        ];
    }

    private static string CreateReporterDiagnosticMessage(NetworkHealthSnapshot snapshot)
    {
        if (snapshot.BlocksBoot)
        {
            return $"Recent GF-NETWORK diagnostics include a boot blocker; last issue is {snapshot.LastIssueCode ?? "none"}.";
        }

        var missing = snapshot.Services
            .Where(service => !service.Available)
            .Select(service => service.ServiceId);
        return "Missing GF-NETWORK services: " + string.Join(",", missing) + ".";
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }
}
