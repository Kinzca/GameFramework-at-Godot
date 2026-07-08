using GameFrameworkAtGodot.Core;

internal static class NetworkServiceRootIntegrationTests
{
    public static void RootRegistersNetworkFallbacksAndHealthReporterAsOfflineSafeCoreServices()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var request = root.GetService<INetworkRequestService>();
        var download = root.GetService<IDownloadService>();
        var realtime = root.GetService<IRealtimeConnectionService>();
        var healthService = root.GetService<INetworkHealthService>();
        var health = healthService.GetHealthSnapshot();
        var diagnostics = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));
        var networkHealth = diagnostics.Results.Single(result => result.ReporterId == "gf.network.health");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        AssertAdapterDescriptor(root, typeof(INetworkRequestService), typeof(FallbackNetworkRequestService));
        AssertAdapterDescriptor(root, typeof(IDownloadService), typeof(FallbackDownloadService));
        AssertAdapterDescriptor(root, typeof(IRealtimeConnectionService), typeof(FallbackRealtimeConnectionService));
        AssertHealthDescriptor(root);
        TestAssert.Equal(NetworkRequestFallbackStatus.FallbackActive, request.FallbackStatus);
        TestAssert.Equal(DownloadFallbackStatus.FallbackActive, download.FallbackStatus);
        TestAssert.Equal(RealtimeConnectionFallbackStatus.FallbackActive, realtime.FallbackStatus);
        TestAssert.True(health.CoreReady, "Fallback network services should be registered and inspectable.");
        TestAssert.True(health.OfflineFallbackActive, "Root should report offline fallback network state when no live adapters are present.");
        TestAssert.Equal(NetworkHealthEndpointPolicyStatus.NotEvaluated, health.EndpointPolicyStatus);
        AssertHealthRow(health.Request, "request", typeof(INetworkRequestService), typeof(FallbackNetworkRequestService));
        AssertHealthRow(health.Download, "download", typeof(IDownloadService), typeof(FallbackDownloadService));
        AssertHealthRow(health.Realtime, "realtime", typeof(IRealtimeConnectionService), typeof(FallbackRealtimeConnectionService));
        TestAssert.Equal(HealthStatus.Degraded, networkHealth.Status);
        TestAssert.True(
            networkHealth.Summary.Contains("request:Fallback/Ready", StringComparison.Ordinal),
            "Health summary should expose request fallback readiness.");
    }

    public static void NetworkFallbackServicesInitializeAndShutdownDeterministically()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var requestIndex = DescriptorIndex(root, typeof(INetworkRequestService));
        var downloadIndex = DescriptorIndex(root, typeof(IDownloadService));
        var realtimeIndex = DescriptorIndex(root, typeof(IRealtimeConnectionService));
        var healthIndex = DescriptorIndex(root, typeof(INetworkHealthService));

        TestAssert.True(
            requestIndex < healthIndex && downloadIndex < healthIndex && realtimeIndex < healthIndex,
            "Network health should initialize after the three network adapter slots.");
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(INetworkRequestService)).State);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IDownloadService)).State);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IRealtimeConnectionService)).State);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(INetworkHealthService)).State);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(INetworkRequestService)).State);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IDownloadService)).State);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IRealtimeConnectionService)).State);
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(INetworkHealthService)).State);
    }

    public static void CoreOnlyBootReportsOfflineFallbackIssuesWithoutBlocking()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var request = root.GetService<INetworkRequestService>()
            .SendAsync(
                new NetworkRequest("endpoint.dev.local", "GET", "version/manifest", environmentId: "local"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var download = root.GetService<IDownloadService>()
            .DownloadAsync(ValidDownloadRequest(), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var realtime = root.GetService<IRealtimeConnectionService>()
            .ConnectAsync(ValidRealtimeProfile(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var snapshot = root.GetService<INetworkHealthService>().GetHealthSnapshot();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));
        var networkHealth = health.Results.Single(result => result.ReporterId == "gf.network.health");

        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable, request.Status);
        TestAssert.Equal(DownloadStatus.OfflineUnavailable, download.Status);
        TestAssert.Equal(RealtimeConnectionStatus.OfflineUnavailable, realtime.Status);
        TestAssert.Equal("gf.network.request.adapter.unavailable", snapshot.Request.LastIssueCode);
        TestAssert.Equal("gf.network.download.adapter.unavailable", snapshot.Download.LastIssueCode);
        TestAssert.Equal("gf.network.realtime.adapter.unavailable", snapshot.Realtime.LastIssueCode);
        TestAssert.True(snapshot.CoreReady, "Offline fallback issues should not break Core readiness.");
        TestAssert.True(!snapshot.BlocksBoot, "Offline fallback issues should be non-blocking.");
        TestAssert.Equal(HealthStatus.Degraded, networkHealth.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-NETWORK"),
            "Offline fallback diagnostics must not become Core boot blockers.");
    }

    public static void NetworkHealthDistinguishesPolicyBlockedAndBootBlockingConfigDiagnostics()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();
        diagnostics.Emit(CreateDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.network.endpoint.policy_blocked",
            "Endpoint policy blocked",
            "Endpoint activation was blocked before a transport adapter could run.",
            blocksBoot: false));
        diagnostics.Emit(CreateDiagnostic(
            FrameworkDiagnosticSeverity.Critical,
            "gf.network.config.boot_blocking",
            "Network config blocks boot",
            "Network configuration is invalid for the selected release profile.",
            blocksBoot: true));

        var snapshot = root.GetService<INetworkHealthService>().GetHealthSnapshot();
        var report = diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));
        var networkHealth = report.Results.Single(result => result.ReporterId == "gf.network.health");

        TestAssert.Equal(NetworkHealthEndpointPolicyStatus.PolicyBlocked, snapshot.EndpointPolicyStatus);
        TestAssert.Equal("gf.network.config.boot_blocking", snapshot.LastIssueCode);
        TestAssert.True(snapshot.BlocksBoot, "Boot-blocking GF-NETWORK diagnostics should be visible in the snapshot.");
        TestAssert.True(snapshot.Services.All(service => service.BlocksBoot), "Global network boot blockers should apply to request, download, and realtime rows.");
        TestAssert.Equal(HealthStatus.Failed, networkHealth.Status);
        TestAssert.Equal(HealthStatus.Failed, report.Status);
        TestAssert.True(
            report.BlockingDiagnostics.Any(record => record.Code == "gf.network.config.boot_blocking"),
            "Health report should retain the original boot-blocking network diagnostic.");
        TestAssert.True(
            report.BlockingDiagnostics.Any(record => record.Code == "gf.network.health.boot_blocking"),
            "Network health reporter should add an actionable boot-blocking health diagnostic.");
    }

    public static void NetworkHealthSnapshotModelRemainsPlainAndTransportFree()
    {
        var source = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.Runtime.Core",
            "Runtime",
            "NetworkHealthService.cs"));

        RequireProperty(typeof(NetworkHealthSnapshot), nameof(NetworkHealthSnapshot.Services), typeof(IReadOnlyList<NetworkHealthServiceSnapshot>));
        RequireProperty(typeof(NetworkHealthSnapshot), nameof(NetworkHealthSnapshot.EndpointPolicyStatus), typeof(NetworkHealthEndpointPolicyStatus));
        RequireProperty(typeof(NetworkHealthSnapshot), nameof(NetworkHealthSnapshot.LastIssueCode), typeof(string));
        RequireProperty(typeof(NetworkHealthSnapshot), nameof(NetworkHealthSnapshot.BlocksBoot), typeof(bool));
        RequireProperty(typeof(NetworkHealthServiceSnapshot), nameof(NetworkHealthServiceSnapshot.AdapterKind), typeof(NetworkHealthAdapterKind));
        RequireProperty(typeof(NetworkHealthServiceSnapshot), nameof(NetworkHealthServiceSnapshot.Offline), typeof(bool));
        TestAssert.True(!source.Contains("HttpClient", StringComparison.Ordinal), "Network health service must not open HTTP transports.");
        TestAssert.True(!source.Contains("ClientWebSocket", StringComparison.Ordinal), "Network health service must not open WebSocket transports.");
        TestAssert.True(!source.Contains("TcpClient", StringComparison.Ordinal), "Network health service must not open TCP transports.");
        TestAssert.True(!source.Contains("GeekServer", StringComparison.Ordinal), "Network health service must not bind to GeekServer.");
        TestAssert.True(!source.Contains("Protobuf", StringComparison.Ordinal), "Network health service must not bind to Protobuf.");
    }

    private static void AssertAdapterDescriptor(
        FrameworkRootRuntime root,
        Type serviceType,
        Type implementationType)
    {
        var descriptor = Descriptor(root, serviceType);

        TestAssert.Equal(implementationType, descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(!descriptor.RequiredForCoreBoot, serviceType.Name + " should not block Core boot.");
        TestAssert.True(descriptor.ReplaceableAdapterSlot, serviceType.Name + " should remain a replaceable adapter slot.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
    }

    private static void AssertHealthDescriptor(FrameworkRootRuntime root)
    {
        var descriptor = Descriptor(root, typeof(INetworkHealthService));

        TestAssert.Equal(typeof(NetworkHealthService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Network health stays non-required so missing live adapters cannot block Core boot.");
        TestAssert.True(!descriptor.ReplaceableAdapterSlot, "Network health is a Core aggregation service, not a transport adapter slot.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(INetworkRequestService)), "Network health should depend on request service.");
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDownloadService)), "Network health should depend on download service.");
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IRealtimeConnectionService)), "Network health should depend on realtime service.");
    }

    private static void AssertHealthRow(
        NetworkHealthServiceSnapshot row,
        string serviceId,
        Type serviceType,
        Type implementationType)
    {
        TestAssert.Equal(serviceId, row.ServiceId);
        TestAssert.Equal(serviceType.FullName, row.ServiceTypeName);
        TestAssert.Equal(implementationType.FullName, row.ImplementationTypeName);
        TestAssert.Equal(NetworkHealthAdapterKind.Fallback, row.AdapterKind);
        TestAssert.Equal(ServiceLifecycleState.Ready, row.LifecycleState);
        TestAssert.True(row.Available, serviceId + " network service should be available.");
        TestAssert.True(row.Offline, serviceId + " network service should report fallback offline mode.");
        TestAssert.Equal(NetworkHealthEndpointPolicyStatus.NotEvaluated, row.EndpointPolicyStatus);
        TestAssert.True(row.LastIssueCode is null, serviceId + " should have no issue before a fallback operation runs.");
        TestAssert.True(!row.BlocksBoot, serviceId + " should not block Core boot.");
    }

    private static DownloadRequest ValidDownloadRequest()
    {
        return new DownloadRequest(
            "endpoint.dev.local",
            "patch.catalog.local",
            "patches/v1/catalog.bin",
            "user://game_framework/downloads/projectdefault/patch_catalog.bin",
            "sha256-abcdef",
            128,
            TimeSpan.FromSeconds(5));
    }

    private static RealtimeConnectionProfile ValidRealtimeProfile()
    {
        return new RealtimeConnectionProfile(
            "realtime.default",
            "endpoint.dev.local",
            RealtimeTransportKind.WebSocket,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            RealtimeReconnectPolicy.Disabled,
            "local");
    }

    private static FrameworkDiagnosticRecord CreateDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        bool blocksBoot)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-NETWORK",
            title,
            message,
            actions: null,
            context: new Dictionary<string, string>
            {
                ["endpoint_id"] = "endpoint.dev.local",
                ["environment_id"] = "local"
            },
            relatedAdrIds: ["ADR-0018", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-024", "TR-systems-index-017"],
            timestampUtc: DateTimeOffset.UnixEpoch,
            blocksBoot,
            audience: FrameworkDiagnosticAudience.Developer);
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static int DescriptorIndex(FrameworkRootRuntime root, Type serviceType)
    {
        var descriptors = root.Context.Services.Descriptors;
        for (var index = 0; index < descriptors.Count; index++)
        {
            if (descriptors[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        throw new InvalidOperationException("Descriptor not found: " + serviceType.FullName);
    }

    private static void RequireProperty(Type type, string name, Type propertyType)
    {
        var property = type.GetProperty(name);
        TestAssert.True(property is not null, type.Name + " should expose " + name + ".");
        TestAssert.Equal(propertyType, property!.PropertyType);
    }
}
