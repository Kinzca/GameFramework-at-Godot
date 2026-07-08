using GameFrameworkAtGodot.Core;

internal static class NetworkRequestFallbackBootTests
{
    public static void RootRegistersFallbackNetworkRequestServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var network = root.GetService<INetworkRequestService>();
        var descriptor = Descriptor(root, typeof(INetworkRequestService));
        var response = network.SendAsync(
                new NetworkRequest(
                    "endpoint.dev.local",
                    "GET",
                    "version/manifest",
                    bodyMetadata: new NetworkRequestBodyMetadata(8),
                    timeout: TimeSpan.FromSeconds(1),
                    environmentId: "local"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.network.request.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(network is FallbackNetworkRequestService, "Root should expose a Core fallback network request service when no concrete adapter is present.");
        TestAssert.Equal(typeof(FallbackNetworkRequestService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback network request service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Network request adapter slots stay non-required so live network absence cannot block Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback network request service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback network request service should initialize after diagnostics.");
        TestAssert.True(descriptor.OptionalServices.Contains(typeof(IVersionService)), "Fallback network request service may read GF-VERSION environment identity when available.");
        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable, response.Status);
        TestAssert.Equal("gf.network.request.adapter.unavailable", response.ErrorCode);
        TestAssert.Equal(0L, response.BytesSent);
        TestAssert.Equal(0L, response.BytesReceived);
        TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete network request adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(INetworkRequestService)).State);
    }

    public static void ProjectDefaultNetworkRequestAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingNetworkRequestService("GF-DEFAULT-NETWORK");
        var root = new FrameworkRootRuntime([new NetworkRequestAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<INetworkRequestService>();
        var descriptor = Descriptor(root, typeof(INetworkRequestService));
        var response = resolved.SendAsync(
                new NetworkRequest(
                    "endpoint.dev.local",
                    "POST",
                    "session/ping",
                    bodyMetadata: new NetworkRequestBodyMetadata(16),
                    timeout: TimeSpan.FromSeconds(2),
                    environmentId: "local"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default network request adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingNetworkRequestService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackNetworkRequestService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default network request adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(NetworkRequestFallbackStatus.ConcreteAdapter, resolved.FallbackStatus);
        TestAssert.Equal(NetworkRequestStatus.Succeeded, response.Status);
        TestAssert.True(response.Succeeded, "Tracking adapter should prove replacement can service request calls.");
        TestAssert.Equal(204, response.StatusCode);
        TestAssert.Equal(16L, response.BytesSent);
        TestAssert.Equal(2L, response.BytesReceived);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void NetworkRequestAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<INetworkRequestService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<INetworkRequestService>(
                new TrackingNetworkRequestService("GF-LATE-NETWORK"),
                replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<INetworkRequestService>()), "Rejected late replacement should leave the fallback network request service active.");
        TestAssert.Equal(typeof(FallbackNetworkRequestService), Descriptor(root, typeof(INetworkRequestService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(INetworkRequestService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteNetworkRequestAdapterIsMissing()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var invalid = root.GetService<INetworkRequestService>()
            .SendAsync(
                new NetworkRequest("https://example.test/token", "GET", "version/manifest"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var offline = root.GetService<INetworkRequestService>()
            .SendAsync(
                new NetworkRequest("endpoint.dev.local", "GET", "version/manifest"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(NetworkRequestStatus.InvalidEndpointId, invalid.Status);
        TestAssert.Equal(NetworkRequestStatus.OfflineUnavailable, offline.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-NETWORK"),
            "Fallback network diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(INetworkRequestService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave INetworkRequestService ready even without a concrete adapter.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class NetworkRequestAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly INetworkRequestService _service;

        public NetworkRequestAdapterStartupExtension(INetworkRequestService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.network.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            _ = procedureService;
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["endpoint.dev.local"],
                "Project Default network request adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingNetworkRequestService : INetworkRequestService
    {
        public TrackingNetworkRequestService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public NetworkRequestFallbackStatus FallbackStatus => NetworkRequestFallbackStatus.ConcreteAdapter;

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task<NetworkResponse> SendAsync(NetworkRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(new NetworkResponse(
                NetworkRequestStatus.Succeeded,
                request.EndpointId,
                request.EnvironmentId,
                request.Method,
                request.RelativePath,
                statusCode: 204,
                transportStatus: "tracking_adapter",
                bytesSent: request.BodyMetadata?.SizeBytes ?? 0,
                bytesReceived: 2,
                retryCount: 0,
                errorCode: null,
                "Tracking network request adapter completed request.",
                TimeSpan.Zero));
        }
    }
}
