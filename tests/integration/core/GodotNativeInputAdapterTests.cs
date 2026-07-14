using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotNativeInputAdapterTests
{
    private const string StoryRelativePath =
        "ccgs-data/production/epics/gf-input-contract-default-godot-adapter/story-003-godot-native-input-adapter-and-default-action-map-boundary.md";

    public static void GodotNativeInputAdapterStaysBehindCoreBoundary()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var file in Directory.EnumerateFiles(runtimeRoot, "*.cs"))
        {
            var source = File.ReadAllText(file);
            RejectContains(source, "using GameFrameworkAtGodot.ProjectDefault", file);
            RejectContains(source, "Godot.Input", file);
            RejectContains(source, "InputEvent", file);
            RejectContains(source, "InputHelper", file);
            RejectContains(source, "InputMap.", file);
        }

        AssertPublicApiIsPlain(typeof(IInputService));
        AssertPublicApiIsPlain(typeof(InputActionState));
        AssertPublicApiIsPlain(typeof(InputProfileDescriptor));
        AssertPublicApiIsPlain(typeof(InputDeviceChangedEvent));
        AssertPublicApiIsPlain(typeof(InputActionTriggeredEvent));
    }

    public static void GodotNativeInputAdapterMapsStableKeysToAdapterLocalActions()
    {
        var map = CreateTestActionMap();
        var host = new RecordingGodotInputHost();
        host.Set("godot_confirm", new GodotNativeInputHostActionState(true, true, false, 1f));
        host.Set("godot_cancel", new GodotNativeInputHostActionState(false, false, true, 0f));
        host.Set("godot_pause", new GodotNativeInputHostActionState(false, false, false, 0f));
        host.Set("godot_move_x", new GodotNativeInputHostActionState(true, false, false, 1f));
        host.Set("godot_move_y", new GodotNativeInputHostActionState(true, false, false, 0.5f));
        host.Set("godot_left", new GodotNativeInputHostActionState(false, false, false, 0f));
        host.Set("godot_right", new GodotNativeInputHostActionState(true, false, false, 1f));
        host.Set("godot_up", new GodotNativeInputHostActionState(true, false, false, 1f));
        host.Set("godot_down", new GodotNativeInputHostActionState(false, false, false, 0f));
        var fixture = CreateInitializedFixture(map, host);

        var confirm = fixture.Input.GetActionState(InputDefaultActionKeys.Confirm);
        var cancel = fixture.Input.GetActionState(InputDefaultActionKeys.Cancel);
        var moveX = fixture.Input.GetActionState(InputDefaultActionKeys.MoveX);
        var axis = fixture.Input.GetAxis(InputDefaultActionKeys.MoveY, InputDefaultActionKeys.MoveX);
        var vector = fixture.Input.GetVector(
            GodotNativeInputActionMap.MoveLeft,
            GodotNativeInputActionMap.MoveRight,
            GodotNativeInputActionMap.MoveUp,
            GodotNativeInputActionMap.MoveDown);

        TestAssert.Equal(InputFallbackStatus.ConcreteAdapter, fixture.Input.FallbackStatus);
        TestAssert.Equal(InputActionStatus.Available, confirm.Status);
        TestAssert.True(confirm.Pressed, "Confirm should read from the adapter-local Godot action.");
        TestAssert.True(confirm.PressedThisFrame, "Confirm just-pressed should be preserved in the snapshot.");
        TestAssert.True(cancel.ReleasedThisFrame, "Cancel just-released should be preserved in the snapshot.");
        TestAssert.True(
            host.ReadActionNames.Contains("godot_confirm", StringComparer.Ordinal),
            "Confirm should be sampled through the adapter-local Godot action name.");
        TestAssert.Equal("godot_move_x", host.ReadActionNames.Single(name => name == "godot_move_x"));
        AssertNear(1f, moveX.Strength, "MoveX should expose normalized host strength.");
        AssertNear(0.5f, axis, "Axis should be computed from snapshot strengths.");
        AssertNear(1f, vector.X, "Vector X should be computed from right-left snapshot strengths.");
        AssertNear(1f, vector.Y, "Vector Y should be computed from up-down snapshot strengths.");
    }

    public static void GodotNativeInputAdapterExposesSnapshotAndPromptGlyphs()
    {
        var host = new RecordingGodotInputHost();
        foreach (var godotActionName in CreateTestActionMap().GodotActionNamesByActionKey.Values)
        {
            host.Set(godotActionName, new GodotNativeInputHostActionState(false, false, false, 0f));
        }

        host.Set("godot_confirm", new GodotNativeInputHostActionState(true, true, false, 1f));
        var fixture = CreateInitializedFixture(CreateTestActionMap(), host);
        var initial = fixture.Input.GetActionState(InputDefaultActionKeys.Confirm);
        host.Set("godot_confirm", new GodotNativeInputHostActionState(false, false, true, 0f));
        var beforeResample = fixture.Input.GetActionState(InputDefaultActionKeys.Confirm);

        fixture.Input.UpdateFrame(2);
        var sampled = fixture.Input.SampleSnapshot();
        var afterResample = fixture.Input.GetActionState(InputDefaultActionKeys.Confirm);
        var glyphFound = fixture.Input.TryGetPromptGlyphKey(InputDefaultActionKeys.Confirm, out var glyphKey);

        TestAssert.True(initial.Pressed, "Initial sample should read the host's first state.");
        TestAssert.True(beforeResample.Pressed, "Reads should come from the cached snapshot until the next engine-frame update.");
        TestAssert.True(afterResample.ReleasedThisFrame, "The next engine-frame update should expose the latest host state.");
        TestAssert.True(glyphFound, "Adapter should expose prompt glyph keys from the plain profile.");
        TestAssert.Equal("glyph.keyboard.enter", glyphKey);
        TestAssert.True(sampled.Any(state => state.ActionKey == InputDefaultActionKeys.Confirm), "Snapshot should expose plain action states.");
        TestAssert.True(
            fixture.Diagnostics.Recent().All(record => !record.BlocksBoot),
            "Godot-native input diagnostics should not block Core boot.");
    }

    public static void GodotNativeInputAdapterReplacementObeysLifecycle()
    {
        var adapter = new GodotNativeInputAdapter(CreateTestActionMap(), CreateHostWithAllActions());
        var root = new FrameworkRootRuntime([new GodotInputAdapterStartupExtension(adapter)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IInputService>();
        var descriptor = root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == typeof(IInputService));
        var lateReplacement = new GodotNativeInputAdapter(CreateTestActionMap(), CreateHostWithAllActions());
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.True(ReferenceEquals(adapter, resolved), "Godot-native input adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(GodotNativeInputAdapter), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackInputService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Godot-native adapter should stay in the replaceable slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default input adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IInputService>(lateReplacement, replacementOptions));
        TestAssert.True(ReferenceEquals(adapter, root.GetService<IInputService>()), "Late replacement rejection should preserve the active adapter.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void GodotNativeInputAdapterReportsMissingInputMapActionsWithoutBootFailure()
    {
        var host = CreateHostWithAllActions();
        host.Remove("godot_confirm");
        var root = new FrameworkRootRuntime([new GodotInputAdapterStartupExtension(new GodotNativeInputAdapter(CreateTestActionMap(), host))]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var input = root.GetService<IInputService>();
        var confirm = input.GetActionState(InputDefaultActionKeys.Confirm);
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var diagnostic = diagnostics.Last(record => record.Code == "gf.input.godot.action_missing");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(InputActionStatus.FallbackUnavailable, confirm.Status);
        TestAssert.Equal("gf.input.godot.action_missing", confirm.ErrorCode);
        TestAssert.Equal("GF-INPUT", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing adapter-local InputMap actions must not block Core boot.");
        TestAssert.Equal(InputDefaultActionKeys.Confirm, diagnostic.Context["action_key"]);
        TestAssert.Equal("godot_confirm", diagnostic.Context["godot_action_name"]);
        TestAssert.True(diagnostic.Actions.Count > 0, "InputMap diagnostics should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0011"), "InputMap diagnostics should link the input ADR.");
        TestAssert.True(
            root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
                .BlockingDiagnostics.All(record => record.SystemId != "GF-INPUT"),
            "InputMap drift must stay degraded/non-blocking for this story.");
    }

    public static void GodotNativeInputAdapterEvidenceSeparatesAutomatedCoverage()
    {
        var story = File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), ToSystemPath(StoryRelativePath)));

        RequireEvidence(story, "Godot editor/headless runtime input walkthrough: NOT RUN");
        RequireEvidence(story, "Automated C# host-adapter tests");
        RequireEvidence(story, "No Input Helper runtime adapter is claimed");
    }

    private static GodotInputFixture CreateInitializedFixture(
        GodotNativeInputActionMap map,
        RecordingGodotInputHost host)
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var input = new GodotNativeInputAdapter(map, host);
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<ISettingsService>(
            new SettingsService(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            new EventBus(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IInputService>(
            input,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(0, host.ReadActionNames.Count);
        input.UpdateFrame(1);
        return new GodotInputFixture(input, diagnostics);
    }

    private static GodotNativeInputActionMap CreateTestActionMap()
    {
        var mappings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [InputDefaultActionKeys.Confirm] = "godot_confirm",
            [InputDefaultActionKeys.Cancel] = "godot_cancel",
            [InputDefaultActionKeys.Pause] = "godot_pause",
            [InputDefaultActionKeys.MoveX] = "godot_move_x",
            [InputDefaultActionKeys.MoveY] = "godot_move_y",
            [GodotNativeInputActionMap.MoveLeft] = "godot_left",
            [GodotNativeInputActionMap.MoveRight] = "godot_right",
            [GodotNativeInputActionMap.MoveUp] = "godot_up",
            [GodotNativeInputActionMap.MoveDown] = "godot_down"
        };

        var profile = new InputProfileDescriptor(
            "default.keyboard_mouse",
            mappings.Keys.ToArray(),
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                [InputDefaultActionKeys.MoveX] = 0.1f,
                [InputDefaultActionKeys.MoveY] = 0.1f,
                [GodotNativeInputActionMap.MoveLeft] = 0.1f,
                [GodotNativeInputActionMap.MoveRight] = 0.1f,
                [GodotNativeInputActionMap.MoveUp] = 0.1f,
                [GodotNativeInputActionMap.MoveDown] = 0.1f
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [InputDefaultActionKeys.Confirm] = "glyph.keyboard.enter",
                [InputDefaultActionKeys.Cancel] = "glyph.keyboard.escape",
                [InputDefaultActionKeys.Pause] = "glyph.keyboard.escape"
            });

        return new GodotNativeInputActionMap("test.godot_native", profile, mappings);
    }

    private static RecordingGodotInputHost CreateHostWithAllActions()
    {
        var host = new RecordingGodotInputHost();
        foreach (var godotActionName in CreateTestActionMap().GodotActionNamesByActionKey.Values)
        {
            host.Set(godotActionName, new GodotNativeInputHostActionState(false, false, false, 0f));
        }

        host.Set("godot_confirm", new GodotNativeInputHostActionState(true, true, false, 1f));
        return host;
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(
                !fullName.StartsWith("Godot.", StringComparison.Ordinal) &&
                !fullName.Contains("InputEvent", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("InputMap", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase),
                $"{type.Name} should not expose engine or middleware type {fullName}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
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
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static void RejectContains(string source, string token, string path)
    {
        TestAssert.True(!source.Contains(token, StringComparison.Ordinal), $"{path} should not contain {token}.");
    }

    private static void RequireEvidence(string source, string token)
    {
        TestAssert.True(source.Contains(token, StringComparison.Ordinal), "Evidence should contain: " + token);
    }

    private static void AssertNear(float expected, float actual, string message)
    {
        TestAssert.True(Math.Abs(expected - actual) < 0.0001f, message + $" Expected {expected}, got {actual}.");
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private sealed record GodotInputFixture(
        GodotNativeInputAdapter Input,
        IDiagnosticsService Diagnostics);

    private sealed class GodotInputAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IInputService _inputService;

        public GodotInputAdapterStartupExtension(IInputService inputService)
        {
            _inputService = inputService;
        }

        public string ExtensionId => "projectdefault.input.godot_native.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _inputService,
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
                [InputDefaultActionKeys.Confirm],
                "Godot-native input adapter registered for lifecycle tests.");
        }
    }

    private sealed class RecordingGodotInputHost : IGodotNativeInputHost
    {
        private readonly Dictionary<string, GodotNativeInputHostActionState> _states = new(StringComparer.Ordinal);

        public string HostName => "test.godot.input";

        public InputDeviceFamily CurrentDeviceFamily { get; set; } = InputDeviceFamily.KeyboardMouse;

        public List<string> ReadActionNames { get; } = [];

        public bool HasAction(string godotActionName)
        {
            return _states.ContainsKey(godotActionName);
        }

        public GodotNativeInputHostActionState ReadAction(string godotActionName)
        {
            ReadActionNames.Add(godotActionName);
            return _states[godotActionName];
        }

        public void Set(string godotActionName, GodotNativeInputHostActionState state)
        {
            _states[godotActionName] = state;
        }

        public void Remove(string godotActionName)
        {
            _states.Remove(godotActionName);
        }
    }
}
