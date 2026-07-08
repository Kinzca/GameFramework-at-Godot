using GameFrameworkAtGodot.Core;

internal static class InputServiceFallbackBootTests
{
    public static void RootRegistersFallbackInputServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var inputService = root.GetService<IInputService>();
        var descriptor = Descriptor(root, typeof(IInputService));
        var action = inputService.GetActionState("default.confirm");
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.input.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(inputService is FallbackInputService, "Root should expose a Core fallback input service when Project Default is absent.");
        TestAssert.Equal(typeof(FallbackInputService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback input service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Replaceable input slots stay non-required so Project Default can replace them through current registry rules.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback input service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback input service should initialize after diagnostics.");
        TestAssert.Equal(InputActionStatus.FallbackUnavailable, action.Status);
        TestAssert.True(!action.Pressed, "Fallback input action should be a diagnostic no-op when no concrete adapter is registered.");
        TestAssert.Equal("GF-INPUT", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete input adapter must not block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IInputService)).State);
    }

    public static void ProjectDefaultInputAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingInputService("GF-DEFAULT-INPUT");
        var root = new FrameworkRootRuntime([new InputAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IInputService>();
        var descriptor = Descriptor(root, typeof(IInputService));
        var action = resolved.GetActionState("default.confirm");

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default input adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingInputService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackInputService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default input adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(InputActionStatus.Available, action.Status);
        TestAssert.True(action.Pressed, "Tracking adapter should prove replacement can service input reads.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void InputAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<IInputService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IInputService>(new TrackingInputService("GF-LATE-INPUT"), replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<IInputService>()), "Rejected late replacement should leave the fallback service active.");
        TestAssert.Equal(typeof(FallbackInputService), Descriptor(root, typeof(IInputService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IInputService)).State);
    }

    public static void CoreOnlyBootRemainsValidWhenConcreteInputAdapterIsMissing()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var invalid = root.GetService<IInputService>().GetActionState("Default.Confirm");
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(InputActionStatus.InvalidKey, invalid.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-INPUT"),
            "Fallback input diagnostics should not create Core boot blockers.");
        TestAssert.True(
            root.Context.Services.Descriptors.Any(descriptor =>
                descriptor.ServiceType == typeof(IInputService) &&
                descriptor.State == ServiceLifecycleState.Ready),
            "Core-only boot should leave IInputService ready even without a concrete adapter.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class InputAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IInputService _service;

        public InputAdapterStartupExtension(IInputService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.input.test";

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
                ["default.confirm"],
                "Project Default input adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingInputService : IInputService
    {
        public TrackingInputService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public string ActiveProfileId => "projectdefault.keyboard_mouse";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public InputFallbackStatus FallbackStatus => InputFallbackStatus.ConcreteAdapter;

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

        public InputActionState GetActionState(string actionKey)
        {
            return new InputActionState(
                actionKey,
                pressed: true,
                pressedThisFrame: true,
                releasedThisFrame: false,
                strength: 1f,
                InputActionStatus.Available,
                errorCode: null,
                "Tracking input action available.");
        }

        public bool IsActionPressed(string actionKey)
        {
            return GetActionState(actionKey).Pressed;
        }

        public bool WasActionPressedThisFrame(string actionKey)
        {
            return GetActionState(actionKey).PressedThisFrame;
        }

        public bool WasActionReleasedThisFrame(string actionKey)
        {
            return GetActionState(actionKey).ReleasedThisFrame;
        }

        public float GetAxis(string negativeActionKey, string positiveActionKey)
        {
            _ = negativeActionKey;
            _ = positiveActionKey;
            return 1f;
        }

        public InputVector2 GetVector(string leftActionKey, string rightActionKey, string upActionKey, string downActionKey)
        {
            _ = leftActionKey;
            _ = rightActionKey;
            _ = upActionKey;
            _ = downActionKey;
            return new InputVector2(1f, 0f);
        }

        public bool TryGetPromptGlyphKey(string actionKey, out string glyphKey)
        {
            _ = actionKey;
            glyphKey = "glyph.keyboard.enter";
            return true;
        }

        public InputValidationReport ValidateProfile(InputProfileDescriptor profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            return new InputValidationReport(profile.ProfileId, InputValidationStatus.Valid, issues: null);
        }

        public Task<InputProfileApplyResult> ApplyProfileAsync(string profileId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new InputProfileApplyResult(profileId, InputProfileApplyStatus.Applied, errorCode: null, "Input profile applied."));
        }
    }
}
