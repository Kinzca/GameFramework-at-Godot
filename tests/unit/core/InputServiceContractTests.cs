using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class InputServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "InputEvent",
        "InputMap",
        "JoyButton",
        "JoyAxis",
        "Variant",
        "InputHelper",
        "FairyGUI",
        "SoundManager",
        "ProjectDefault"
    ];

    public static void InputContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IInputService)), "IInputService should be lifecycle-compatible.");
        RequireProperty(typeof(IInputService), nameof(IInputService.ActiveProfileId), typeof(string));
        RequireProperty(typeof(IInputService), nameof(IInputService.CurrentDeviceFamily), typeof(InputDeviceFamily));
        RequireProperty(typeof(IInputService), nameof(IInputService.FallbackStatus), typeof(InputFallbackStatus));
        RequireMethod(typeof(IInputService), nameof(IInputService.GetActionState), typeof(InputActionState), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.IsActionPressed), typeof(bool), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.WasActionPressedThisFrame), typeof(bool), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.WasActionReleasedThisFrame), typeof(bool), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.GetAxis), typeof(float), typeof(string), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.GetVector), typeof(InputVector2), typeof(string), typeof(string), typeof(string), typeof(string));
        RequireMethod(typeof(IInputService), nameof(IInputService.TryGetPromptGlyphKey), typeof(bool), typeof(string), typeof(string).MakeByRefType());
        RequireMethod(typeof(IInputService), nameof(IInputService.ValidateProfile), typeof(InputValidationReport), typeof(InputProfileDescriptor));
        RequireMethod(typeof(IInputService), nameof(IInputService.ApplyProfileAsync), typeof(Task<InputProfileApplyResult>), typeof(string), typeof(CancellationToken));

        RequireProperty(typeof(InputActionKey), nameof(InputActionKey.Value), typeof(string));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.ActionKey), typeof(string));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.Pressed), typeof(bool));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.PressedThisFrame), typeof(bool));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.ReleasedThisFrame), typeof(bool));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.Strength), typeof(float));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.Status), typeof(InputActionStatus));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.ErrorCode), typeof(string));
        RequireProperty(typeof(InputActionState), nameof(InputActionState.Message), typeof(string));
        RequireProperty(typeof(InputVector2), nameof(InputVector2.X), typeof(float));
        RequireProperty(typeof(InputVector2), nameof(InputVector2.Y), typeof(float));
        RequireProperty(typeof(InputProfileDescriptor), nameof(InputProfileDescriptor.ProfileId), typeof(string));
        RequireProperty(typeof(InputProfileDescriptor), nameof(InputProfileDescriptor.RequiredActionKeys), typeof(IReadOnlyList<string>));
        RequireProperty(typeof(InputProfileDescriptor), nameof(InputProfileDescriptor.Deadzones), typeof(IReadOnlyDictionary<string, float>));
        RequireProperty(typeof(InputProfileDescriptor), nameof(InputProfileDescriptor.PromptGlyphKeys), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.ProfileId), typeof(string));
        RequireProperty(typeof(InputValidationIssue), nameof(InputValidationIssue.Severity), typeof(InputValidationSeverity));
        RequireProperty(typeof(InputValidationIssue), nameof(InputValidationIssue.Code), typeof(string));
        RequireProperty(typeof(InputValidationIssue), nameof(InputValidationIssue.Message), typeof(string));
        RequireProperty(typeof(InputValidationReport), nameof(InputValidationReport.ProfileId), typeof(string));
        RequireProperty(typeof(InputValidationReport), nameof(InputValidationReport.Status), typeof(InputValidationStatus));
        RequireProperty(typeof(InputValidationReport), nameof(InputValidationReport.Issues), typeof(IReadOnlyList<InputValidationIssue>));
        RequireProperty(typeof(InputValidationReport), nameof(InputValidationReport.Succeeded), typeof(bool));
        RequireProperty(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.Status), typeof(InputProfileApplyStatus));
        RequireProperty(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.Succeeded), typeof(bool));
        RequireProperty(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.ErrorCode), typeof(string));
        RequireProperty(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.Message), typeof(string));
        RequireProperty(typeof(InputDeviceChangedEvent), nameof(InputDeviceChangedEvent.PreviousDeviceFamily), typeof(InputDeviceFamily));
        RequireProperty(typeof(InputDeviceChangedEvent), nameof(InputDeviceChangedEvent.CurrentDeviceFamily), typeof(InputDeviceFamily));
        RequireProperty(typeof(InputProfileChangedEvent), nameof(InputProfileChangedEvent.PreviousProfileId), typeof(string));
        RequireProperty(typeof(InputProfileChangedEvent), nameof(InputProfileChangedEvent.CurrentProfileId), typeof(string));
        RequireProperty(typeof(InputProfileChangedEvent), nameof(InputProfileChangedEvent.Status), typeof(InputProfileApplyStatus));
        RequireProperty(typeof(InputActionTriggeredEvent), nameof(InputActionTriggeredEvent.ActionKey), typeof(string));
        RequireProperty(typeof(InputActionTriggeredEvent), nameof(InputActionTriggeredEvent.DeviceFamily), typeof(InputDeviceFamily));
        RequireProperty(typeof(InputActionTriggeredEvent), nameof(InputActionTriggeredEvent.Strength), typeof(float));
        RequireProperty(typeof(InputBindingValidationFailedEvent), nameof(InputBindingValidationFailedEvent.ProfileId), typeof(string));
        RequireProperty(typeof(InputBindingValidationFailedEvent), nameof(InputBindingValidationFailedEvent.ActionKey), typeof(string));
        RequireProperty(typeof(InputBindingValidationFailedEvent), nameof(InputBindingValidationFailedEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(InputBindingValidationFailedEvent), nameof(InputBindingValidationFailedEvent.Message), typeof(string));

        TestAssert.Equal("default.confirm", new InputActionKey(" default.confirm ").Value);
        TestAssert.Equal(InputDefaultActionKeys.Confirm, "default.confirm");
        TestAssert.Equal(InputSettingsKeys.ActiveProfileId, "input.active_profile_id");
        TestAssert.True(!InputActionKey.TryNormalize("Default.Confirm", out _), "Uppercase input action keys should be rejected deterministically.");
        TestAssert.True(!InputActionKey.TryNormalize("default/confirm", out _), "Path-like input action keys should be rejected.");
        TestAssert.True(!InputActionKey.TryNormalize("ui_accept", out _), "Raw engine action names should not satisfy lowercase dotted action-key validation.");

        foreach (var type in InputPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void InputResultsRejectInvalidInvariants()
    {
        RequireNoPublicSetter(typeof(InputActionState), nameof(InputActionState.ActionKey));
        RequireNoPublicSetter(typeof(InputActionState), nameof(InputActionState.Status));
        RequireNoPublicSetter(typeof(InputProfileDescriptor), nameof(InputProfileDescriptor.ProfileId));
        RequireNoPublicSetter(typeof(InputValidationReport), nameof(InputValidationReport.Status));
        RequireNoPublicSetter(typeof(InputProfileApplyResult), nameof(InputProfileApplyResult.Status));

        var available = new InputActionState(
            "default.confirm",
            pressed: true,
            pressedThisFrame: true,
            releasedThisFrame: false,
            strength: 1f,
            InputActionStatus.Available,
            errorCode: null,
            "Input action available.");
        var fallback = InputActionState.FallbackUnavailable("default.confirm");
        var invalid = InputActionState.InvalidKey("Default.Confirm");
        var profile = new InputProfileDescriptor(
            "core.fallback",
            ["default.confirm", "default.cancel", "default.confirm"],
            new Dictionary<string, float> { ["default.move.x"] = 0.2f },
            new Dictionary<string, string> { ["default.confirm"] = "glyph.keyboard.enter" });
        var report = InputValidationReport.Fallback(profile.ProfileId, "Fallback cannot validate adapter bindings.");
        var apply = InputProfileApplyResult.Fallback(profile.ProfileId);

        TestAssert.True(available.Pressed, "Available state should preserve pressed state.");
        TestAssert.Equal(InputActionStatus.FallbackUnavailable, fallback.Status);
        TestAssert.Equal(InputActionStatus.InvalidKey, invalid.Status);
        TestAssert.Equal("[redacted]", invalid.ActionKey);
        TestAssert.Equal(3, profile.RequiredActionKeys.Count);
        TestAssert.Equal(InputValidationStatus.Fallback, report.Status);
        TestAssert.True(!report.Succeeded, "Fallback validation report should not claim success.");
        TestAssert.Equal(InputProfileApplyStatus.Fallback, apply.Status);
        TestAssert.True(!apply.Succeeded, "Fallback profile apply should not claim success.");

        TestAssert.Throws<ArgumentException>(() => new InputActionKey("Default.Confirm"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new InputActionState(
            "default.confirm",
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 1.1f,
            InputActionStatus.Available,
            errorCode: null,
            "Invalid strength."));
        TestAssert.Throws<ArgumentException>(() => new InputActionState(
            "default.confirm",
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 0f,
            InputActionStatus.Available,
            "gf.input.invalid_success",
            "Invalid success."));
        TestAssert.Throws<ArgumentException>(() => new InputActionState(
            "default.confirm",
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 0f,
            InputActionStatus.FallbackUnavailable,
            errorCode: null,
            "Missing error code."));
        TestAssert.Throws<ArgumentException>(() => new InputProfileApplyResult(
            "core.fallback",
            InputProfileApplyStatus.Applied,
            "gf.input.invalid_success",
            "Invalid success."));
    }

    public static void FallbackInputServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackInputService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IInputService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var invalidAction = service.GetActionState("Default.Confirm");
        var fallbackAction = service.GetActionState("default.confirm");
        var axis = service.GetAxis("default.move.left", "default.move.right");
        var vector = service.GetVector("default.move.left", "default.move.right", "default.move.up", "default.move.down");
        var glyphFound = service.TryGetPromptGlyphKey("default.confirm", out var glyphKey);
        var report = service.ValidateProfile(new InputProfileDescriptor(
            "core.fallback",
            InputDefaultActionKeys.RequiredCoreActions,
            deadzones: null,
            promptGlyphKeys: null));
        var invalidProfile = service.ApplyProfileAsync("Core.Fallback", CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var fallbackProfile = service.ApplyProfileAsync("core.fallback", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal("core.fallback", service.ActiveProfileId);
        TestAssert.Equal(InputDeviceFamily.Unknown, service.CurrentDeviceFamily);
        TestAssert.Equal(InputFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(InputActionStatus.InvalidKey, invalidAction.Status);
        TestAssert.Equal(InputActionStatus.FallbackUnavailable, fallbackAction.Status);
        TestAssert.Equal(0f, axis);
        TestAssert.Equal(InputVector2.Zero, vector);
        TestAssert.True(!glyphFound, "Fallback input service should not claim prompt glyph metadata.");
        TestAssert.Equal("", glyphKey);
        TestAssert.Equal(InputValidationStatus.Valid, report.Status);
        TestAssert.True(report.Succeeded, "Fallback input service should validate plain Core profile descriptors without adapter-specific bindings.");
        TestAssert.Equal(InputProfileApplyStatus.InvalidProfile, invalidProfile.Status);
        TestAssert.Equal(InputProfileApplyStatus.Fallback, fallbackProfile.Status);

        AssertDiagnostic(diagnostics, "gf.input.action.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.input.adapter.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.input.glyph.unavailable", FrameworkDiagnosticSeverity.Info, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.input.profile.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.input.profile.fallback", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.input.adapter.unavailable"));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.input.profile.fallback"));

        _ = service.GetActionState("default.confirm");
        _ = service.IsActionPressed("default.confirm");
        _ = service.WasActionPressedThisFrame("default.confirm");
        _ = service.GetAxis("default.move.left", "default.move.right");
        _ = service.TryGetPromptGlyphKey("default.confirm", out _);
        _ = service.ValidateProfile(new InputProfileDescriptor(
            "core.fallback",
            InputDefaultActionKeys.RequiredCoreActions,
            deadzones: null,
            promptGlyphKeys: null));
        _ = service.ApplyProfileAsync("core.fallback", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.input.adapter.unavailable"));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.input.glyph.unavailable"));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.input.profile.fallback"));
    }

    public static void InputContractSourceAvoidsMiddlewareLeakage()
    {
        foreach (var path in InputContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden input boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> InputPublicTypes()
    {
        yield return typeof(IInputService);
        yield return typeof(InputActionKey);
        yield return typeof(InputActionStatus);
        yield return typeof(InputActionState);
        yield return typeof(InputDeviceFamily);
        yield return typeof(InputFallbackStatus);
        yield return typeof(InputVector2);
        yield return typeof(InputDefaultActionKeys);
        yield return typeof(InputSettingsKeys);
        yield return typeof(InputProfileDescriptor);
        yield return typeof(InputProfileValidation);
        yield return typeof(InputValidationSeverity);
        yield return typeof(InputValidationIssue);
        yield return typeof(InputValidationStatus);
        yield return typeof(InputValidationReport);
        yield return typeof(InputProfileApplyStatus);
        yield return typeof(InputProfileApplyResult);
        yield return typeof(InputDeviceChangedEvent);
        yield return typeof(InputProfileChangedEvent);
        yield return typeof(InputActionTriggeredEvent);
        yield return typeof(InputBindingValidationFailedEvent);
        yield return typeof(FallbackInputService);
    }

    private static IEnumerable<string> InputContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IInputService.cs"),
            Path.Combine(runtime, "InputActionKey.cs"),
            Path.Combine(runtime, "InputActionStatus.cs"),
            Path.Combine(runtime, "InputActionState.cs"),
            Path.Combine(runtime, "InputDeviceFamily.cs"),
            Path.Combine(runtime, "InputFallbackStatus.cs"),
            Path.Combine(runtime, "InputVector2.cs"),
            Path.Combine(runtime, "InputDefaultActionKeys.cs"),
            Path.Combine(runtime, "InputSettingsKeys.cs"),
            Path.Combine(runtime, "InputProfileDescriptor.cs"),
            Path.Combine(runtime, "InputProfileValidation.cs"),
            Path.Combine(runtime, "InputValidationSeverity.cs"),
            Path.Combine(runtime, "InputValidationIssue.cs"),
            Path.Combine(runtime, "InputValidationStatus.cs"),
            Path.Combine(runtime, "InputValidationReport.cs"),
            Path.Combine(runtime, "InputProfileApplyStatus.cs"),
            Path.Combine(runtime, "InputProfileApplyResult.cs"),
            Path.Combine(runtime, "InputDeviceChangedEvent.cs"),
            Path.Combine(runtime, "InputProfileChangedEvent.cs"),
            Path.Combine(runtime, "InputActionTriggeredEvent.cs"),
            Path.Combine(runtime, "InputBindingValidationFailedEvent.cs"),
            Path.Combine(runtime, "FallbackInputService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-INPUT", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Input fallback diagnostics should include an actionable remediation.");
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
               fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
