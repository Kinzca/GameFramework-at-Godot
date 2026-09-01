using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class DefaultFlowInputNavigationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-input-default-flow-navigation.md";
    private const string StoryRelativePath =
        "ccgs-data/production/epics/gf-input-contract-default-godot-adapter/story-004-default-flow-and-fairygui-navigation-input-evidence.md";
    private const string EpicRelativePath =
        "ccgs-data/production/epics/gf-input-contract-default-godot-adapter/EPIC.md";

    public static void InputActionsDriveHomeGuideHomeRoute()
    {
        var fixture = CreateFixture();
        var input = new ScriptedInputService();
        input.Set(InputDefaultActionKeys.Confirm, Available(InputDefaultActionKeys.Confirm, pressedThisFrame: true));
        input.Set(InputDefaultActionKeys.Cancel, Available(InputDefaultActionKeys.Cancel, pressedThisFrame: true));
        var route = new DefaultFlowInputNavigationIntegration(
            fixture.TemplateStack,
            input,
            fixture.Diagnostics,
            fixture.ProbeLines.Add);

        var result = route.RunHomeGuideHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", string.Join(" -> ", result.VisualPath));
        TestAssert.Equal("NONE", result.FallbackDecision);
        TestAssert.Equal(2, result.ActionRecords.Count);
        TestAssert.Equal(InputDefaultActionKeys.Confirm, result.ActionRecords[0].ActionKey);
        TestAssert.Equal(DefaultFlowInputNavigationTrigger.InputAction, result.ActionRecords[0].Trigger);
        TestAssert.Equal(InputActionStatus.Available, result.ActionRecords[0].InputStatus);
        TestAssert.True(result.ActionRecords[0].PressedThisFrame, "Confirm should be consumed from the input snapshot.");
        TestAssert.Equal(InputDefaultActionKeys.Cancel, result.ActionRecords[1].ActionKey);
        TestAssert.Equal(DefaultFlowInputNavigationTrigger.InputAction, result.ActionRecords[1].Trigger);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(0, fixture.TemplateStack.Router.BackStack.Count);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, fixture.TemplateStack.Stack.Top!.UiKey);
        TestAssert.True(
            fixture.ProbeLines.Any(line =>
                line.Contains("GF_INPUT_NAV:", StringComparison.Ordinal) &&
                line.Contains("action_key=default.confirm", StringComparison.Ordinal) &&
                line.Contains("trigger=InputAction", StringComparison.Ordinal)),
            "Confirm input navigation should emit a plain probe line.");
        TestAssert.True(
            fixture.ProbeLines.Any(line =>
                line.Contains("action_key=default.cancel", StringComparison.Ordinal) &&
                line.Contains("trigger=InputAction", StringComparison.Ordinal)),
            "Cancel input navigation should emit a plain probe line.");
    }

    public static void RuntimeInputEventsDriveAlreadyOpenHomeGuideRoute()
    {
        var fixture = CreateFixture();
        var startup = fixture.TemplateStack.RunAsync(
                runAutomatedNavigation: false,
                CancellationToken.None,
                loadingAlreadyCompleted: true)
            .GetAwaiter().GetResult();
        TestAssert.True(startup.Succeeded, startup.Message);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);

        var eventBus = new EventBus();
        eventBus.InitializeAsync(fixture.Context, CancellationToken.None).GetAwaiter().GetResult();
        var operations = new ProjectDefaultCapabilityOperationStore();
        using var consumer = new DefaultFlowInputNavigationRuntimeConsumer(
            fixture.TemplateStack,
            eventBus,
            new ImmediateDefaultUiThreadDispatcher(),
            fixture.Diagnostics,
            operations);

        eventBus.Publish(new InputActionTriggeredEvent(
            InputDefaultActionKeys.Confirm,
            InputDeviceFamily.KeyboardMouse,
            1f));
        consumer.LastOperation.GetAwaiter().GetResult();
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.GuideRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);

        eventBus.Publish(new InputActionTriggeredEvent(
            InputDefaultActionKeys.Cancel,
            InputDeviceFamily.KeyboardMouse,
            1f));
        consumer.LastOperation.GetAwaiter().GetResult();
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(2, operations.Recent.Count);
        TestAssert.True(operations.Recent.All(result => result.Succeeded && result.Capability == "UI"), "Runtime confirm/cancel navigation must expose successful UI operations.");

        consumer.StopAsync().GetAwaiter().GetResult();
        eventBus.Publish(new InputActionTriggeredEvent(
            InputDefaultActionKeys.Confirm,
            InputDeviceFamily.KeyboardMouse,
            1f));
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);
        TestAssert.Equal(2, operations.Recent.Count);
    }

    public static void RuntimeInputShutdownWaitsAndDiscardsQueuedNavigation()
    {
        var fixture = CreateFixture();
        var startup = fixture.TemplateStack.RunAsync(
                runAutomatedNavigation: false,
                CancellationToken.None,
                loadingAlreadyCompleted: true)
            .GetAwaiter().GetResult();
        TestAssert.True(startup.Succeeded, startup.Message);

        var eventBus = new EventBus();
        eventBus.InitializeAsync(fixture.Context, CancellationToken.None).GetAwaiter().GetResult();
        var dispatcher = new GatedDefaultUiThreadDispatcher();
        var operations = new ProjectDefaultCapabilityOperationStore();
        var consumer = new DefaultFlowInputNavigationRuntimeConsumer(
            fixture.TemplateStack,
            eventBus,
            dispatcher,
            fixture.Diagnostics,
            operations);

        eventBus.Publish(new InputActionTriggeredEvent(
            InputDefaultActionKeys.Confirm,
            InputDeviceFamily.KeyboardMouse,
            1f));
        eventBus.Publish(new InputActionTriggeredEvent(
            InputDefaultActionKeys.Cancel,
            InputDeviceFamily.KeyboardMouse,
            1f));

        TestAssert.Equal(1, dispatcher.DispatchCount);
        var stopTask = consumer.StopAsync();
        TestAssert.True(!stopTask.IsCompleted, "Shutdown must wait for the active dispatch and its queued successor.");
        dispatcher.Release();
        stopTask.GetAwaiter().GetResult();

        TestAssert.Equal(1, dispatcher.DispatchCount);
        TestAssert.Equal(0, operations.Recent.Count);
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);
    }

    public static void MissingInputAdapterFallsBackToGeneratedButtonRoute()
    {
        var fixture = CreateFixture();
        var route = new DefaultFlowInputNavigationIntegration(
            fixture.TemplateStack,
            inputService: null,
            fixture.Diagnostics,
            fixture.ProbeLines.Add);

        var result = route.RunHomeGuideHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal("Loading -> Home -> Guide -> Home", string.Join(" -> ", result.VisualPath));
        TestAssert.Equal("BUTTON_ROUTE_FALLBACK_INPUT_UNAVAILABLE", result.FallbackDecision);
        TestAssert.Equal(2, result.ActionRecords.Count);
        TestAssert.True(
            result.ActionRecords.All(record => record.Trigger == DefaultFlowInputNavigationTrigger.FallbackButtonRoute),
            "Missing input adapter should use the existing generated UI route as fallback.");
        TestAssert.True(
            result.ActionRecords.All(record => record.InputStatus == InputActionStatus.FallbackUnavailable),
            "Missing input adapter evidence should record fallback-unavailable action state.");
        TestAssert.True(
            result.ActionRecords.All(record => record.FallbackStatus == InputFallbackStatus.FallbackActive),
            "Missing input adapter evidence should record fallback-active service state.");
        TestAssert.Equal(FairyGuiUiFormTemplateStackIntegration.HomeRouteId, fixture.TemplateStack.Router.ActiveScreen!.RouteId);
        TestAssert.True(
            fixture.ProbeLines.Any(line => line.Contains("trigger=FallbackButtonRoute", StringComparison.Ordinal)),
            "Fallback route should emit a plain probe line instead of a false input pass.");
    }

    private sealed class GatedDefaultUiThreadDispatcher : IDefaultUiThreadDispatcher
    {
        private readonly TaskCompletionSource<bool> _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int DispatchCount { get; private set; }

        public Task DispatchAsync(Func<Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            DispatchCount++;
            return DispatchCoreAsync(action);
        }

        public void Release() => _release.TrySetResult(true);

        private async Task DispatchCoreAsync(Func<Task> action)
        {
            await _release.Task.ConfigureAwait(false);
            await action().ConfigureAwait(false);
        }
    }

    public static void AvailableInputActionWithoutPressRecordsClearFailure()
    {
        var fixture = CreateFixture();
        var input = new ScriptedInputService();
        input.Set(InputDefaultActionKeys.Confirm, Available(InputDefaultActionKeys.Confirm, pressedThisFrame: false));
        input.Set(InputDefaultActionKeys.Cancel, Available(InputDefaultActionKeys.Cancel, pressedThisFrame: true));
        var route = new DefaultFlowInputNavigationIntegration(
            fixture.TemplateStack,
            input,
            fixture.Diagnostics,
            fixture.ProbeLines.Add);

        var result = route.RunHomeGuideHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!result.Succeeded, "Available-but-not-triggered input should not be reported as a route pass.");
        TestAssert.Equal(DefaultFlowInputNavigationStatus.GuideFailed, result.Status);
        TestAssert.Equal("Loading -> Home", string.Join(" -> ", result.VisualPath));
        TestAssert.Equal("NONE", result.FallbackDecision);
        TestAssert.Equal("gf.input.default_flow.action_not_triggered", result.FirstFailureCode!);
        TestAssert.Equal(1, result.ActionRecords.Count);
        TestAssert.Equal(InputDefaultActionKeys.Confirm, result.ActionRecords[0].ActionKey);
        TestAssert.Equal(DefaultFlowInputNavigationTrigger.InputAction, result.ActionRecords[0].Trigger);
        TestAssert.Equal(InputActionStatus.Available, result.ActionRecords[0].InputStatus);
        TestAssert.True(!result.ActionRecords[0].PressedThisFrame, "The failed evidence should preserve pressed_this_frame=false.");
        TestAssert.True(!result.ActionRecords[0].NavigationSucceeded, "The record should not claim navigation success.");
    }

    public static void InputNavigationPayloadsAndSourceKeepBoundaries()
    {
        foreach (var type in PlainInputNavigationTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }
        }

        var source = ReadRepositoryFile("packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowInputNavigationIntegration.cs");
        var coreInputContractText = string.Join(
            "\n",
            new[]
            {
                "src/GameFramework.Runtime.Core/Runtime/IInputService.cs",
                "src/GameFramework.Runtime.Core/Runtime/InputActionKey.cs",
                "src/GameFramework.Runtime.Core/Runtime/InputDefaultActionKeys.cs",
                "src/GameFramework.Runtime.Core/Runtime/InputActionState.cs",
                "src/GameFramework.Runtime.Core/Runtime/FallbackInputService.cs",
                "src/GameFramework.Runtime.Core/Runtime/InputProfileDescriptor.cs",
                "src/GameFramework.Runtime.Core/Runtime/InputValidationReport.cs"
            }.Select(ReadRepositoryFile));

        foreach (var token in new[] { "using Godot", "Godot.Input", "InputEvent", "InputMap.", "InputHelper" })
        {
            RejectContains(source, token, "DefaultFlowInputNavigationIntegration.cs");
            RejectContains(coreInputContractText, token, "Core input contract source");
        }

        TestAssert.True(
            source.Contains("IInputService", StringComparison.Ordinal) &&
            source.Contains("InputDefaultActionKeys.Confirm", StringComparison.Ordinal) &&
            source.Contains("InputDefaultActionKeys.Cancel", StringComparison.Ordinal),
            "Input navigation should consume framework input contract action keys.");
        TestAssert.True(
            source.Contains("FallbackButtonRoute", StringComparison.Ordinal),
            "Input navigation should keep the generated UI route fallback explicit.");
    }

    public static void EvidenceDocumentsInputNavigationBoundaries()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "GF_INPUT_STORY_004_DEFAULT_FLOW_NAVIGATION_READY", "Evidence should include the Story 004 marker.");
        RequireContains(evidence, "DefaultFlowInputNavigationTests", "Evidence should name the new test file.");
        RequireContains(evidence, "Loading -> Home -> Guide -> Home", "Evidence should document the target visual route.");
        RequireContains(evidence, "Automated C# route-level proof", "Evidence should distinguish automated route proof.");
        RequireContains(evidence, "Godot editor/manual input walkthrough: NOT RUN", "Evidence should avoid false manual input claims.");
        RequireContains(evidence, "Input Helper adapter behavior: NOT RUN", "Evidence should keep Input Helper out of scope.");
        RequireContains(evidence, "BUTTON_ROUTE_FALLBACK_INPUT_UNAVAILABLE", "Evidence should document fallback behavior.");
        RequireContains(story, "DefaultFlowInputNavigationTests.cs", "Story should cite the implemented test file.");
        RequireContains(epic, "004 | [Default Flow And FairyGUI Navigation Input Evidence]", "Epic should keep Story 004 listed.");
    }

    private static IReadOnlyList<Type> PlainInputNavigationTypes()
    {
        return
        [
            typeof(DefaultFlowInputNavigationIntegration),
            typeof(DefaultFlowInputNavigationResult),
            typeof(DefaultFlowInputNavigationStatus),
            typeof(DefaultFlowInputNavigationActionRecord),
            typeof(DefaultFlowInputNavigationTrigger)
        ];
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        yield return effectiveType;

        if (effectiveType.HasElementType && effectiveType.GetElementType() is { } elementType)
        {
            foreach (var nested in FlattenType(elementType))
            {
                yield return nested;
            }
        }

        if (effectiveType.IsGenericType)
        {
            foreach (var argument in effectiveType.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void AssertNoForbiddenRuntimeType(Type owner, Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        var fullName = effectiveType.FullName ?? effectiveType.Name;
        TestAssert.True(
            !fullName.StartsWith("Godot.", StringComparison.Ordinal) &&
            !fullName.Contains("InputEvent", StringComparison.OrdinalIgnoreCase) &&
            !fullName.Contains("InputMap", StringComparison.OrdinalIgnoreCase) &&
            !fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase),
            $"{owner.Name} exposes forbidden input runtime type {fullName}.");
    }

    private static InputActionState Available(string actionKey, bool pressedThisFrame)
    {
        return new InputActionState(
            actionKey,
            pressed: pressedThisFrame,
            pressedThisFrame,
            releasedThisFrame: false,
            strength: pressedThisFrame ? 1f : 0f,
            InputActionStatus.Available,
            errorCode: null,
            "Input action available.");
    }

    private static IntegrationFixture CreateFixture(ResourceCatalog? catalog = null)
    {
        var host = new RecordingIntegratedFairyGuiHost();
        var diagnostics = new DiagnosticsService();
        var resourceAdapter = new RecordingResourceLoadAdapter();
        var resourceService = new ResourceService(catalog ?? FairyGuiUiFormResourceCatalog.CreateUiFormRouteCatalog(), resourceAdapter);
        var uiService = new FairyGuiUiFormAdapter(
            FairyGuiUiFormRegistry.Create(FairyGuiUiFormResourceCatalog.CreateUiFormRouteDescriptors()),
            host,
            CreateSequentialGuidFactory());
        var services = new ServiceRegistry();
        services.Register<IDiagnosticsService>(diagnostics, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IResourceService>(resourceService, new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        services.Register<IUiService>(uiService, new ServiceRegistrationOptions(FrameworkPackageCategory.ProjectDefault, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        var context = new FrameworkContext(services, diagnostics);
        services.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        var probeLines = new List<string>();
        var templateStack = FairyGuiUiFormTemplateStackIntegration.CreateDefault(
            uiService,
            host,
            resourceService,
            diagnostics,
            CreateSequentialGuidFactory(),
            probeLines.Add);
        return new IntegrationFixture(host, diagnostics, resourceAdapter, resourceService, uiService, services, context, templateStack, probeLines);
    }

    private static Func<Guid> CreateSequentialGuidFactory()
    {
        var next = 1;
        return () =>
        {
            var text = next.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            next++;
            return Guid.Parse("abababab-abab-abab-abab-" + text);
        };
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string source, string token, string path)
    {
        TestAssert.True(!source.Contains(token, StringComparison.Ordinal), $"{path} should not contain {token}.");
    }

    private sealed record IntegrationFixture(
        RecordingIntegratedFairyGuiHost Host,
        DiagnosticsService Diagnostics,
        RecordingResourceLoadAdapter ResourceAdapter,
        ResourceService ResourceService,
        FairyGuiUiFormAdapter UiService,
        ServiceRegistry Services,
        IFrameworkContext Context,
        FairyGuiUiFormTemplateStackIntegration TemplateStack,
        List<string> ProbeLines);

    private sealed class ScriptedInputService : IInputService
    {
        private readonly Dictionary<string, InputActionState> _states = new(StringComparer.Ordinal);

        public string ServiceName => "TEST-INPUT";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public string ActiveProfileId => "test.profile";

        public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.KeyboardMouse;

        public InputFallbackStatus FallbackStatus => InputFallbackStatus.ConcreteAdapter;

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            _ = context;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public InputActionState GetActionState(string actionKey)
        {
            return _states.TryGetValue(actionKey, out var state)
                ? state
                : InputActionState.FallbackUnavailable(actionKey);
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
            return GetActionState(positiveActionKey).Strength - GetActionState(negativeActionKey).Strength;
        }

        public InputVector2 GetVector(
            string leftActionKey,
            string rightActionKey,
            string upActionKey,
            string downActionKey)
        {
            return new InputVector2(
                GetAxis(leftActionKey, rightActionKey),
                GetAxis(downActionKey, upActionKey));
        }

        public bool TryGetPromptGlyphKey(string actionKey, out string glyphKey)
        {
            _ = actionKey;
            glyphKey = string.Empty;
            return false;
        }

        public InputValidationReport ValidateProfile(InputProfileDescriptor profile)
        {
            return InputProfileValidation.Validate(profile);
        }

        public Task<InputProfileApplyResult> ApplyProfileAsync(string profileId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new InputProfileApplyResult(
                profileId,
                InputProfileApplyStatus.Applied,
                errorCode: null,
                "Input profile applied by test input service."));
        }

        public void Set(string actionKey, InputActionState state)
        {
            _states[actionKey] = state;
        }
    }

    private sealed class RecordingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.default_flow_input_navigation.resource";

        public List<ResourceLoadAdapterRequest> Requests { get; } = [];

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new byte[] { 1, 2, 3, 4 }));
        }
    }

    private sealed class RecordingIntegratedFairyGuiHost :
        IFairyGuiUiFormSurfaceHost,
        IFairyGuiTemplateUiFormBindingHost
    {
        private readonly HashSet<Guid> _openInstanceIds = [];

        public string HostName => "test.default_flow_input_navigation.host";

        public int ActiveSurfaceCount => _openInstanceIds.Count;

        public FairyGuiTemplateUiFormBindingResult LoadingResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeTextResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeLanguageSwitchResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideContentResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideBackNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public List<FairyGuiUiFormSurfaceRequest> OpenRequests { get; } = [];

        public List<UiHandle> CloseRequests { get; } = [];

        public List<FairyGuiTemplateLoadingBindingRequest> LoadingRequests { get; } = [];

        public List<FairyGuiTemplateHomeTextBindingRequest> HomeTextRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> HomeNavigationRequests { get; } = [];

        public List<FairyGuiTemplateLanguageSwitchBindingRequest> HomeLanguageSwitchRequests { get; } = [];

        public List<FairyGuiTemplateGuideContentBindingRequest> GuideContentRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> GuideBackNavigationRequests { get; } = [];

        public Task<FairyGuiUiFormSurfaceResult> OpenAsync(
            FairyGuiUiFormSurfaceRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            OpenRequests.Add(request);
            _openInstanceIds.Add(request.Handle.InstanceId);
            return Task.FromResult(FairyGuiUiFormSurfaceResult.Opened());
        }

        public Task<FairyGuiUiFormSurfaceResult> CloseAsync(
            UiHandle handle,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CloseRequests.Add(handle);
            if (!_openInstanceIds.Remove(handle.InstanceId))
            {
                return Task.FromResult(FairyGuiUiFormSurfaceResult.UnknownInstance());
            }

            return Task.FromResult(FairyGuiUiFormSurfaceResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openInstanceIds.Clear();
            return Task.CompletedTask;
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
            FairyGuiTemplateLoadingBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadingRequests.Add(request);
            return Task.FromResult(LoadingResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
            FairyGuiTemplateHomeTextBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeTextRequests.Add(request);
            return Task.FromResult(HomeTextResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeNavigationRequests.Add(request);
            return Task.FromResult(HomeNavigationResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
            FairyGuiTemplateLanguageSwitchBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeLanguageSwitchRequests.Add(request);
            return Task.FromResult(HomeLanguageSwitchResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
            FairyGuiTemplateGuideContentBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideContentRequests.Add(request);
            return Task.FromResult(GuideContentResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideBackNavigationRequests.Add(request);
            return Task.FromResult(GuideBackNavigationResult);
        }
    }
}
