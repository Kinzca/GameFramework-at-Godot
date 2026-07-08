using GameFrameworkAtGodot.Core;

internal static class DownloadResourceHandoffBoundaryTests
{
    public static void RootRegistersFallbackDownloadServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var download = root.GetService<IDownloadService>();
        var descriptor = Descriptor(root, typeof(IDownloadService));
        var result = download.DownloadAsync(ValidRequest(), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.network.download.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(download is FallbackDownloadService, "Root should expose a Core fallback download service when no concrete adapter is present.");
        TestAssert.Equal(typeof(FallbackDownloadService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback download service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Download adapter slots stay non-required so live network absence cannot block Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback download service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback download service should initialize after diagnostics.");
        TestAssert.True(!descriptor.RequiredServices.Contains(typeof(IResourceService)), "GF-NETWORK download fallback must not require GF-RESOURCE activation services.");
        TestAssert.Equal(DownloadStatus.OfflineUnavailable, result.Status);
        TestAssert.Equal("gf.network.download.adapter.unavailable", result.ErrorCode);
        TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete download adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IDownloadService)).State);
    }

    public static void DownloadCandidatesRemainStagedOnlyAndDoNotActivateResourcePatches()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = root.GetService<IDownloadService>()
            .DownloadAsync(ValidRequest(), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var resourceDescriptor = Descriptor(root, typeof(IResourceService));
        var downloadDescriptor = Descriptor(root, typeof(IDownloadService));
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();

        TestAssert.Equal(DownloadStatus.OfflineUnavailable, result.Status);
        TestAssert.True(result.StagedCandidate is not null, "Valid download requests should carry staged-only handoff metadata even when offline.");
        TestAssert.Equal("endpoint.dev.local", result.StagedCandidate!.EndpointId);
        TestAssert.Equal("patch.catalog.local", result.StagedCandidate.CandidateId);
        TestAssert.Equal("/patches/v1/catalog.bin", result.StagedCandidate.RemotePath);
        TestAssert.Equal("user://game_framework/downloads/projectdefault/patch_catalog.bin", result.StagedCandidate.StagingPath);
        TestAssert.True(result.StagedCandidate.StagedOnly, "GF-NETWORK should expose metadata as staged-only.");
        TestAssert.True(!result.StagedCandidate.ActivatesResourcePatch, "GF-NETWORK must not activate GF-RESOURCE patch catalogs.");
        TestAssert.Equal(ServiceLifecycleState.Ready, resourceDescriptor.State);
        TestAssert.Equal(ServiceLifecycleState.Ready, downloadDescriptor.State);
        TestAssert.True(
            diagnostics.All(record => !record.Code.Contains("activate", StringComparison.OrdinalIgnoreCase)),
            "Download fallback should not emit patch activation diagnostics.");
        TestAssert.True(
            diagnostics.All(record => record.SystemId != "GF-RESOURCE" || !record.Code.Contains("patch", StringComparison.OrdinalIgnoreCase)),
            "Download fallback should not call into GF-RESOURCE patch activation paths.");
    }

    public static void ProjectDefaultDownloadAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingDownloadService("GF-DEFAULT-DOWNLOAD");
        var root = new FrameworkRootRuntime([new DownloadAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IDownloadService>();
        var descriptor = Descriptor(root, typeof(IDownloadService));
        var result = resolved.DownloadAsync(ValidRequest(), null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default download adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingDownloadService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackDownloadService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default download adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(DownloadFallbackStatus.ConcreteAdapter, resolved.FallbackStatus);
        TestAssert.Equal(DownloadStatus.Succeeded, result.Status);
        TestAssert.True(result.Succeeded, "Tracking adapter should prove replacement can service staged download calls.");
        TestAssert.Equal(128L, result.BytesDownloaded);
        TestAssert.True(result.StagedCandidate is not null, "Concrete adapter result should preserve staged candidate metadata.");
        TestAssert.True(!result.StagedCandidate!.ActivatesResourcePatch, "Even concrete adapter proof must not activate patches.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static DownloadRequest ValidRequest()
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

    private sealed class DownloadAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IDownloadService _service;

        public DownloadAdapterStartupExtension(IDownloadService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.download.test";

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
                ["patch.catalog.local"],
                "Project Default download adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingDownloadService : IDownloadService
    {
        public TrackingDownloadService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public DownloadFallbackStatus FallbackStatus => DownloadFallbackStatus.ConcreteAdapter;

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

        public Task<DownloadResult> DownloadAsync(
            DownloadRequest request,
            IProgress<DownloadProgressSnapshot>? progress,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();

            var staging = DownloadStagingPolicy.Validate(request.StagingPath);
            var candidate = new DownloadStagedCandidate(
                request.EndpointId,
                request.CandidateId,
                request.RemotePath,
                staging.NormalizedPath!,
                request.ExpectedHash,
                request.ExpectedSizeBytes);
            var result = new DownloadResult(
                DownloadStatus.Succeeded,
                request.EndpointId,
                request.CandidateId,
                request.RemotePath,
                staging.NormalizedPath!,
                staging.Category,
                request.ExpectedHash,
                request.ExpectedSizeBytes,
                bytesDownloaded: request.ExpectedSizeBytes ?? 0,
                retryCount: 0,
                errorCode: null,
                "Tracking download adapter staged candidate.",
                TimeSpan.Zero,
                candidate);
            progress?.Report(DownloadProgressSnapshot.FromResult(result));
            return Task.FromResult(result);
        }
    }
}
