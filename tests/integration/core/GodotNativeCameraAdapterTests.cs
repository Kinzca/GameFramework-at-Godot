using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class GodotNativeCameraAdapterTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-camera-godot-native-adapter.md";
    private const string StoryRelativePath =
        "ccgs-data/production/epics/gf-camera-contract-default-phantom-adapter/story-003-godot-native-camera-adapter-baseline-and-scene-evidence.md";

    public static void GodotNativeCameraAdapterStaysBehindCoreBoundary()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var file in Directory.EnumerateFiles(runtimeRoot, "*.cs"))
        {
            var source = File.ReadAllText(file);
            RejectContains(source, "using GameFrameworkAtGodot.ProjectDefault", file);
            RejectContains(source, "Camera2D", file);
            RejectContains(source, "Camera3D", file);
            RejectContains(source, "PhantomCamera", file);
            RejectContains(source, "Viewport", file);
        }

        AssertPublicApiIsPlain(typeof(ICameraService));
        AssertPublicApiIsPlain(typeof(CameraState));
        AssertPublicApiIsPlain(typeof(CameraCommandResult));
        AssertPublicApiIsPlain(typeof(CameraActivatedEvent));
        AssertPublicApiIsPlain(typeof(CameraTargetChangedEvent));

        var hostSource = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFramework.ProjectDefault",
            "Runtime",
            "GodotNativeCameraHost.cs"));
        RequireEvidence(hostSource, "Camera2D");
        RequireEvidence(hostSource, "Camera3D");
        RequireEvidence(hostSource, "NodePath");
    }

    public static void GodotNativeCameraAdapterReplacesFallbackBeforeInitialization()
    {
        var host = RecordingGodotCameraHost.Available();
        host.RegisterCamera("camera.default.main", new CameraPose(10f, 20f, 0f, 0f, 0f, 0f, 1f));
        var adapter = new GodotNativeCameraAdapter(host);
        var root = new FrameworkRootRuntime([new CameraAdapterStartupExtension(adapter)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<ICameraService>();
        var descriptor = root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == typeof(ICameraService));
        var activation = resolved.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.True(ReferenceEquals(adapter, resolved), "Godot-native camera adapter should replace the Core fallback before initialization.");
        TestAssert.Equal(typeof(GodotNativeCameraAdapter), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackCameraService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Concrete camera adapter should remain in the replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default camera adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(CameraCommandStatus.Applied, activation.Status);
        TestAssert.Equal("camera.default.main", resolved.State.ActiveCameraKey);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<ICameraService>(
                new GodotNativeCameraAdapter(RecordingGodotCameraHost.Available()),
                replacementOptions));

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(1, host.ShutdownCount);
    }

    public static void GodotNativeCameraAdapterCommandsUpdatePlainStateAndEvents()
    {
        var host = RecordingGodotCameraHost.Available();
        host.RegisterCamera("camera.default.main", new CameraPose(10f, 20f, 0f, 0f, 0f, 0f, 1.25f));
        host.RegisterTarget("target.player", new CameraPose(30f, 40f, 0f, 0f, 0f, 0f, 1.25f));
        var fixture = CreateInitializedFixture(host);
        var activatedEvents = new List<CameraActivatedEvent>();
        var targetEvents = new List<CameraTargetChangedEvent>();
        using var activationSubscription = fixture.EventBus.Subscribe<CameraActivatedEvent>(activatedEvents, activatedEvents.Add);
        using var targetSubscription = fixture.EventBus.Subscribe<CameraTargetChangedEvent>(targetEvents, targetEvents.Add);

        var activate = fixture.Camera.ActivateAsync(
                "camera.default.main",
                new CameraActivationOptions(force: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var follow = fixture.Camera.FollowAsync(
                "target.player",
                new CameraFollowOptions(snap: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var clear = fixture.Camera.ClearTargetAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var movePose = new CameraPose(5f, 6f, 0f, 0f, 0f, 0.25f, 2f);
        var move = fixture.Camera.MoveToAsync(movePose, new CameraMoveOptions(keepTarget: false), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var shake = fixture.Camera.ShakeAsync(
                new CameraShakeRequest("shake.default.small", 0.5f, TimeSpan.FromMilliseconds(80)),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(CameraCommandStatus.Applied, activate.Status);
        TestAssert.Equal(CameraCommandStatus.Applied, follow.Status);
        TestAssert.Equal(CameraCommandStatus.Applied, clear.Status);
        TestAssert.Equal(CameraCommandStatus.Applied, move.Status);
        TestAssert.Equal(CameraCommandStatus.Applied, shake.Status);
        TestAssert.Equal(CameraFallbackStatus.ConcreteAdapter, fixture.Camera.FallbackStatus);
        TestAssert.Equal(CameraAdapterKind.Concrete, fixture.Camera.State.AdapterKind);
        TestAssert.Equal("camera.default.main", fixture.Camera.State.ActiveCameraKey);
        TestAssert.True(fixture.Camera.State.TargetKey is null, "ClearTarget should remove the current target from the plain state.");
        TestAssert.Equal(CameraMode.Pose, fixture.Camera.State.Mode);
        AssertNear(5f, fixture.Camera.State.Pose.PositionX, "MoveTo should update the plain pose X value.");
        AssertNear(6f, fixture.Camera.State.Pose.PositionY, "MoveTo should update the plain pose Y value.");
        TestAssert.True(host.Commands.SequenceEqual(
            ["activate:camera.default.main", "follow:camera.default.main:target.player", "move:camera.default.main", "shake:camera.default.main"],
            StringComparer.Ordinal), "Commands should be delegated to the adapter-local host in order.");
        TestAssert.Equal(1, activatedEvents.Count);
        TestAssert.Equal("camera.default.main", activatedEvents[0].CameraKey);
        TestAssert.True(
            targetEvents.Any(evt => evt.TargetKey == "target.player") &&
            targetEvents.Any(evt => evt.TargetKey is null && evt.PreviousTargetKey == "target.player"),
            "Follow and clear should publish plain target change events.");
        TestAssert.True(
            fixture.Diagnostics.Recent().All(record => !record.BlocksBoot),
            "Godot-native camera adapter diagnostics must not block Core boot.");
    }

    public static void GodotNativeCameraAdapterReportsMissingMappingsWithoutBootFailure()
    {
        var host = RecordingGodotCameraHost.Available();
        host.RegisterCamera("camera.default.main", CameraPose.Origin);
        var fixture = CreateInitializedFixture(host);

        var invalidCamera = fixture.Camera.ActivateAsync("Camera.Bad", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var missingCamera = fixture.Camera.ActivateAsync("camera.default.missing", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var activate = fixture.Camera.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidTarget = fixture.Camera.FollowAsync("target/player", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var missingTarget = fixture.Camera.FollowAsync("target.player", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(CameraCommandStatus.InvalidCameraKey, invalidCamera.Status);
        TestAssert.Equal(CameraCommandStatus.AdapterUnavailable, missingCamera.Status);
        TestAssert.Equal(CameraCommandStatus.Applied, activate.Status);
        TestAssert.Equal(CameraCommandStatus.InvalidTargetKey, invalidTarget.Status);
        TestAssert.Equal(CameraCommandStatus.TargetMissing, missingTarget.Status);
        AssertDiagnostic(fixture.Diagnostics, "gf.camera.key.invalid", "GF-CAMERA");
        AssertDiagnostic(fixture.Diagnostics, "gf.camera.godot.camera_missing", "GF-CAMERA");
        AssertDiagnostic(fixture.Diagnostics, "gf.camera.target.invalid", "GF-CAMERA");
        AssertDiagnostic(fixture.Diagnostics, "gf.camera.godot.target_missing", "GF-CAMERA");
        TestAssert.True(
            fixture.Diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
                .BlockingDiagnostics.All(record => record.SystemId != "GF-CAMERA"),
            "Missing adapter-local camera/target mappings should degrade without blocking Core boot.");
    }

    public static void GodotNativeCameraAdapterReportsInvalidHostMappingsWithoutBootFailure()
    {
        var host = RecordingGodotCameraHost.Available();
        host.AddMappingIssue(new GodotNativeCameraHostMappingIssue(
            GodotNativeCameraHostMappingKind.Camera,
            "Camera.Bad",
            "gf.camera.godot.invalid_camera_mapping",
            "Godot-native camera mapping key is invalid and was skipped."));
        host.AddMappingIssue(new GodotNativeCameraHostMappingIssue(
            GodotNativeCameraHostMappingKind.Target,
            "target/player",
            "gf.camera.godot.invalid_target_mapping",
            "Godot-native target mapping key is invalid and was skipped."));
        var root = new FrameworkRootRuntime([new CameraAdapterStartupExtension(new GodotNativeCameraAdapter(host))]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var camera = root.GetService<ICameraService>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(CameraFallbackStatus.ConcreteAdapter, camera.FallbackStatus);
        AssertDiagnostic(diagnostics, "gf.camera.godot.invalid_camera_mapping", "GF-CAMERA");
        AssertDiagnostic(diagnostics, "gf.camera.godot.invalid_target_mapping", "GF-CAMERA");
        TestAssert.True(
            diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
                .BlockingDiagnostics.All(record => record.SystemId != "GF-CAMERA"),
            "Invalid adapter-local mappings should be actionable diagnostics without blocking Core boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(1, host.ShutdownCount);
    }

    public static void GodotNativeCameraAdapterHandlesUnavailableHostAndShutdownCleanup()
    {
        var host = RecordingGodotCameraHost.Unavailable();
        var root = new FrameworkRootRuntime([new CameraAdapterStartupExtension(new GodotNativeCameraAdapter(host))]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var camera = root.GetService<ICameraService>();
        var activation = camera.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var diagnostic = diagnostics.Recent().Last(record => record.Code == "gf.camera.godot.host_unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(CameraCommandStatus.AdapterUnavailable, activation.Status);
        TestAssert.Equal("GF-CAMERA", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Unavailable scene hosts must not crash or block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, "Unavailable host diagnostics should include remediation.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(1, host.ShutdownCount);
    }

    public static void GodotNativeCameraEvidenceSeparatesAutomatedAndRuntimeCoverage()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, ToSystemPath(EvidenceRelativePath)));
        var story = File.ReadAllText(Path.Combine(root, ToSystemPath(StoryRelativePath)));

        RequireEvidence(evidence, "Automated C# host-adapter tests | PASS");
        RequireEvidence(evidence, "Godot editor scene camera behavior | NOT RUN");
        RequireEvidence(evidence, "Godot headless scene camera behavior | NOT RUN");
        RequireEvidence(evidence, "Manual camera visual validation | NOT RUN");
        RequireEvidence(evidence, "Phantom Camera behavior | NOT RUN");
        RequireEvidence(evidence, "Camera2D");
        RequireEvidence(evidence, "Camera3D");
        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireEvidence(story, "gf-camera-godot-native-adapter.md");
    }

    private static CameraFixture CreateInitializedFixture(RecordingGodotCameraHost host)
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var eventBus = new EventBus();
        var camera = new GodotNativeCameraAdapter(host);
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<ICameraService>(
            camera,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new CameraFixture(camera, diagnostics, eventBus);
    }

    private static void AssertDiagnostic(IDiagnosticsService diagnostics, string code, string systemId)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal(systemId, diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, code + " should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, code + " should include a remediation action.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0009"), code + " should link ADR-0009.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-012"), code + " should link GF-CAMERA traceability.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(
                !fullName.StartsWith("Godot.", StringComparison.Ordinal) &&
                !fullName.Contains("Camera2D", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("Camera3D", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("Viewport", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("Phantom", StringComparison.OrdinalIgnoreCase) &&
                !fullName.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase),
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

    private sealed record CameraFixture(
        GodotNativeCameraAdapter Camera,
        IDiagnosticsService Diagnostics,
        IEventBus EventBus);

    private sealed class CameraAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly ICameraService _service;

        public CameraAdapterStartupExtension(ICameraService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.camera.godot_native.test";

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
                "Godot-native camera adapter registered for lifecycle tests.");
        }
    }

    private sealed class RecordingGodotCameraHost : IGodotNativeCameraHost
    {
        private readonly Dictionary<string, CameraPose> _cameras = new(StringComparer.Ordinal);
        private readonly Dictionary<string, CameraPose> _targets = new(StringComparer.Ordinal);

        private RecordingGodotCameraHost(bool isAvailable)
        {
            IsAvailable = isAvailable;
        }

        public string HostName => "test.godot.camera";

        public bool IsAvailable { get; }

        public IReadOnlyList<GodotNativeCameraHostMappingIssue> MappingIssues => _mappingIssues;

        public int ShutdownCount { get; private set; }

        public List<string> Commands { get; } = [];

        private readonly List<GodotNativeCameraHostMappingIssue> _mappingIssues = [];

        public static RecordingGodotCameraHost Available()
        {
            return new RecordingGodotCameraHost(isAvailable: true);
        }

        public static RecordingGodotCameraHost Unavailable()
        {
            return new RecordingGodotCameraHost(isAvailable: false);
        }

        public bool HasCamera(string cameraKey)
        {
            return CameraKey.TryNormalize(cameraKey, out var normalizedKey) && _cameras.ContainsKey(normalizedKey);
        }

        public bool HasTarget(string targetKey)
        {
            return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey) && _targets.ContainsKey(normalizedKey);
        }

        public Task<GodotNativeCameraHostResult> ActivateAsync(
            string cameraKey,
            CameraActivationOptions options,
            CancellationToken cancellationToken)
        {
            _ = options;
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsAvailable)
            {
                return Task.FromResult(GodotNativeCameraHostResult.HostUnavailable("Test camera host is unavailable."));
            }

            if (!HasCamera(cameraKey))
            {
                return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(cameraKey));
            }

            Commands.Add("activate:" + cameraKey);
            return Task.FromResult(GodotNativeCameraHostResult.Applied(cameraKey, targetKey: null, _cameras[cameraKey]));
        }

        public Task<GodotNativeCameraHostResult> FollowAsync(
            string cameraKey,
            string targetKey,
            CameraFollowOptions options,
            CancellationToken cancellationToken)
        {
            _ = options;
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsAvailable)
            {
                return Task.FromResult(GodotNativeCameraHostResult.HostUnavailable("Test camera host is unavailable."));
            }

            if (!HasCamera(cameraKey))
            {
                return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(cameraKey));
            }

            if (!HasTarget(targetKey))
            {
                return Task.FromResult(GodotNativeCameraHostResult.TargetMissing(cameraKey, targetKey));
            }

            Commands.Add("follow:" + cameraKey + ":" + targetKey);
            _cameras[cameraKey] = _targets[targetKey];
            return Task.FromResult(GodotNativeCameraHostResult.Applied(cameraKey, targetKey, _targets[targetKey]));
        }

        public Task<GodotNativeCameraHostResult> MoveToAsync(
            string cameraKey,
            CameraPose pose,
            CameraMoveOptions options,
            CancellationToken cancellationToken)
        {
            _ = options;
            cancellationToken.ThrowIfCancellationRequested();
            if (!HasCamera(cameraKey))
            {
                return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(cameraKey));
            }

            Commands.Add("move:" + cameraKey);
            _cameras[cameraKey] = pose;
            return Task.FromResult(GodotNativeCameraHostResult.Applied(cameraKey, targetKey: null, pose));
        }

        public Task<GodotNativeCameraHostResult> ShakeAsync(
            string cameraKey,
            CameraShakeRequest request,
            CancellationToken cancellationToken)
        {
            _ = request;
            cancellationToken.ThrowIfCancellationRequested();
            if (!HasCamera(cameraKey))
            {
                return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(cameraKey));
            }

            Commands.Add("shake:" + cameraKey);
            return Task.FromResult(GodotNativeCameraHostResult.Applied(cameraKey, targetKey: null, _cameras[cameraKey]));
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ShutdownCount++;
            return Task.CompletedTask;
        }

        public void RegisterCamera(string cameraKey, CameraPose pose)
        {
            _cameras[new CameraKey(cameraKey).Value] = pose;
        }

        public void RegisterTarget(string targetKey, CameraPose pose)
        {
            _targets[new CameraTargetKey(targetKey).Value] = pose;
        }

        public void AddMappingIssue(GodotNativeCameraHostMappingIssue issue)
        {
            _mappingIssues.Add(issue);
        }
    }
}
