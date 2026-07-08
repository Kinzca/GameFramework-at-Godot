using GameFrameworkAtGodot.Core;

internal static class UiServiceFallbackLifecycleTests
{
    public static void RootRegistersFallbackUiServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var uiService = root.GetService<IUiService>();
        var descriptor = Descriptor(root, typeof(IUiService));
        var open = uiService.OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == "gf.ui.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(uiService is FallbackUiService, "Root should expose a Core fallback UI service when Project Default is absent.");
        TestAssert.Equal(typeof(FallbackUiService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback UI service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Replaceable presentation slots stay non-required so Project Default can replace them through current registry rules.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback UI service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback UI service should initialize after diagnostics.");
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, open.Status);
        TestAssert.True(!open.Succeeded, "Fallback UI open should be diagnostic no-op when no concrete adapter is registered.");
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete UI adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IUiService)).State);
    }

    public static void ProjectDefaultUiAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingUiService("GF-DEFAULT-UI");
        var root = new FrameworkRootRuntime([new UiAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IUiService>();
        var descriptor = Descriptor(root, typeof(IUiService));
        var open = resolved.OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default UI adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingUiService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackUiService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default UI adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(UiOpenStatus.Opened, open.Status);
        TestAssert.True(open.Succeeded, "Tracking adapter should prove the replacement can service UI open calls.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void UiAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<IUiService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IUiService>(new TrackingUiService("GF-LATE-UI"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<IUiService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackUiService), Descriptor(root, typeof(IUiService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IUiService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteUiAdapterIsMissing()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var invalid = root.GetService<IUiService>()
            .OpenAsync("UI.Bad", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(UiOpenStatus.InvalidKey, invalid.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-UI"),
            "Fallback UI diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(IUiService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave IUiService ready even without a concrete adapter.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class UiAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IUiService _service;

        public UiAdapterStartupExtension(IUiService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.ui.test";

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
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["ui.default.loading"],
                "Project Default UI adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingUiService : IUiService
    {
        private readonly List<UiHandle> _openHandles = [];

        public TrackingUiService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public IReadOnlyList<UiHandle> OpenHandles => _openHandles.ToArray();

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
            _openHandles.Clear();
            return Task.CompletedTask;
        }

        public Task<UiOpenResult> OpenAsync(
            string uiKey,
            UiOpenOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = options?.Layer ?? UiLayer.Screen;
            var handle = new UiHandle(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), uiKey, layer);
            _openHandles.Add(handle);
            return Task.FromResult(UiOpenResult.Opened(handle, TimeSpan.Zero));
        }

        public Task<UiCloseResult> CloseAsync(
            UiHandle handle,
            UiCloseOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(handle);
            _ = options;
            _openHandles.RemoveAll(candidate => candidate.InstanceId == handle.InstanceId);
            return Task.FromResult(UiCloseResult.Closed(handle, TimeSpan.Zero));
        }

        public Task<UiCloseResult> CloseByKeyAsync(
            string uiKey,
            UiCloseOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            var handle = _openHandles.FirstOrDefault(candidate => candidate.UiKey == uiKey);
            if (handle is null)
            {
                return Task.FromResult(UiCloseResult.NotOpen(uiKey, TimeSpan.Zero));
            }

            _openHandles.Remove(handle);
            return Task.FromResult(UiCloseResult.Closed(handle, TimeSpan.Zero));
        }

        public bool IsOpen(string uiKey)
        {
            return _openHandles.Any(handle => handle.UiKey == uiKey);
        }
    }
}
