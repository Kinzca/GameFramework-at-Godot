using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class CameraStateDiagnosticsTests
{
    private static readonly string[] ForbiddenPayloadTokens =
    [
        "Godot.",
        "PhantomCamera",
        "FairyGUI",
        "SoundManager",
        "GameFrameworkAtGodot.ProjectDefault"
    ];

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

    public static void CameraKeysAndResultsExposeStableDiagnosticStatuses()
    {
        AssertInvalidCameraKey(null);
        AssertInvalidCameraKey("");
        AssertInvalidCameraKey(" ");
        AssertInvalidCameraKey("Camera.Default.Main");
        AssertInvalidCameraKey("camera/default/main");
        AssertInvalidCameraKey("res://addons/game_framework_project_default/scenes/default/MainMenu.tscn");
        AssertInvalidCameraKey("/root/Main/Camera");
        AssertInvalidCameraKey("camera..main");

        AssertInvalidTargetKey(null);
        AssertInvalidTargetKey("");
        AssertInvalidTargetKey(" ");
        AssertInvalidTargetKey("Target.Player");
        AssertInvalidTargetKey("target/player");
        AssertInvalidTargetKey("res://targets/player.tscn");
        AssertInvalidTargetKey("/root/Player");
        AssertInvalidTargetKey("target..player");

        TestAssert.True(CameraKey.TryNormalize(" camera.default.main ", out var cameraKey), "Valid camera key should normalize.");
        TestAssert.True(CameraTargetKey.TryNormalize(" target.player ", out var targetKey), "Valid target key should normalize.");
        TestAssert.Equal("camera.default.main", cameraKey);
        TestAssert.Equal("target.player", targetKey);

        var pose = new CameraPose(1f, 2f, 3f, 0f, 0f, 0f, 1f);
        AssertResult(CameraCommandResult.Applied("camera.default.main", "target.player", pose, TimeSpan.FromMilliseconds(1)), CameraCommandStatus.Applied, null, true);
        AssertResult(CameraCommandResult.InvalidCameraKey("Camera.Bad", TimeSpan.Zero), CameraCommandStatus.InvalidCameraKey, "gf.camera.key.invalid", false);
        AssertResult(CameraCommandResult.InvalidTargetKey("target/player", TimeSpan.Zero), CameraCommandStatus.InvalidTargetKey, "gf.camera.target.invalid", false);
        AssertResult(CameraCommandResult.FallbackUnavailableForCamera("camera.default.main", TimeSpan.Zero), CameraCommandStatus.FallbackUnavailable, "gf.camera.adapter.unavailable", false);
        AssertResult(CameraCommandResult.TargetMissing("target.player", TimeSpan.Zero), CameraCommandStatus.TargetMissing, "gf.camera.target_missing", false);
        AssertResult(CameraCommandResult.AdapterUnavailable("camera.default.main", "target.player", "Adapter is not ready.", TimeSpan.Zero), CameraCommandStatus.AdapterUnavailable, "gf.camera.adapter.unavailable", false);
        AssertResult(CameraCommandResult.TransitionFailed("camera.default.main", "target.player", null, "Blend failed.", TimeSpan.Zero), CameraCommandStatus.TransitionFailed, "gf.camera.transition_failed", false);
        AssertResult(CameraCommandResult.Cancelled("camera.default.main", "target.player", "Command cancelled.", TimeSpan.Zero), CameraCommandStatus.Cancelled, "gf.camera.cancelled", false);

        TestAssert.Equal("[redacted]", CameraCommandResult.InvalidCameraKey("Camera.Bad", TimeSpan.Zero).CameraKey);
        TestAssert.Equal("[redacted]", CameraCommandResult.InvalidTargetKey("target/player", TimeSpan.Zero).TargetKey);
        TestAssert.Equal("target.player", CameraCommandResult.TargetMissing("target.player", TimeSpan.Zero).TargetKey);
        TestAssert.Throws<ArgumentException>(() => CameraCommandResult.TargetMissing("target/player", TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => CameraCommandResult.InvalidRequest("GF.Camera.Bad", "Invalid request.", TimeSpan.Zero));
    }

    public static void CameraStateSnapshotsExposeAdapterKindAndPlainValues()
    {
        var fallback = CameraState.Fallback();
        var concrete = new CameraState(
            "camera.default.main",
            "target.player",
            CameraPose.Origin,
            CameraMode.FollowTarget,
            CameraTransitionState.Following,
            CameraFallbackStatus.ConcreteAdapter,
            CameraAdapterKind.Concrete);

        TestAssert.Equal(CameraAdapterKind.Fallback, fallback.AdapterKind);
        TestAssert.Equal(CameraFallbackStatus.FallbackActive, fallback.FallbackStatus);
        TestAssert.Equal(CameraMode.Idle, fallback.Mode);
        TestAssert.Equal(CameraTransitionState.Idle, fallback.TransitionState);

        TestAssert.Equal("camera.default.main", concrete.ActiveCameraKey);
        TestAssert.Equal("target.player", concrete.TargetKey);
        TestAssert.Equal(CameraAdapterKind.Concrete, concrete.AdapterKind);
        TestAssert.Equal(CameraFallbackStatus.ConcreteAdapter, concrete.FallbackStatus);
        TestAssert.Equal(CameraMode.FollowTarget, concrete.Mode);
        TestAssert.Equal(CameraTransitionState.Following, concrete.TransitionState);

        var inferredConcrete = new CameraState(
            "camera.default.main",
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Camera,
            CameraTransitionState.Idle,
            CameraFallbackStatus.ConcreteAdapter);
        TestAssert.Equal(CameraAdapterKind.Concrete, inferredConcrete.AdapterKind);

        TestAssert.Throws<ArgumentOutOfRangeException>(() => new CameraState(
            activeCameraKey: null,
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Idle,
            CameraTransitionState.Idle,
            CameraFallbackStatus.FallbackActive,
            (CameraAdapterKind)999));
        TestAssert.Throws<ArgumentException>(() => new CameraState(
            activeCameraKey: null,
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Idle,
            CameraTransitionState.Idle,
            CameraFallbackStatus.FallbackActive,
            CameraAdapterKind.Concrete));
    }

    public static void CameraEventPayloadsAndDiagnosticsStayPlain()
    {
        foreach (var type in CameraDiagnosticPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertPlainType(type, memberType);
            }
        }

        foreach (var path in CameraDiagnosticSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden camera boundary token {token}.");
            }
        }

        TestAssert.Throws<ArgumentException>(() => new CameraTargetChangedEvent(
            "camera.default.main",
            previousTargetKey: null,
            "target.player",
            "GF.Camera.TargetChanged",
            "Target changed."));
        TestAssert.Equal(
            "[redacted]",
            new CameraBlendFailedEvent(
                "camera.default.main",
                "target.player",
                CameraCommandStatus.TransitionFailed,
                "gf.camera.transition_failed",
                "Adapter returned Godot node(/root/Camera2D).",
                TimeSpan.Zero).Message);
        TestAssert.Equal(
            "[redacted]",
            new CameraCommandFailedEvent(
                "follow",
                cameraKey: null,
                "target.player",
                CameraCommandStatus.TargetMissing,
                "gf.camera.target_missing",
                "Phantom adapter object reference leaked.",
                [new FrameworkDiagnosticAction("Register target", "Register target before following.")],
                TimeSpan.Zero).Message);
    }

    private static void AssertInvalidCameraKey(string? key)
    {
        TestAssert.True(!CameraKey.TryNormalize(key, out _), $"Camera key should be rejected: {key ?? "<null>"}.");
    }

    private static void AssertInvalidTargetKey(string? key)
    {
        TestAssert.True(!CameraTargetKey.TryNormalize(key, out _), $"Camera target key should be rejected: {key ?? "<null>"}.");
    }

    private static void AssertResult(
        CameraCommandResult result,
        CameraCommandStatus expectedStatus,
        string? expectedErrorCode,
        bool expectedSucceeded)
    {
        TestAssert.Equal(expectedStatus, result.Status);
        TestAssert.Equal(expectedErrorCode, result.ErrorCode);
        TestAssert.Equal(expectedSucceeded, result.Succeeded);
        TestAssert.True(result.Elapsed >= TimeSpan.Zero, "Camera command elapsed should never be negative.");
        TestAssert.True(!string.IsNullOrWhiteSpace(result.Message), "Camera command result should carry a plain message.");
    }

    private static IEnumerable<Type> CameraDiagnosticPayloadTypes()
    {
        yield return typeof(CameraAdapterKind);
        yield return typeof(CameraState);
        yield return typeof(CameraCommandResult);
        yield return typeof(CameraActivatedEvent);
        yield return typeof(CameraTargetChangedEvent);
        yield return typeof(CameraBlendCompletedEvent);
        yield return typeof(CameraBlendFailedEvent);
        yield return typeof(CameraShakeCompletedEvent);
        yield return typeof(CameraShakeFailedEvent);
        yield return typeof(CameraCommandFailedEvent);
    }

    private static IEnumerable<string> CameraDiagnosticSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "CameraAdapterKind.cs"),
            Path.Combine(runtime, "CameraDiagnosticText.cs"),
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

    private static void AssertPlainType(Type owner, Type memberType)
    {
        var fullName = memberType.FullName ?? memberType.Name;
        TestAssert.True(
            !fullName.StartsWith("Godot.", StringComparison.OrdinalIgnoreCase),
            $"{owner.Name} should not expose forbidden public type {fullName}.");

        foreach (var token in ForbiddenPayloadTokens.Where(token => token != "Godot."))
        {
            TestAssert.True(
                !fullName.Contains(token, StringComparison.OrdinalIgnoreCase),
                $"{owner.Name} should not expose forbidden public type {fullName}.");
        }
    }
}
