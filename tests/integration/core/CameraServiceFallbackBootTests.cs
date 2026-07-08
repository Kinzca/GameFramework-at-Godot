using GameFrameworkAtGodot.Core;

internal static class CameraServiceFallbackBootTests
{
    public static void RootRegistersFallbackCameraServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var cameraService = root.GetService<ICameraService>();
        var descriptor = Descriptor(root, typeof(ICameraService));
        var activation = cameraService.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.camera.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(cameraService is FallbackCameraService, "Root should expose a Core fallback camera service when Project Default is absent.");
        TestAssert.Equal(typeof(FallbackCameraService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback camera service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Replaceable camera slots stay non-required so Project Default can replace them through current registry rules.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback camera service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback camera service should initialize after diagnostics.");
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, activation.Status);
        TestAssert.Equal("GF-CAMERA", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete camera adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(ICameraService)).State);
    }

    public static void ProjectDefaultCameraAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingCameraService("GF-DEFAULT-CAMERA");
        var root = new FrameworkRootRuntime([new CameraAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<ICameraService>();
        var descriptor = Descriptor(root, typeof(ICameraService));
        var activation = resolved.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default camera adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingCameraService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackCameraService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default camera adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(CameraCommandStatus.Applied, activation.Status);
        TestAssert.True(activation.Succeeded, "Tracking adapter should prove replacement can service camera commands.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void CameraAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<ICameraService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<ICameraService>(new TrackingCameraService("GF-LATE-CAMERA"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<ICameraService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackCameraService), Descriptor(root, typeof(ICameraService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(ICameraService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteCameraAdapterIsMissing()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var invalid = root.GetService<ICameraService>()
            .ActivateAsync("Camera.Bad", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(CameraCommandStatus.InvalidCameraKey, invalid.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-CAMERA"),
            "Fallback camera diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(ICameraService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave ICameraService ready even without a concrete adapter.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class CameraAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly ICameraService _service;

        public CameraAdapterStartupExtension(ICameraService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.camera.test";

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
                ["camera.default.main"],
                "Project Default camera adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingCameraService : ICameraService
    {
        public TrackingCameraService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public CameraState State { get; private set; } = new(
            "camera.default.main",
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Camera,
            CameraTransitionState.Idle,
            CameraFallbackStatus.ConcreteAdapter);

        public CameraFallbackStatus FallbackStatus => CameraFallbackStatus.ConcreteAdapter;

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

        public Task<CameraCommandResult> ActivateAsync(
            string cameraKey,
            CameraActivationOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            var result = CameraCommandResult.Applied(cameraKey, targetKey: null, CameraPose.Origin, TimeSpan.Zero);
            State = new CameraState(cameraKey, targetKey: null, CameraPose.Origin, CameraMode.Camera, CameraTransitionState.Idle, CameraFallbackStatus.ConcreteAdapter);
            return Task.FromResult(result);
        }

        public Task<CameraCommandResult> FollowAsync(
            string targetKey,
            CameraFollowOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            State = new CameraState("camera.default.main", targetKey, CameraPose.Origin, CameraMode.FollowTarget, CameraTransitionState.Following, CameraFallbackStatus.ConcreteAdapter);
            return Task.FromResult(CameraCommandResult.Applied("camera.default.main", targetKey, CameraPose.Origin, TimeSpan.Zero));
        }

        public Task<CameraCommandResult> MoveToAsync(
            CameraPose pose,
            CameraMoveOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(pose);
            _ = options;
            State = new CameraState("camera.default.main", targetKey: null, pose, CameraMode.Pose, CameraTransitionState.Idle, CameraFallbackStatus.ConcreteAdapter);
            return Task.FromResult(CameraCommandResult.Applied("camera.default.main", targetKey: null, pose, TimeSpan.Zero));
        }

        public Task<CameraCommandResult> ShakeAsync(
            CameraShakeRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(request);
            return Task.FromResult(CameraCommandResult.Applied("camera.default.main", targetKey: null, State.Pose, TimeSpan.Zero));
        }

        public Task<CameraCommandResult> ClearTargetAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            State = new CameraState("camera.default.main", targetKey: null, State.Pose, CameraMode.Camera, CameraTransitionState.Idle, CameraFallbackStatus.ConcreteAdapter);
            return Task.FromResult(CameraCommandResult.Applied("camera.default.main", targetKey: null, State.Pose, TimeSpan.Zero));
        }
    }
}
