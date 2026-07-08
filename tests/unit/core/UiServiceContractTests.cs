using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class UiServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "Control",
        "CanvasItem",
        "Node",
        "ResourceLoader",
        "PackedScene",
        "SceneTree",
        "Variant",
        "FairyGUI",
        "UIForm",
        "SoundManager",
        "PhantomCamera",
        "ProjectDefault"
    ];

    public static void UiContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IUiService)), "IUiService should be lifecycle-compatible.");
        RequireMethod(typeof(IUiService), nameof(IUiService.OpenAsync), typeof(Task<UiOpenResult>), typeof(string), typeof(UiOpenOptions), typeof(CancellationToken));
        RequireMethod(typeof(IUiService), nameof(IUiService.CloseAsync), typeof(Task<UiCloseResult>), typeof(UiHandle), typeof(UiCloseOptions), typeof(CancellationToken));
        RequireMethod(typeof(IUiService), nameof(IUiService.CloseByKeyAsync), typeof(Task<UiCloseResult>), typeof(string), typeof(UiCloseOptions), typeof(CancellationToken));
        RequireMethod(typeof(IUiService), nameof(IUiService.IsOpen), typeof(bool), typeof(string));
        RequireProperty(typeof(IUiService), nameof(IUiService.OpenHandles), typeof(IReadOnlyList<UiHandle>));

        RequireProperty(typeof(UiKey), nameof(UiKey.Value), typeof(string));
        RequireProperty(typeof(UiHandle), nameof(UiHandle.InstanceId), typeof(Guid));
        RequireProperty(typeof(UiHandle), nameof(UiHandle.UiKey), typeof(string));
        RequireProperty(typeof(UiHandle), nameof(UiHandle.Layer), typeof(UiLayer));
        RequireProperty(typeof(UiOpenOptions), nameof(UiOpenOptions.Layer), typeof(UiLayer));
        RequireProperty(typeof(UiOpenOptions), nameof(UiOpenOptions.AllowDuplicate), typeof(bool));
        RequireProperty(typeof(UiOpenOptions), nameof(UiOpenOptions.Parameters), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(UiCloseOptions), nameof(UiCloseOptions.Immediate), typeof(bool));
        RequireProperty(typeof(UiCloseOptions), nameof(UiCloseOptions.Reason), typeof(string));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Succeeded), typeof(bool));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Status), typeof(UiOpenStatus));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.UiKey), typeof(string));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Handle), typeof(UiHandle));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Layer), typeof(UiLayer));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.ErrorCode), typeof(string));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Message), typeof(string));
        RequireProperty(typeof(UiOpenResult), nameof(UiOpenResult.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.Succeeded), typeof(bool));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.Status), typeof(UiCloseStatus));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.UiKey), typeof(string));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.Handle), typeof(UiHandle));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.ErrorCode), typeof(string));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.Message), typeof(string));
        RequireProperty(typeof(UiCloseResult), nameof(UiCloseResult.Elapsed), typeof(TimeSpan));

        TestAssert.Equal("ui.default.loading", new UiKey(" ui.default.loading ").Value);
        TestAssert.True(!UiKey.TryNormalize("Ui.Default.Loading", out _), "Uppercase UI keys should be rejected deterministically.");
        TestAssert.Throws<ArgumentException>(() => new UiKey("ui.default.loading/../escape"));
        TestAssert.Throws<ArgumentException>(() => new UiHandle(Guid.Empty, "ui.default.loading", UiLayer.Loading));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new UiHandle(Guid.NewGuid(), "ui.default.loading", (UiLayer)999));

        foreach (var type in UiPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void UiResultsAndEventsRemainPlainFrameworkValues()
    {
        var handle = new UiHandle(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "ui.default.loading", UiLayer.Loading);
        var opened = UiOpenResult.Opened(handle, TimeSpan.FromMilliseconds(3));
        var invalidOpen = UiOpenResult.InvalidKey("https://example.invalid/ui", UiLayer.Popup, TimeSpan.FromMilliseconds(1));
        var closed = UiCloseResult.Closed(handle, TimeSpan.FromMilliseconds(2));
        var invalidClose = UiCloseResult.InvalidKey("UI.Bad", TimeSpan.Zero);
        var openEvent = new UiOpenedEvent(handle.UiKey, handle.InstanceId, handle.Layer, opened.Elapsed);
        var closeEvent = new UiClosedEvent(handle.UiKey, handle.InstanceId, handle.Layer, closed.Elapsed);
        var failedEvent = new UiOpenFailedEvent(
            invalidOpen.UiKey,
            UiLayer.Popup,
            invalidOpen.Status,
            invalidOpen.ErrorCode!,
            invalidOpen.Message,
            invalidOpen.Elapsed);

        TestAssert.True(opened.Succeeded, "Successful open result should report Succeeded.");
        TestAssert.Equal(UiOpenStatus.Opened, opened.Status);
        TestAssert.Equal(handle, opened.Handle);
        TestAssert.Equal("ui.default.loading", opened.UiKey);
        TestAssert.True(!invalidOpen.Succeeded, "Invalid open result should fail without throwing.");
        TestAssert.Equal(UiOpenStatus.InvalidKey, invalidOpen.Status);
        TestAssert.Equal("[redacted]", invalidOpen.UiKey);
        TestAssert.Equal("gf.ui.key.invalid", invalidOpen.ErrorCode);
        TestAssert.True(closed.Succeeded, "Successful close result should report Succeeded.");
        TestAssert.Equal(UiCloseStatus.Closed, closed.Status);
        TestAssert.True(!invalidClose.Succeeded, "Invalid close result should fail without throwing.");
        TestAssert.Equal("[redacted]", invalidClose.UiKey);
        TestAssert.Equal(opened.UiKey, openEvent.UiKey);
        TestAssert.Equal(closed.UiKey, closeEvent.UiKey);
        TestAssert.Equal(UiOpenStatus.InvalidKey, failedEvent.Status);

        foreach (var type in new[] { typeof(UiOpenedEvent), typeof(UiClosedEvent), typeof(UiOpenFailedEvent) })
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void UiOptionsResultsAndEventsRejectInvalidInvariants()
    {
        var handle = new UiHandle(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "ui.default.loading", UiLayer.Loading);

        RequireNoPublicSetter(typeof(UiOpenOptions), nameof(UiOpenOptions.Layer));
        RequireNoPublicSetter(typeof(UiOpenOptions), nameof(UiOpenOptions.AllowDuplicate));
        RequireNoPublicSetter(typeof(UiOpenOptions), nameof(UiOpenOptions.Parameters));
        RequireNoPublicSetter(typeof(UiCloseOptions), nameof(UiCloseOptions.Immediate));
        RequireNoPublicSetter(typeof(UiCloseOptions), nameof(UiCloseOptions.Reason));

        TestAssert.Throws<ArgumentException>(() => new UiOpenResult(
            UiOpenStatus.Opened,
            handle.UiKey,
            handle: null,
            UiLayer.Loading,
            errorCode: null,
            "UI surface opened.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiOpenResult(
            UiOpenStatus.Opened,
            handle.UiKey,
            handle,
            UiLayer.Loading,
            "gf.ui.invalid_success",
            "UI surface opened.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiOpenResult(
            UiOpenStatus.Failed,
            handle.UiKey,
            handle: null,
            UiLayer.Loading,
            errorCode: null,
            "UI open failed.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiOpenResult(
            UiOpenStatus.AdapterUnavailable,
            handle.UiKey,
            handle,
            UiLayer.Loading,
            "gf.ui.adapter.unavailable",
            "No adapter.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiOpenResult(
            UiOpenStatus.AlreadyOpen,
            "ui.default.other",
            handle,
            UiLayer.Loading,
            "gf.ui.already_open",
            "Already open.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiCloseResult(
            UiCloseStatus.Closed,
            handle.UiKey,
            handle: null,
            errorCode: null,
            "UI surface closed.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiCloseResult(
            UiCloseStatus.Closed,
            handle.UiKey,
            handle,
            "gf.ui.invalid_success",
            "UI surface closed.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiCloseResult(
            UiCloseStatus.NotOpen,
            handle.UiKey,
            handle,
            "gf.ui.not_open",
            "Not open.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiCloseResult(
            UiCloseStatus.NotOpen,
            handle.UiKey,
            handle: null,
            errorCode: null,
            "Not open.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new UiOpenFailedEvent(
            handle.UiKey,
            UiLayer.Loading,
            UiOpenStatus.Opened,
            "gf.ui.invalid_failed_event",
            "Invalid failed event.",
            TimeSpan.Zero));
    }

    public static void FallbackUiServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackUiService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IUiService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        var invalid = service.OpenAsync("UI.Bad", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var missingAdapter = service.OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var closeByKey = service.CloseByKeyAsync("ui.default.loading", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(UiOpenStatus.InvalidKey, invalid.Status);
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, missingAdapter.Status);
        TestAssert.Equal(UiCloseStatus.NotOpen, closeByKey.Status);
        TestAssert.True(!service.IsOpen("ui.default.loading"), "Fallback service should never claim an open UI surface.");
        TestAssert.Equal(0, service.OpenHandles.Count);
        AssertDiagnostic(diagnostics, "gf.ui.key.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.ui.adapter.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.ui.not_open", FrameworkDiagnosticSeverity.Info, blocksBoot: false);
    }

    public static void UiContractSourceAvoidsMiddlewareAndSceneLeakage()
    {
        foreach (var path in UiContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden UI boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> UiPublicTypes()
    {
        yield return typeof(IUiService);
        yield return typeof(UiKey);
        yield return typeof(UiHandle);
        yield return typeof(UiLayer);
        yield return typeof(UiOpenOptions);
        yield return typeof(UiCloseOptions);
        yield return typeof(UiOpenStatus);
        yield return typeof(UiCloseStatus);
        yield return typeof(UiOpenResult);
        yield return typeof(UiCloseResult);
        yield return typeof(UiOpenedEvent);
        yield return typeof(UiClosedEvent);
        yield return typeof(UiOpenFailedEvent);
    }

    private static IEnumerable<string> UiContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IUiService.cs"),
            Path.Combine(runtime, "UiKey.cs"),
            Path.Combine(runtime, "UiHandle.cs"),
            Path.Combine(runtime, "UiLayer.cs"),
            Path.Combine(runtime, "UiOpenOptions.cs"),
            Path.Combine(runtime, "UiCloseOptions.cs"),
            Path.Combine(runtime, "UiOpenStatus.cs"),
            Path.Combine(runtime, "UiCloseStatus.cs"),
            Path.Combine(runtime, "UiOpenResult.cs"),
            Path.Combine(runtime, "UiCloseResult.cs"),
            Path.Combine(runtime, "UiOpenedEvent.cs"),
            Path.Combine(runtime, "UiClosedEvent.cs"),
            Path.Combine(runtime, "UiOpenFailedEvent.cs"),
            Path.Combine(runtime, "FallbackUiService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "UI fallback diagnostics should include an actionable remediation.");
        return diagnostic;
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
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("UIForm", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
