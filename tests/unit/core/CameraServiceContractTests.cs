using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class CameraServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "Camera2D",
        "Camera3D",
        "Viewport",
        "ResourceLoader",
        "PackedScene",
        "PhantomCamera",
        "FairyGUI",
        "SoundManager",
        "ProjectDefault",
        "res://"
    ];

    public static void CameraContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(ICameraService)), "ICameraService should be lifecycle-compatible.");
        RequireProperty(typeof(ICameraService), nameof(ICameraService.State), typeof(CameraState));
        RequireProperty(typeof(ICameraService), nameof(ICameraService.FallbackStatus), typeof(CameraFallbackStatus));
        RequireMethod(typeof(ICameraService), nameof(ICameraService.ActivateAsync), typeof(Task<CameraCommandResult>), typeof(string), typeof(CameraActivationOptions), typeof(CancellationToken));
        RequireMethod(typeof(ICameraService), nameof(ICameraService.FollowAsync), typeof(Task<CameraCommandResult>), typeof(string), typeof(CameraFollowOptions), typeof(CancellationToken));
        RequireMethod(typeof(ICameraService), nameof(ICameraService.MoveToAsync), typeof(Task<CameraCommandResult>), typeof(CameraPose), typeof(CameraMoveOptions), typeof(CancellationToken));
        RequireMethod(typeof(ICameraService), nameof(ICameraService.ShakeAsync), typeof(Task<CameraCommandResult>), typeof(CameraShakeRequest), typeof(CancellationToken));
        RequireMethod(typeof(ICameraService), nameof(ICameraService.ClearTargetAsync), typeof(Task<CameraCommandResult>), typeof(CancellationToken));

        RequireProperty(typeof(CameraKey), nameof(CameraKey.Value), typeof(string));
        RequireProperty(typeof(CameraTargetKey), nameof(CameraTargetKey.Value), typeof(string));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.PositionX), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.PositionY), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.PositionZ), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.RotationX), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.RotationY), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.RotationZ), typeof(float));
        RequireProperty(typeof(CameraPose), nameof(CameraPose.ZoomOrFov), typeof(float));
        RequireProperty(typeof(CameraActivationOptions), nameof(CameraActivationOptions.Force), typeof(bool));
        RequireProperty(typeof(CameraActivationOptions), nameof(CameraActivationOptions.BlendDuration), typeof(TimeSpan));
        RequireProperty(typeof(CameraFollowOptions), nameof(CameraFollowOptions.Snap), typeof(bool));
        RequireProperty(typeof(CameraFollowOptions), nameof(CameraFollowOptions.BlendDuration), typeof(TimeSpan));
        RequireProperty(typeof(CameraMoveOptions), nameof(CameraMoveOptions.Duration), typeof(TimeSpan));
        RequireProperty(typeof(CameraMoveOptions), nameof(CameraMoveOptions.KeepTarget), typeof(bool));
        RequireProperty(typeof(CameraShakeRequest), nameof(CameraShakeRequest.ShakeKey), typeof(string));
        RequireProperty(typeof(CameraShakeRequest), nameof(CameraShakeRequest.Strength), typeof(float));
        RequireProperty(typeof(CameraShakeRequest), nameof(CameraShakeRequest.Duration), typeof(TimeSpan));
        RequireProperty(typeof(CameraState), nameof(CameraState.ActiveCameraKey), typeof(string));
        RequireProperty(typeof(CameraState), nameof(CameraState.TargetKey), typeof(string));
        RequireProperty(typeof(CameraState), nameof(CameraState.Pose), typeof(CameraPose));
        RequireProperty(typeof(CameraState), nameof(CameraState.Mode), typeof(CameraMode));
        RequireProperty(typeof(CameraState), nameof(CameraState.TransitionState), typeof(CameraTransitionState));
        RequireProperty(typeof(CameraState), nameof(CameraState.FallbackStatus), typeof(CameraFallbackStatus));
        RequireProperty(typeof(CameraState), nameof(CameraState.AdapterKind), typeof(CameraAdapterKind));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.Succeeded), typeof(bool));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.Status), typeof(CameraCommandStatus));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.CameraKey), typeof(string));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.TargetKey), typeof(string));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.Pose), typeof(CameraPose));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.ErrorCode), typeof(string));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.Message), typeof(string));
        RequireProperty(typeof(CameraCommandResult), nameof(CameraCommandResult.Elapsed), typeof(TimeSpan));

        TestAssert.Equal("camera.default.main", new CameraKey(" camera.default.main ").Value);
        TestAssert.Equal("target.player", new CameraTargetKey(" target.player ").Value);
        TestAssert.True(!CameraKey.TryNormalize("Camera.Default.Main", out _), "Uppercase camera keys should be rejected deterministically.");
        TestAssert.True(!CameraKey.TryNormalize("camera/default/main", out _), "Path-like camera keys should be rejected.");
        TestAssert.True(!CameraKey.TryNormalize("res://scenes/main_menu.tscn", out _), "Raw resource paths should not satisfy camera-key validation.");
        TestAssert.Throws<ArgumentException>(() => new CameraKey("Camera.Default.Main"));
        TestAssert.Throws<ArgumentException>(() => new CameraTargetKey("target/player"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(0f, 0f, 0f, 0f, 0f, 0f, 0f));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(float.PositiveInfinity, 0f, 0f, 0f, 0f, 0f, 1f));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraPose(0f, 0f, 0f, 0f, float.NegativeInfinity, 0f, 1f));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraActivationOptions(blendDuration: TimeSpan.FromMilliseconds(-1)));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraFollowOptions(blendDuration: TimeSpan.FromMilliseconds(-1)));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraMoveOptions(duration: TimeSpan.FromMilliseconds(-1)));
        TestAssert.Throws<ArgumentException>(() => new CameraShakeRequest("Shake.Bad", 1f, TimeSpan.FromMilliseconds(100)));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraShakeRequest("shake.default.small", 0f, TimeSpan.FromMilliseconds(100)));

        foreach (var type in CameraPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void CameraResultsRejectInvalidInvariants()
    {
        RequireNoPublicSetter(typeof(CameraPose), nameof(CameraPose.PositionX));
        RequireNoPublicSetter(typeof(CameraState), nameof(CameraState.FallbackStatus));
        RequireNoPublicSetter(typeof(CameraCommandResult), nameof(CameraCommandResult.Status));

        var pose = new CameraPose(1f, 2f, 3f, 0f, 0f, 0f, 1.5f);
        var fallbackState = CameraState.Fallback();
        var concreteState = new CameraState(
            "camera.default.main",
            "target.player",
            pose,
            CameraMode.FollowTarget,
            CameraTransitionState.Following,
            CameraFallbackStatus.ConcreteAdapter);
        var applied = CameraCommandResult.Applied("camera.default.main", "target.player", pose, TimeSpan.FromMilliseconds(2));
        var invalidCamera = CameraCommandResult.InvalidCameraKey("Camera.Bad", TimeSpan.Zero);
        var invalidTarget = CameraCommandResult.InvalidTargetKey("target/player", TimeSpan.Zero);
        var fallbackCamera = CameraCommandResult.FallbackUnavailableForCamera("camera.default.main", TimeSpan.Zero);
        var fallbackTarget = CameraCommandResult.FallbackUnavailableForTarget("target.player", TimeSpan.Zero);
        var fallbackPose = CameraCommandResult.FallbackUnavailableForPose(pose, TimeSpan.Zero);

        TestAssert.Equal(CameraMode.Idle, fallbackState.Mode);
        TestAssert.Equal(CameraFallbackStatus.FallbackActive, fallbackState.FallbackStatus);
        TestAssert.Equal("camera.default.main", concreteState.ActiveCameraKey);
        TestAssert.True(applied.Succeeded, "Applied camera command should report Succeeded.");
        TestAssert.Equal(CameraCommandStatus.InvalidCameraKey, invalidCamera.Status);
        TestAssert.Equal("[redacted]", invalidCamera.CameraKey);
        TestAssert.Equal(CameraCommandStatus.InvalidTargetKey, invalidTarget.Status);
        TestAssert.Equal("[redacted]", invalidTarget.TargetKey);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, fallbackCamera.Status);
        TestAssert.Equal("camera.default.main", fallbackCamera.CameraKey);
        TestAssert.Equal("target.player", fallbackTarget.TargetKey);
        TestAssert.Equal(pose, fallbackPose.Pose);

        TestAssert.Throws<ArgumentException>(() => new CameraCommandResult(
            CameraCommandStatus.Applied,
            "camera.default.main",
            targetKey: null,
            pose,
            "gf.camera.invalid_success",
            "Invalid success.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => CameraCommandResult.Applied("Camera.Bad", targetKey: null, pose, TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => CameraCommandResult.Applied(cameraKey: null, "target/player", pose, TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new CameraCommandResult(
            CameraCommandStatus.FallbackUnavailable,
            "camera.default.main",
            targetKey: null,
            pose: null,
            errorCode: null,
            "Missing error code.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new CameraState(
            "Camera.Bad",
            targetKey: null,
            pose,
            CameraMode.Camera,
            CameraTransitionState.Idle,
            CameraFallbackStatus.ConcreteAdapter));
    }

    public static void FallbackCameraServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackCameraService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<ICameraService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var invalidCamera = service.ActivateAsync("Camera.Bad", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var activate = service.ActivateAsync("camera.default.main", new CameraActivationOptions(force: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalidTarget = service.FollowAsync("target/player", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var follow = service.FollowAsync("target.player", new CameraFollowOptions(snap: true), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var move = service.MoveToAsync(CameraPose.Origin, new CameraMoveOptions(TimeSpan.FromMilliseconds(100)), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var shake = service.ShakeAsync(new CameraShakeRequest("shake.default.small", 0.5f, TimeSpan.FromMilliseconds(50)), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var clear = service.ClearTargetAsync(CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(CameraFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(CameraFallbackStatus.FallbackActive, service.State.FallbackStatus);
        TestAssert.Equal(CameraTransitionState.Idle, service.State.TransitionState);
        TestAssert.Equal(CameraCommandStatus.InvalidCameraKey, invalidCamera.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, activate.Status);
        TestAssert.Equal(CameraCommandStatus.InvalidTargetKey, invalidTarget.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, follow.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, move.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, shake.Status);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, clear.Status);
        AssertDiagnostic(diagnostics, "gf.camera.key.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.camera.target.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.camera.adapter.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.camera.adapter.unavailable"));

        _ = service.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        _ = service.FollowAsync("target.player", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        _ = service.MoveToAsync(CameraPose.Origin, null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.camera.adapter.unavailable"));
    }

    public static void CameraContractSourceAvoidsMiddlewareLeakage()
    {
        foreach (var path in CameraContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden camera boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> CameraPublicTypes()
    {
        yield return typeof(ICameraService);
        yield return typeof(CameraKey);
        yield return typeof(CameraTargetKey);
        yield return typeof(CameraFallbackStatus);
        yield return typeof(CameraAdapterKind);
        yield return typeof(CameraCommandStatus);
        yield return typeof(CameraTransitionState);
        yield return typeof(CameraMode);
        yield return typeof(CameraPose);
        yield return typeof(CameraActivationOptions);
        yield return typeof(CameraFollowOptions);
        yield return typeof(CameraMoveOptions);
        yield return typeof(CameraShakeRequest);
        yield return typeof(CameraState);
        yield return typeof(CameraCommandResult);
        yield return typeof(CameraActivatedEvent);
        yield return typeof(CameraTargetChangedEvent);
        yield return typeof(CameraBlendCompletedEvent);
        yield return typeof(CameraBlendFailedEvent);
        yield return typeof(CameraShakeCompletedEvent);
        yield return typeof(CameraShakeFailedEvent);
        yield return typeof(CameraCommandFailedEvent);
        yield return typeof(FallbackCameraService);
    }

    private static IEnumerable<string> CameraContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "ICameraService.cs"),
            Path.Combine(runtime, "CameraKey.cs"),
            Path.Combine(runtime, "CameraTargetKey.cs"),
            Path.Combine(runtime, "CameraFallbackStatus.cs"),
            Path.Combine(runtime, "CameraAdapterKind.cs"),
            Path.Combine(runtime, "CameraCommandStatus.cs"),
            Path.Combine(runtime, "CameraTransitionState.cs"),
            Path.Combine(runtime, "CameraMode.cs"),
            Path.Combine(runtime, "CameraPose.cs"),
            Path.Combine(runtime, "CameraActivationOptions.cs"),
            Path.Combine(runtime, "CameraFollowOptions.cs"),
            Path.Combine(runtime, "CameraMoveOptions.cs"),
            Path.Combine(runtime, "CameraShakeRequest.cs"),
            Path.Combine(runtime, "CameraState.cs"),
            Path.Combine(runtime, "CameraCommandResult.cs"),
            Path.Combine(runtime, "CameraActivatedEvent.cs"),
            Path.Combine(runtime, "CameraTargetChangedEvent.cs"),
            Path.Combine(runtime, "CameraBlendCompletedEvent.cs"),
            Path.Combine(runtime, "CameraBlendFailedEvent.cs"),
            Path.Combine(runtime, "CameraShakeCompletedEvent.cs"),
            Path.Combine(runtime, "CameraShakeFailedEvent.cs"),
            Path.Combine(runtime, "CameraCommandFailedEvent.cs"),
            Path.Combine(runtime, "FallbackCameraService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-CAMERA", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Camera fallback diagnostics should include an actionable remediation.");
        return diagnostic;
    }

    private static int CountDiagnostics(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Count(record => record.Code == code);
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static void RequireNoPublicSetter(Type owner, string name)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        TestAssert.True(property!.SetMethod is null, $"{owner.Name}.{name} should not expose a public setter.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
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

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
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

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
