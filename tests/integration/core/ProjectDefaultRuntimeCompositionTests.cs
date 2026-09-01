using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ProjectDefaultRuntimeCompositionTests
{
    public static void CompositionRunsOnceBetweenRequiredCoreReadyAndProcedureStart()
    {
        var events = new List<string>();
        var registry = new ServiceRegistry();
        var diagnostics = new DiagnosticsService();
        registry.Register<CompositionLifecycleRecorder>(
            new CompositionLifecycleRecorder(events),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var context = new FrameworkContext(registry, diagnostics);
        var composition = CreateReadyComposition();
        var extension = new RecordingCompositionExtension(composition, events);
        var root = new FrameworkRootRuntime(context, startupExtensions: [extension]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(1, composition.CompositionInvocationCount);
        TestAssert.Equal(1, events.Count(value => value == "ProjectDefaultComposition"));
        TestAssert.True(
            events.IndexOf("CoreServicesReady") < events.IndexOf("ProjectDefaultComposition"),
            "Required Core services must be Ready before Project Default composition.");
        TestAssert.True(
            events.IndexOf("ProjectDefaultComposition") < events.IndexOf("DefaultProcedureStart"),
            "Project Default composition must finish before the default Procedure enters.");

        var premature = CreateReadyComposition();
        var prematureRegistry = new ServiceRegistry();
        prematureRegistry.Register<CompositionLifecycleRecorder>(
            new CompositionLifecycleRecorder([]),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        TestAssert.Throws<InvalidOperationException>(() => premature.Compose(prematureRegistry));
    }

    public static void DefaultDescriptorsSelectProjectDefaultImplementationsWithoutFallbackCalls()
    {
        var composition = CreateReadyComposition();
        var root = Boot(composition);

        TestAssert.True(composition.IsReady, "Flow/UI/Audio/Input wiring descriptors should all be Ready.");
        foreach (var capability in composition.Capabilities)
        {
            TestAssert.Equal(ProjectDefaultRuntimeSelection.ProjectDefault, capability.Selection);
            TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Ready, capability.State);
            var descriptor = Descriptor(root.Context.Services, capability.ContractType);
            TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
            TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
            TestAssert.True(
                descriptor.ImplementationType != typeof(FallbackUiService) &&
                descriptor.ImplementationType != typeof(FallbackAudioService) &&
                descriptor.ImplementationType != typeof(FallbackInputService),
                "Project Default descriptor must not keep a Core fallback implementation.");
        }

        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        TestAssert.True(
            diagnostics.All(record => !record.Code.Contains("adapter_unavailable", StringComparison.Ordinal)),
            "Composition and boot must not call fallback adapter operations.");

        AssertRuntimeReadyReplacementRejected(
            root.Context.Services,
            typeof(IDefaultStartupSettingsState),
            () => root.Context.Services.Register<IDefaultStartupSettingsState>(
                new DefaultStartupSettingsState(),
                ProjectDefaultAdapterOptions()));
        AssertRuntimeReadyReplacementRejected(
            root.Context.Services,
            typeof(IUiService),
            () => root.Context.Services.Register<IUiService>(CreateUiService(), ProjectDefaultAdapterOptions()));
        AssertRuntimeReadyReplacementRejected(
            root.Context.Services,
            typeof(IAudioService),
            () => root.Context.Services.Register<IAudioService>(CreateAudioService(), ProjectDefaultAdapterOptions()));
        AssertRuntimeReadyReplacementRejected(
            root.Context.Services,
            typeof(IInputService),
            () => root.Context.Services.Register<IInputService>(CreateInputService(), ProjectDefaultAdapterOptions()));
    }

    public static void MissingFactoriesAndPrevalidationFailuresDegradeWithoutBlockingCore()
    {
        foreach (var capability in Enum.GetValues<ProjectDefaultRuntimeCapability>())
        {
            foreach (var mode in Enum.GetValues<FailureMode>())
            {
                var composition = CreateFailingComposition(capability, mode);
                var root = Boot(composition);
                var status = composition.Capabilities.Single(entry => entry.Capability == capability);

                TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
                TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Failed, status.State);
                TestAssert.Equal(ProjectDefaultRuntimeSelection.Unavailable, status.Selection);
                TestAssert.True(!composition.IsReady, "A failed capability must keep the Project Default path non-Ready.");
                TestAssert.Equal(
                    3,
                    composition.Capabilities.Count(entry => entry.State == ProjectDefaultRuntimeCapabilityState.Ready));
                TestAssert.True(
                    root.GetService<IDiagnosticsService>().Recent().Any(record =>
                        record.Code == status.DiagnosticCode && !record.BlocksBoot),
                    "Factory and validation failures must emit a structured non-blocking diagnostic.");
                TestAssert.True(
                    root.GetService<IDiagnosticsService>().Recent().All(record =>
                        !record.Code.Contains("adapter_unavailable", StringComparison.Ordinal)),
                    "Failure handling must not invoke a Core fallback operation.");
            }
        }
    }

    public static void FailedCompositionSkipsDefaultFlowAndDoesNotInvokeFallback()
    {
        var registry = new ServiceRegistry();
        var diagnostics = new DiagnosticsService();
        var fallbackUi = new CountingFallbackUiService();
        var composition = CreateFailingComposition(
            ProjectDefaultRuntimeCapability.Ui,
            FailureMode.FactoryNull);
        var extension = new DefaultFlowStartupExtension(
            loadingUiObservability: null,
            loadingVisibilityDelay: null,
            runtimeComposition: composition);
        var root = new FrameworkRootRuntime(
            new FrameworkContext(registry, diagnostics),
            uiService: fallbackUi,
            startupExtensions: [extension]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        root.RunPostBootRuntimeDriversAsync(CancellationToken.None).GetAwaiter().GetResult();

        var procedureService = root.GetService<IProcedureService>();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedureService.CurrentProcedureId);
        TestAssert.True(
            procedureService.Procedures.All(descriptor =>
                !descriptor.ProcedureId.StartsWith("default.", StringComparison.Ordinal)),
            "A failed composition must not register the Project Default Procedure graph.");
        TestAssert.Equal(0, fallbackUi.OpenCount);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == DefaultFlowStartupExtension.CompositionNotReadyCode),
            "The skipped default path must remain observable.");
        TestAssert.True(
            diagnostics.Recent().All(record => record.Code != "gf.ui.adapter.unavailable"),
            "Skipping the default path must not invoke the Core UI fallback.");
    }

    public static void AdapterInitializationFailureAndMissingInputActionsStayFailed()
    {
        var failingUi = new FailingInitializeUiService();
        var composition = new ProjectDefaultRuntimeComposition(
            () => new DefaultStartupSettingsState(),
            () => failingUi,
            CreateAudioService,
            CreateInputService);
        var root = Boot(composition);
        var ui = composition.Capabilities.Single(entry => entry.Capability == ProjectDefaultRuntimeCapability.Ui);

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Failed, ui.State);
        TestAssert.Equal("gf.project_default.composition.lifecycle_not_ready", ui.DiagnosticCode);
        TestAssert.True(!composition.IsReady, "Adapter initialization failure must keep composition non-Ready.");

        var missingInput = new GodotNativeInputAdapter(
            GodotNativeInputActionMap.CreateDefault(),
            new MissingInputHost());
        TestAssert.True(!missingInput.HasAllMappedActions(), "Missing Godot InputMap actions must fail preflight.");

        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var projectSettings = File.ReadAllText(Path.Combine(repositoryRoot, "project.godot"));
        foreach (var actionName in GodotNativeInputActionMap.CreateDefault().GodotActionNamesByActionKey.Values)
        {
            TestAssert.True(
                projectSettings.Contains(actionName + "={", StringComparison.Ordinal),
                $"Project Default InputMap action must be installed: {actionName}");
        }
    }

    public static void ExplicitReplacementsArePreservedAndNotReportedMissing()
    {
        var registry = new ServiceRegistry();
        var diagnostics = new DiagnosticsService();
        var flow = new DefaultStartupSettingsState();
        var ui = CreateUiService();
        var audio = CreateAudioService();
        var input = CreateInputService();
        registry.Register<IDefaultStartupSettingsState>(flow, ProjectDefaultServiceOptions());
        registry.Register<IUiService>(ui, ProjectDefaultAdapterOptions());
        registry.Register<IAudioService>(audio, ProjectDefaultAdapterOptions());
        registry.Register<IInputService>(input, ProjectDefaultAdapterOptions());
        var context = new FrameworkContext(registry, diagnostics);
        var composition = new ProjectDefaultRuntimeComposition(
            () => throw new InvalidOperationException("must not call flow factory"),
            () => throw new InvalidOperationException("must not call ui factory"),
            () => throw new InvalidOperationException("must not call audio factory"),
            () => throw new InvalidOperationException("must not call input factory"),
            flowValidator: _ => throw new InvalidOperationException("must not validate replacement flow as a default"),
            uiValidator: _ => throw new InvalidOperationException("must not validate replacement UI as a default"),
            audioValidator: _ => throw new InvalidOperationException("must not validate replacement audio as a default"),
            inputValidator: _ => throw new InvalidOperationException("must not validate replacement input as a default"));
        var root = new FrameworkRootRuntime(
            context,
            startupExtensions: [new RecordingCompositionExtension(composition, [])]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(composition.IsReady, "Legal explicit replacements should satisfy composition readiness.");
        foreach (var capability in composition.Capabilities)
        {
            TestAssert.Equal(ProjectDefaultRuntimeSelection.ExplicitReplacement, capability.Selection);
            TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Ready, capability.State);
            TestAssert.True(capability.DiagnosticCode is null, "Explicit replacement must not be reported missing.");
        }

        var invalidRegistry = new ServiceRegistry();
        var invalidDiagnostics = new DiagnosticsService();
        invalidRegistry.Register<IUiService>(
            CreateUiService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Optional,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true,
                editorOnly: true));
        var invalidComposition = CreateReadyComposition();
        var invalidRoot = new FrameworkRootRuntime(
            new FrameworkContext(invalidRegistry, invalidDiagnostics),
            startupExtensions: [new RecordingCompositionExtension(invalidComposition, [])]);

        invalidRoot.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var invalidUi = invalidComposition.Capabilities.Single(entry => entry.Capability == ProjectDefaultRuntimeCapability.Ui);
        TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Failed, invalidUi.State);
        TestAssert.Equal("gf.project_default.composition.illegal_replacement", invalidUi.DiagnosticCode);
        TestAssert.True(!invalidComposition.IsReady, "Editor-only replacement metadata must not satisfy runtime readiness.");

        var lateReplacement = new CustomStartupSettingsState();
        var lateComposition = CreateReadyComposition();
        var lateRoot = new FrameworkRootRuntime(
            startupExtensions:
            [
                new RecordingCompositionExtension(lateComposition, []),
                new LateFlowReplacementExtension(lateReplacement)
            ]);

        lateRoot.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var lateFlow = lateComposition.Capabilities.Single(entry => entry.Capability == ProjectDefaultRuntimeCapability.Flow);
        TestAssert.True(
            ReferenceEquals(lateReplacement, lateRoot.GetService<IDefaultStartupSettingsState>()),
            "The legal late Flow replacement should remain the resolved service.");
        TestAssert.Equal(ProjectDefaultRuntimeSelection.ExplicitReplacement, lateFlow.Selection);
        TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Ready, lateFlow.State);
    }

    public static void ProductionDefaultFlowAcceptsLegalCustomFlowReplacement()
    {
        var replacement = new CustomStartupSettingsState();
        var root = new FrameworkRootRuntime(
            startupExtensions:
            [
                new LateFlowReplacementExtension(replacement),
                new DefaultFlowStartupExtension()
            ]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var composition = root.GetService<ProjectDefaultRuntimeComposition>();
        var flow = composition.Capabilities.Single(entry => entry.Capability == ProjectDefaultRuntimeCapability.Flow);
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(
            ReferenceEquals(replacement, root.GetService<IDefaultStartupSettingsState>()),
            "The production extension must preserve a legal custom Flow implementation.");
        TestAssert.Equal(ProjectDefaultRuntimeSelection.ExplicitReplacement, flow.Selection);
        TestAssert.Equal(ProjectDefaultRuntimeCapabilityState.Ready, flow.State);
        TestAssert.True(flow.DiagnosticCode is null, "A legal custom Flow replacement must not be reported missing or invalid.");
    }

    public static void CoreBoundaryAndCompositionInventoryExcludeConcreteAndGameplayBindings()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var coreRoot = Path.Combine(repositoryRoot, "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var file in Directory.EnumerateFiles(coreRoot, "*.cs", SearchOption.AllDirectories))
        {
            var source = File.ReadAllText(file);
            RejectContains(source, "GameFrameworkAtGodot.ProjectDefault", file);
            RejectContains(source, "FairyGUI", file);
            RejectContains(source, "SoundManager", file);
        }

        AssertCorePublicApiIsPlain(typeof(IServiceRegistry).Assembly);

        var composition = CreateReadyComposition();
        var inventory = composition.Capabilities.Select(entry => entry.Capability).ToArray();
        TestAssert.Equal(4, inventory.Length);
        TestAssert.True(inventory.SequenceEqual(
            [
                ProjectDefaultRuntimeCapability.Flow,
                ProjectDefaultRuntimeCapability.Ui,
                ProjectDefaultRuntimeCapability.Audio,
                ProjectDefaultRuntimeCapability.Input
            ]), "Project Default registration inventory must contain only Flow/UI/Audio/Input.");

        var compositionSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "ProjectDefaultRuntimeComposition.cs"));
        RejectContains(compositionSource, "ICameraService", "ProjectDefaultRuntimeComposition.cs");
        RejectContains(compositionSource, "IEntityService", "ProjectDefaultRuntimeComposition.cs");
        RejectContains(compositionSource, "IEntityRuntimeAdapter", "ProjectDefaultRuntimeComposition.cs");

        var root = Boot(composition);
        TestAssert.Equal(
            FrameworkPackageCategory.Core,
            Descriptor(root.Context.Services, typeof(ICameraService)).Category);
        TestAssert.Equal(
            FrameworkPackageCategory.Core,
            Descriptor(root.Context.Services, typeof(IEntityService)).Category);
    }

    private static FrameworkRootRuntime Boot(ProjectDefaultRuntimeComposition composition)
    {
        var root = new FrameworkRootRuntime(
            [new RecordingCompositionExtension(composition, [])]);
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        return root;
    }

    private static ProjectDefaultRuntimeComposition CreateReadyComposition()
    {
        return new ProjectDefaultRuntimeComposition(
            () => new DefaultStartupSettingsState(),
            CreateUiService,
            CreateAudioService,
            CreateInputService);
    }

    private static ProjectDefaultRuntimeComposition CreateFailingComposition(
        ProjectDefaultRuntimeCapability failedCapability,
        FailureMode failureMode)
    {
        Func<IDefaultStartupSettingsState?> flowFactory = () => new DefaultStartupSettingsState();
        Func<IUiService?> uiFactory = CreateUiService;
        Func<IAudioService?> audioFactory = CreateAudioService;
        Func<IInputService?> inputFactory = CreateInputService;
        Func<IDefaultStartupSettingsState, bool> flowValidator = _ => true;
        Func<IUiService, bool> uiValidator = _ => true;
        Func<IAudioService, bool> audioValidator = _ => true;
        Func<IInputService, bool> inputValidator = _ => true;

        if (failureMode == FailureMode.FactoryException)
        {
            switch (failedCapability)
            {
                case ProjectDefaultRuntimeCapability.Flow: flowFactory = () => throw new InvalidOperationException("flow factory"); break;
                case ProjectDefaultRuntimeCapability.Ui: uiFactory = () => throw new InvalidOperationException("ui factory"); break;
                case ProjectDefaultRuntimeCapability.Audio: audioFactory = () => throw new InvalidOperationException("audio factory"); break;
                case ProjectDefaultRuntimeCapability.Input: inputFactory = () => throw new InvalidOperationException("input factory"); break;
            }
        }
        else if (failureMode == FailureMode.FactoryNull)
        {
            switch (failedCapability)
            {
                case ProjectDefaultRuntimeCapability.Flow: flowFactory = () => null; break;
                case ProjectDefaultRuntimeCapability.Ui: uiFactory = () => null; break;
                case ProjectDefaultRuntimeCapability.Audio: audioFactory = () => null; break;
                case ProjectDefaultRuntimeCapability.Input: inputFactory = () => null; break;
            }
        }
        else if (failureMode == FailureMode.ValidationFailed)
        {
            switch (failedCapability)
            {
                case ProjectDefaultRuntimeCapability.Flow: flowValidator = _ => false; break;
                case ProjectDefaultRuntimeCapability.Ui: uiValidator = _ => false; break;
                case ProjectDefaultRuntimeCapability.Audio: audioValidator = _ => false; break;
                case ProjectDefaultRuntimeCapability.Input: inputValidator = _ => false; break;
            }
        }
        else
        {
            switch (failedCapability)
            {
                case ProjectDefaultRuntimeCapability.Flow: flowValidator = _ => throw new InvalidOperationException("flow validator"); break;
                case ProjectDefaultRuntimeCapability.Ui: uiValidator = _ => throw new InvalidOperationException("ui validator"); break;
                case ProjectDefaultRuntimeCapability.Audio: audioValidator = _ => throw new InvalidOperationException("audio validator"); break;
                case ProjectDefaultRuntimeCapability.Input: inputValidator = _ => throw new InvalidOperationException("input validator"); break;
            }
        }

        return new ProjectDefaultRuntimeComposition(
            flowFactory,
            uiFactory,
            audioFactory,
            inputFactory,
            flowValidator,
            uiValidator,
            audioValidator,
            inputValidator);
    }

    private static IUiService CreateUiService()
    {
        return new GodotLoadingUiAdapter(new NoOpLoadingUiHost());
    }

    private static IAudioService CreateAudioService()
    {
        return new ResourceBackedAudioService(
            new AudioResourceCatalog([]),
            new NoOpAudioPlaybackAdapter());
    }

    private static IInputService CreateInputService()
    {
        return new GodotNativeInputAdapter(
            GodotNativeInputActionMap.CreateDefault(),
            new ReadyInputHost());
    }

    private static ServiceRegistrationOptions ProjectDefaultServiceOptions()
    {
        return new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);
    }

    private static ServiceRegistrationOptions ProjectDefaultAdapterOptions()
    {
        return new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);
    }

    private static ServiceDescriptor Descriptor(IServiceRegistry services, Type serviceType)
    {
        return services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static void AssertRuntimeReadyReplacementRejected(
        IServiceRegistry services,
        Type serviceType,
        Action replacement)
    {
        var before = Descriptor(services, serviceType);
        TestAssert.Throws<InvalidOperationException>(replacement);
        TestAssert.Equal(before, Descriptor(services, serviceType));
    }

    private static void AssertCorePublicApiIsPlain(Assembly coreAssembly)
    {
        foreach (var type in coreAssembly.GetExportedTypes())
        {
            if (type.Namespace is null ||
                !type.Namespace.StartsWith("GameFrameworkAtGodot.Core", StringComparison.Ordinal))
            {
                continue;
            }

            AssertAllowedType(type, type.FullName ?? type.Name);
            AssertAllowedType(type.BaseType, $"{type.FullName}:base");
            foreach (var contract in type.GetInterfaces())
            {
                AssertAllowedType(contract, $"{type.FullName}:interface");
            }

            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public))
            {
                AssertAllowedType(field.FieldType, $"{type.FullName}.{field.Name}");
            }

            foreach (var constructor in type.GetConstructors(BindingFlags.Instance | BindingFlags.Public))
            {
                foreach (var parameter in constructor.GetParameters())
                {
                    AssertAllowedType(parameter.ParameterType, $"{type.FullName}.ctor:{parameter.Name}");
                }
            }
            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public))
            {
                AssertAllowedType(property.PropertyType, $"{type.FullName}.{property.Name}");
            }

            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                AssertAllowedType(method.ReturnType, $"{type.FullName}.{method.Name}:return");
                foreach (var parameter in method.GetParameters())
                {
                    AssertAllowedType(parameter.ParameterType, $"{type.FullName}.{method.Name}:{parameter.Name}");
                }
            }
        }
    }

    private static void AssertAllowedType(Type? type, string owner)
    {
        if (type is null)
        {
            return;
        }

        var pending = new Stack<Type>();
        var visited = new HashSet<Type>();
        pending.Push(type);
        while (pending.Count > 0)
        {
            var candidate = pending.Pop();
            if (!visited.Add(candidate))
            {
                continue;
            }

            var name = candidate.FullName ?? candidate.Name;
            TestAssert.True(
                !name.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal) &&
                !name.Contains("FairyGUI", StringComparison.Ordinal) &&
                !name.Contains("SoundManager", StringComparison.Ordinal),
                $"Core public API leaks a concrete type at {owner}: {name}");

            if (candidate.HasElementType && candidate.GetElementType() is { } elementType)
            {
                pending.Push(elementType);
            }

            foreach (var argument in candidate.IsGenericType ? candidate.GetGenericArguments() : [])
            {
                pending.Push(argument);
            }
        }
    }

    private static void RejectContains(string source, string marker, string owner)
    {
        TestAssert.True(!source.Contains(marker, StringComparison.Ordinal), $"{owner} must not contain {marker}.");
    }

    private enum FailureMode
    {
        FactoryException,
        FactoryNull,
        ValidationFailed,
        ValidationException
    }

    private sealed class RecordingCompositionExtension : IFrameworkStartupExtension
    {
        private const string ProcedureId = "test.project_default.start";
        private readonly ProjectDefaultRuntimeComposition _composition;
        private readonly List<string> _events;

        public RecordingCompositionExtension(ProjectDefaultRuntimeComposition composition, List<string> events)
        {
            _composition = composition;
            _events = events;
        }

        public string ExtensionId => "test.project_default.composition";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            _events.Add("ProjectDefaultComposition");
            _composition.Compose(services);
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            procedureService.RegisterProcedure(
                new ProcedureDescriptor(
                    ProcedureId,
                    typeof(RecordingProcedure),
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    requiredServices: [],
                    optionalServices: []),
                new RecordingProcedure(_events));
            procedureService.ConfigureStartProcedure(ProcedureId);
            return FrameworkExtensionRegistrationResult.Success(ExtensionId, [ProcedureId], "Test Procedure registered.");
        }
    }

    private sealed class RecordingProcedure : IProcedure
    {
        private readonly List<string> _events;

        public RecordingProcedure(List<string> events)
        {
            _events = events;
        }

        public string ProcedureId => "test.project_default.start";

        public Task<bool> CanEnterAsync(IFrameworkContext context, ProcedureTransitionContext transition, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task EnterAsync(IFrameworkContext context, ProcedureTransitionContext transition, CancellationToken cancellationToken)
        {
            _events.Add("DefaultProcedureStart");
            return Task.CompletedTask;
        }

        public Task<bool> CanExitAsync(IFrameworkContext context, ProcedureTransitionContext transition, CancellationToken cancellationToken) => Task.FromResult(true);

        public Task ExitAsync(IFrameworkContext context, ProcedureTransitionContext transition, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task TickAsync(IFrameworkContext context, TimeSpan deltaTime, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class LateFlowReplacementExtension : IFrameworkStartupExtension
    {
        private readonly IDefaultStartupSettingsState _replacement;

        public LateFlowReplacementExtension(IDefaultStartupSettingsState replacement)
        {
            _replacement = replacement;
        }

        public string ExtensionId => "test.project_default.late_flow_replacement";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.Optional;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _replacement,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.Optional,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                [],
                "Late Flow replacement registered.");
        }
    }

    private sealed class CustomStartupSettingsState : IDefaultStartupSettingsState
    {
        public bool HasSettings => Current is not null;

        public DefaultStartupSettings? Current { get; private set; }

        public void Store(DefaultStartupSettings settings)
        {
            Current = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public void Clear()
        {
            Current = null;
        }
    }

    private sealed class CompositionLifecycleRecorder : IFrameworkService
    {
        private readonly List<string> _events;

        public CompositionLifecycleRecorder(List<string> events)
        {
            _events = events;
        }

        public string ServiceName => "TEST-CORE-RECORDER";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            _events.Add("CoreServicesReady");
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NoOpLoadingUiHost : IGodotLoadingUiSurfaceHost
    {
        public string HostName => "test.loading_ui";

        public int ActiveConnectionCount => 0;

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(UiHandle handle, object loadedResource, CancellationToken cancellationToken) => Task.FromResult(GodotLoadingUiSurfaceResult.Opened());

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(UiHandle handle, GodotLoadingUiStatusSnapshot snapshot, CancellationToken cancellationToken) => Task.FromResult(GodotLoadingUiSurfaceResult.Bound());

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken) => Task.FromResult(GodotLoadingUiSurfaceResult.Closed());

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NoOpAudioPlaybackAdapter : IAudioPlaybackAdapter
    {
        public string AdapterName => "test.audio";

        public Task<AudioPlaybackAdapterResult> PlayAsync(AudioPlaybackAdapterRequest request, CancellationToken cancellationToken) => Task.FromResult(AudioPlaybackAdapterResult.Playing(Guid.Parse("11111111-1111-1111-1111-111111111111")));

        public Task<AudioStopAdapterResult> StopAsync(AudioStopAdapterRequest request, CancellationToken cancellationToken) => Task.FromResult(AudioStopAdapterResult.Stopped());
    }

    private sealed class ReadyInputHost : IGodotNativeInputHost
    {
        public string HostName => "test.input";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public bool HasAction(string godotActionName) => true;

        public GodotNativeInputHostActionState ReadAction(string godotActionName) => new(false, false, false, 0f);
    }

    private sealed class MissingInputHost : IGodotNativeInputHost
    {
        public string HostName => "test.input.missing";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public bool HasAction(string godotActionName) => false;

        public GodotNativeInputHostActionState ReadAction(string godotActionName) =>
            throw new InvalidOperationException("Missing actions must not be sampled.");
    }

    private sealed class FailingInitializeUiService : IUiService
    {
        public string ServiceName => "TEST-UI-INITIALIZE-FAILURE";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public IReadOnlyList<UiHandle> OpenHandles => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("ui initialization failed");

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<UiOpenResult> OpenAsync(string uiKey, UiOpenOptions? options, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Failed UI must not open.");

        public Task<UiCloseResult> CloseAsync(UiHandle handle, UiCloseOptions? options, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Failed UI must not close.");

        public Task<UiCloseResult> CloseByKeyAsync(string uiKey, UiCloseOptions? options, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Failed UI must not close.");

        public bool IsOpen(string uiKey) => false;
    }

    private sealed class CountingFallbackUiService : IUiService
    {
        public string ServiceName => "TEST-COUNTING-CORE-UI-FALLBACK";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public IReadOnlyList<UiHandle> OpenHandles => [];

        public int OpenCount { get; private set; }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<UiOpenResult> OpenAsync(string uiKey, UiOpenOptions? options, CancellationToken cancellationToken)
        {
            OpenCount++;
            return Task.FromResult(UiOpenResult.AdapterUnavailable(uiKey, UiLayer.Loading, TimeSpan.Zero));
        }

        public Task<UiCloseResult> CloseAsync(UiHandle handle, UiCloseOptions? options, CancellationToken cancellationToken) =>
            Task.FromResult(UiCloseResult.UnknownHandle(handle, TimeSpan.Zero));

        public Task<UiCloseResult> CloseByKeyAsync(string uiKey, UiCloseOptions? options, CancellationToken cancellationToken) =>
            Task.FromResult(UiCloseResult.NotOpen(uiKey, TimeSpan.Zero));

        public bool IsOpen(string uiKey) => false;
    }
}

internal static class ProjectDefaultCompositionTestFactory
{
    public static ProjectDefaultRuntimeComposition Create(IUiService? uiService = null)
    {
        return new ProjectDefaultRuntimeComposition(
            () => new DefaultStartupSettingsState(),
            () => uiService ?? new GodotLoadingUiAdapter(new ReadyLoadingUiHost()),
            () => new ResourceBackedAudioService(
                ProjectDefaultAudioCatalog.CreateAudioCatalog(),
                new ReadyAudioPlaybackAdapter()),
            () => new GodotNativeInputAdapter(
                GodotNativeInputActionMap.CreateDefault(),
                new ReadyInputHost()));
    }

    private sealed class ReadyLoadingUiHost : IGodotLoadingUiSurfaceHost
    {
        public string HostName => "test.composition.ready_ui";

        public int ActiveConnectionCount => 0;

        public Task<GodotLoadingUiSurfaceResult> OpenAsync(UiHandle handle, object loadedResource, CancellationToken cancellationToken) =>
            Task.FromResult(GodotLoadingUiSurfaceResult.Opened());

        public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(UiHandle handle, GodotLoadingUiStatusSnapshot snapshot, CancellationToken cancellationToken) =>
            Task.FromResult(GodotLoadingUiSurfaceResult.Bound());

        public Task<GodotLoadingUiSurfaceResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken) =>
            Task.FromResult(GodotLoadingUiSurfaceResult.Closed());

        public Task ShutdownAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class ReadyAudioPlaybackAdapter : IAudioPlaybackAdapter
    {
        public string AdapterName => "test.composition.ready_audio";

        public Task<AudioPlaybackAdapterResult> PlayAsync(AudioPlaybackAdapterRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(AudioPlaybackAdapterResult.Playing(Guid.Parse("22222222-2222-2222-2222-222222222222")));

        public Task<AudioStopAdapterResult> StopAsync(AudioStopAdapterRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(AudioStopAdapterResult.Stopped());
    }

    private sealed class ReadyInputHost : IGodotNativeInputHost
    {
        public string HostName => "test.composition.ready_input";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public bool HasAction(string godotActionName) => true;

        public GodotNativeInputHostActionState ReadAction(string godotActionName) => new(false, false, false, 0f);
    }
}
