using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class SettingsServiceTests
{
    public static void SettingsContractExposesApprovedCoreSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(ISettingsService)), "ISettingsService should be lifecycle-compatible.");
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.Get), typeof(object), true, typeof(string), typeof(object));
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.Set), typeof(void), false, true, typeof(string), typeof(object));
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.TryGet), typeof(bool), false, true, typeof(string), typeof(object).MakeByRefType());
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.LoadAsync), typeof(Task<SettingsLoadResult>), typeof(CancellationToken));
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.SaveAsync), typeof(Task<SettingsSaveResult>), typeof(CancellationToken));
        RequireMethod(typeof(ISettingsService), nameof(ISettingsService.GetHealthSnapshot), typeof(SettingsHealthSnapshot));

        var service = new SettingsService();
        TestAssert.True(service is IFrameworkService, "SettingsService should implement IFrameworkService.");
        TestAssert.Equal("GF-SETTINGS", service.ServiceName);
        TestAssert.Equal(1, service.RequiredServices.Count);
        TestAssert.Equal(typeof(IDiagnosticsService), service.RequiredServices[0]);
        TestAssert.Equal(0, service.OptionalServices.Count);

        var loadResult = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var saveResult = service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(loadResult.Succeeded, "In-memory settings load boundary should succeed without IO.");
        TestAssert.True(saveResult.Succeeded, "In-memory settings save boundary should succeed without IO.");
        TestAssert.Equal(SettingsOperationStatus.Succeeded, loadResult.Status);
        TestAssert.Equal(SettingsOperationStatus.Succeeded, saveResult.Status);
        TestAssert.Throws<ArgumentException>(() => new SettingsLoadResult(
            SettingsOperationStatus.Succeeded,
            "invalid",
            "gf.settings.invalid",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new SettingsLoadResult(
            SettingsOperationStatus.Failed,
            "invalid",
            null,
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new SettingsSaveResult(
            SettingsOperationStatus.Succeeded,
            "invalid",
            "gf.settings.invalid",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new SettingsSaveResult(
            SettingsOperationStatus.Failed,
            "invalid",
            null,
            TimeSpan.Zero));
    }

    public static void SettingsKeysAreStableAndSanitized()
    {
        var valid = SettingsValidation.ValidateKey(" audio.master_volume ");

        TestAssert.True(valid.Succeeded, "Dotted lowercase settings keys should be accepted.");
        TestAssert.Equal("audio.master_volume", valid.NormalizedKey);

        var cases = new (string? Key, string Code)[]
        {
            (null, SettingsValidation.EmptyKeyCode),
            ("", SettingsValidation.EmptyKeyCode),
            ("   ", SettingsValidation.EmptyKeyCode),
            ("Main Menu Volume", SettingsValidation.MalformedKeyCode),
            ("res://addons/game_framework_project_default/scenes/default/MainMenu.tscn", SettingsValidation.ForbiddenKeyReferenceCode),
            ("/Users/example/project/settings.json", SettingsValidation.ForbiddenKeyReferenceCode),
            ("C:\\project\\settings.json", SettingsValidation.ForbiddenKeyReferenceCode),
            ("project.default.audio_adapter.volume", SettingsValidation.ProjectDefaultKeyCode),
            ("ProjectDefault.Audio.Volume", SettingsValidation.ProjectDefaultKeyCode)
        };

        foreach (var (key, code) in cases)
        {
            var result = SettingsValidation.ValidateKey(key);

            TestAssert.True(!result.Succeeded, $"Invalid key should fail: {key ?? "<null>"}.");
            AssertDiagnosticIsActionable(result.FirstDiagnostic!, code);
        }

        var unsafeResult = SettingsValidation.ValidateKey("/Users/example/private/settings.json");
        TestAssert.Equal("[redacted]", unsafeResult.FirstDiagnostic!.Context["settings_key"]);
    }

    public static void PlainSettingsValuesRoundTripThroughMemoryBoundary()
    {
        var service = new SettingsService();
        var objectValue = new Dictionary<string, object?>
        {
            ["mode"] = "windowed",
            ["width"] = 1920,
            ["height"] = 1080,
            ["enabled"] = true,
            ["tags"] = new object?[] { "default", 2, null }
        };

        service.Set("audio.master_volume", 0.75d);
        service.Set("video.options", objectValue);
        service.Set<string?>("profile.optional_label", null);

        TestAssert.Equal(0.75d, service.Get("audio.master_volume", 0.0d));
        TestAssert.True(service.TryGet<IReadOnlyDictionary<string, object?>>("video.options", out var resolvedObject), "Plain object should resolve as readonly dictionary.");
        TestAssert.Equal("windowed", resolvedObject["mode"]);
        TestAssert.Equal(1920, resolvedObject["width"]);
        TestAssert.Equal(true, resolvedObject["enabled"]);
        TestAssert.True(resolvedObject["tags"] is IReadOnlyList<object?>, "Nested arrays should be normalized to readonly lists.");
        TestAssert.True(service.TryGet<string?>("profile.optional_label", out var resolvedNull), "Null reference values should still be addressable.");
        TestAssert.True(resolvedNull is null, "Null value should round-trip as null.");
    }

    public static void ForbiddenSettingsValuesAreRejectedDeterministically()
    {
        var service = new SettingsService();

        service.Set("audio.master_volume", 1.0d);

        var forbidden = new (object? Value, string Code)[]
        {
            (new object(), SettingsValidation.ForbiddenObjectValueCode),
            (double.NaN, SettingsValidation.NonFiniteNumberValueCode),
            ("res://textures/player.png", SettingsValidation.ForbiddenStringValueCode),
            (new Dictionary<string, object?> { ["bad-member"] = 1 }, SettingsValidation.InvalidObjectMemberKeyCode),
            (new Dictionary<string, object?> { ["adapter"] = new ProjectDefaultImplementationObject() }, SettingsValidation.ForbiddenObjectValueCode),
            (new object?[] { "safe", new MiddlewareHandle() }, SettingsValidation.ForbiddenObjectValueCode),
            (new CustomEnumerableObject(), SettingsValidation.ForbiddenObjectValueCode)
        };

        foreach (var (value, code) in forbidden)
        {
            var result = SettingsValidation.ValidateValue(value);

            TestAssert.True(!result.Succeeded, $"Forbidden value should fail with {code}.");
            AssertDiagnosticIsActionable(result.FirstDiagnostic!, code);
            TestAssert.Throws<ArgumentException>(() => service.Set("audio.invalid_case", value));
        }

        TestAssert.Equal(1.0d, service.Get("audio.master_volume", 0.0d));
    }

    public static void MissingValuesUseCallerDefaultsWithoutDeferredDependencies()
    {
        var service = new SettingsService();

        TestAssert.Equal(0.5d, service.Get("audio.music_volume", 0.5d));
        TestAssert.True(!service.TryGet<int>("gameplay.difficulty", out _), "Missing values should not be reported as present.");

        service.InitializeAsync(CreateContext(), CancellationToken.None).GetAwaiter().GetResult();
        service.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();

        foreach (var type in SettingsPublicTypes())
        {
            var referencedTypeNames = type
                .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .SelectMany(PublicMemberReferencedTypes)
                .Select(memberType => memberType.FullName ?? memberType.Name)
                .ToArray();

            TestAssert.Equal(0, referencedTypeNames.Count(name =>
                ContainsAny(
                    name,
                    "ProjectDefault",
                    "FairyGUI",
                    "SoundManager",
                    "PlatformSdk",
                    "Cloud",
                    "Http",
                    "Network",
                    "FileAccess",
                    "DirAccess")));
        }
    }

    public static void SettingsPublicPayloadsStayPlain()
    {
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.Code), typeof(string));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.SystemId), typeof(string));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.Message), typeof(string));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.Severity), typeof(FrameworkDiagnosticSeverity));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.Audience), typeof(FrameworkDiagnosticAudience));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.SuggestedAction), typeof(FrameworkDiagnosticAction));
        RequireProperty(typeof(SettingsValidationDiagnostic), nameof(SettingsValidationDiagnostic.Context), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(SettingsValidationResult), nameof(SettingsValidationResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SettingsValidationResult), nameof(SettingsValidationResult.NormalizedKey), typeof(string));
        RequireProperty(typeof(SettingsValidationResult), nameof(SettingsValidationResult.Diagnostics), typeof(IReadOnlyList<SettingsValidationDiagnostic>));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.Status), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.Message), typeof(string));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(SettingsLoadResult), nameof(SettingsLoadResult.Diagnostics), typeof(IReadOnlyList<SettingsValidationDiagnostic>));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.Status), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.Message), typeof(string));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(SettingsSaveResult), nameof(SettingsSaveResult.Diagnostics), typeof(IReadOnlyList<SettingsValidationDiagnostic>));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.Ready), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.UsesPersistenceStore), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LoadedDefaults), typeof(bool));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastLoadStatus), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastLoadErrorCode), typeof(string));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastSaveStatus), typeof(SettingsOperationStatus));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.LastSaveErrorCode), typeof(string));
        RequireProperty(typeof(SettingsHealthSnapshot), nameof(SettingsHealthSnapshot.ValueCount), typeof(int));

        foreach (var type in SettingsPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    private static IFrameworkContext CreateContext()
    {
        return new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
    }

    private static Type[] SettingsPublicTypes()
    {
        return
        [
            typeof(ISettingsService),
            typeof(SettingsService),
            typeof(SettingsOperationStatus),
            typeof(SettingsValidation),
            typeof(SettingsValidationDiagnostic),
            typeof(SettingsValidationResult),
            typeof(SettingsLoadResult),
            typeof(SettingsSaveResult),
            typeof(SettingsHealthSnapshot)
        ];
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        params Type[] parameterTypes)
    {
        return RequireMethod(owner, name, returnType, returnsGenericArgument: false, genericMethod: false, parameterTypes);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        bool returnsGenericArgument,
        params Type[] parameterTypes)
    {
        return RequireMethod(owner, name, returnType, returnsGenericArgument, genericMethod: true, parameterTypes);
    }

    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type returnType,
        bool returnsGenericArgument,
        bool genericMethod,
        params Type[] parameterTypes)
    {
        var method = owner.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.IsGenericMethodDefinition == genericMethod &&
                HasMatchingParameters(candidate, parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        var effectiveReturnType = returnsGenericArgument
            ? method!.GetGenericArguments().Single()
            : returnType;
        TestAssert.Equal(effectiveReturnType, method!.ReturnType);
        return method;
    }

    private static bool HasMatchingParameters(MethodInfo method, Type[] parameterTypes)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != parameterTypes.Length)
        {
            return false;
        }

        for (var index = 0; index < parameters.Length; index++)
        {
            var expected = parameterTypes[index];
            var actual = parameters[index].ParameterType;
            if (method.IsGenericMethodDefinition && expected == typeof(object))
            {
                var genericArgument = method.GetGenericArguments().Single();
                if (actual == genericArgument)
                {
                    continue;
                }
            }

            if (method.IsGenericMethodDefinition && expected == typeof(object).MakeByRefType())
            {
                var genericArgument = method.GetGenericArguments().Single().MakeByRefType();
                if (actual == genericArgument)
                {
                    continue;
                }
            }

            if (actual != expected)
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertDiagnosticIsActionable(SettingsValidationDiagnostic diagnostic, string expectedCode)
    {
        TestAssert.Equal(expectedCode, diagnostic.Code);
        TestAssert.Equal("GF-SETTINGS", diagnostic.SystemId);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.Message), "Diagnostic message should be readable.");
        TestAssert.True(
            diagnostic.Severity is FrameworkDiagnosticSeverity.Warning or FrameworkDiagnosticSeverity.Error,
            "Diagnostic severity should classify validation failures.");
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Label), "Diagnostic action label should be present.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Description), "Diagnostic action should explain remediation.");
    }

    private static void AssertPublicApiIsPlain(Type payloadType)
    {
        foreach (var memberType in PublicApiTypes(payloadType))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(memberType),
                $"{payloadType.Name} should not expose forbidden runtime object type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicApiTypes(Type owner)
    {
        return owner
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .SelectMany(PublicMemberReferencedTypes);
    }

    private static IEnumerable<Type> PublicMemberReferencedTypes(MemberInfo member)
    {
        switch (member)
        {
            case PropertyInfo property:
                yield return property.PropertyType;
                break;
            case FieldInfo field:
                yield return field.FieldType;
                break;
            case MethodInfo method when !method.IsSpecialName:
                yield return method.ReturnType;
                foreach (var parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
            case ConstructorInfo constructor:
                foreach (var parameter in constructor.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType.IsGenericType)
        {
            return effectiveType.GetGenericArguments().Any(IsForbiddenPayloadType);
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(effectiveType) ||
            ContainsAny(
                effectiveType.FullName ?? effectiveType.Name,
                "PackedScene",
                "SceneTree",
                "Variant",
                "FairyGUI",
                "SoundManager",
                "ProjectDefault",
                "PlatformSdk");
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class ProjectDefaultImplementationObject
    {
    }

    private sealed class MiddlewareHandle
    {
    }

    private sealed class CustomEnumerableObject : IEnumerable<int>
    {
        public IEnumerator<int> GetEnumerator()
        {
            yield return 1;
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
