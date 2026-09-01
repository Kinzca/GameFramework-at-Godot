using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class SceneKeyResolverTests
{
    public static void LocalSceneCatalogEntriesPreserveStableKeyMetadata()
    {
        var catalog = GameFrameworkAtGodot.ProjectDefault.ProjectDefaultRuntimeCatalog.CreateSceneCatalog();

        TestAssert.Equal(2, catalog.Entries.Count);
        var loading = catalog.Entries.Single(entry => entry.SceneKey == "scene.default.loading");
        var mainMenu = catalog.Entries.Single(entry => entry.SceneKey == "scene.default.main_menu");

        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", loading.Path);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/MainMenu.tscn", mainMenu.Path);
        TestAssert.Equal(SceneCatalogEntry.PackedSceneExpectedType, loading.ExpectedType);
        TestAssert.Equal("default-loading", loading.DiagnosticName);
        TestAssert.Equal("Default Main Menu", mainMenu.DisplayName);
        TestAssert.True(loading.SceneKey.Length > 0, "Scene key should be non-empty.");
        TestAssert.True(loading.Path.StartsWith("res://", StringComparison.Ordinal), "Scene path should be local res://.");
    }

    public static void KnownSceneKeysResolveWithoutLoadingResources()
    {
        var resolver = new SceneKeyResolver(GameFrameworkAtGodot.ProjectDefault.ProjectDefaultRuntimeCatalog.CreateSceneCatalog());

        var first = resolver.Resolve("scene.default.loading");
        var second = resolver.Resolve("scene.default.loading");

        TestAssert.True(first.Succeeded, "Known scene key should resolve.");
        TestAssert.Equal("scene.default.loading", first.SceneKey);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", first.Path);
        TestAssert.Equal(SceneCatalogEntry.PackedSceneExpectedType, first.ExpectedType);
        TestAssert.Equal("Scene key resolved.", first.Message);
        TestAssert.Equal(first, second);
    }

    public static void ResolverResultPayloadsStayPlain()
    {
        RequireProperty(typeof(ISceneKeyResolver), nameof(ISceneKeyResolver.Entries), typeof(IReadOnlyList<SceneCatalogEntry>));
        RequireMethod(typeof(ISceneKeyResolver), nameof(ISceneKeyResolver.Resolve), typeof(SceneKeyResolutionResult), typeof(string));
        RequireProperty(typeof(SceneCatalogEntry), nameof(SceneCatalogEntry.SceneKey), typeof(string));
        RequireProperty(typeof(SceneCatalogEntry), nameof(SceneCatalogEntry.Path), typeof(string));
        RequireProperty(typeof(SceneCatalogEntry), nameof(SceneCatalogEntry.ExpectedType), typeof(string));
        RequireProperty(typeof(SceneCatalogEntry), nameof(SceneCatalogEntry.DiagnosticName), typeof(string));
        RequireProperty(typeof(SceneCatalogEntry), nameof(SceneCatalogEntry.DisplayName), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.SceneKey), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.Path), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.ExpectedType), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.Message), typeof(string));
        RequireProperty(typeof(SceneKeyResolutionResult), nameof(SceneKeyResolutionResult.Diagnostic), typeof(SceneKeyValidationDiagnostic));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.Code), typeof(string));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.Message), typeof(string));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.Severity), typeof(FrameworkDiagnosticSeverity));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.Audience), typeof(FrameworkDiagnosticAudience));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.SuggestedAction), typeof(FrameworkDiagnosticAction));
        RequireProperty(typeof(SceneKeyValidationDiagnostic), nameof(SceneKeyValidationDiagnostic.Context), typeof(IReadOnlyDictionary<string, string>));
        RequireProperty(typeof(SceneKeyValidationResult), nameof(SceneKeyValidationResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SceneKeyValidationResult), nameof(SceneKeyValidationResult.NormalizedValue), typeof(string));
        RequireProperty(typeof(SceneKeyValidationResult), nameof(SceneKeyValidationResult.Diagnostics), typeof(IReadOnlyList<SceneKeyValidationDiagnostic>));
        RequireProperty(typeof(SceneCatalogValidationResult), nameof(SceneCatalogValidationResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SceneCatalogValidationResult), nameof(SceneCatalogValidationResult.ValidEntries), typeof(IReadOnlyList<SceneCatalogEntry>));
        RequireProperty(typeof(SceneCatalogValidationResult), nameof(SceneCatalogValidationResult.Diagnostics), typeof(IReadOnlyList<SceneKeyValidationDiagnostic>));

        foreach (var type in SceneResolverPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void DuplicateSceneKeysAreRejectedDeterministically()
    {
        var duplicateKey = "scene.default.loading";
        var entries = new[]
        {
            new SceneCatalogEntry(duplicateKey, "res://addons/game_framework_project_default/scenes/default/Loading.tscn"),
            new SceneCatalogEntry("scene.default.main_menu", "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn"),
            new SceneCatalogEntry(duplicateKey, "res://scenes/alternate/Loading.tscn")
        };

        var ex = CaptureThrows<InvalidOperationException>(() => new SceneCatalog(entries));

        TestAssert.Equal($"Duplicate scene key is not allowed: {duplicateKey}", ex.Message);
    }

    public static void StaticLocalCatalogDoesNotRequireDeferredSystems()
    {
        var resolver = new SceneKeyResolver(GameFrameworkAtGodot.ProjectDefault.ProjectDefaultRuntimeCatalog.CreateSceneCatalog());
        var resolved = resolver.Resolve("scene.default.main_menu");

        TestAssert.True(resolved.Succeeded, "Static scene catalog should resolve without deferred systems.");
        TestAssert.Equal(0, resolver.Entries.Count(entry =>
            ContainsAny(
                entry.Path,
                "http://",
                "https://",
                "cdn",
                "manifest",
                "patch",
                "platform",
                "fairygui",
                "soundmanager")));

        foreach (var type in SceneResolverPublicTypes())
        {
            var referencedTypeNames = type
                .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .SelectMany(PublicMemberReferencedTypes)
                .Select(memberType => memberType.FullName ?? memberType.Name)
                .ToArray();

            TestAssert.Equal(0, referencedTypeNames.Count(name =>
                ContainsAny(
                    name,
                    "ResourceLoader",
                    "PackedScene",
                    "SceneTree",
                    "FairyGUI",
                    "SoundManager",
                    "PlatformSdk",
                    "Http",
                    "Network",
                    "Manifest",
                    "Patch")));
        }
    }

    public static void InvalidSceneKeysFailWithActionableDiagnostics()
    {
        var resolver = new SceneKeyResolver(SceneCatalog.CreateDefault());
        var cases = new (string? Key, string Code)[]
        {
            (null, SceneKeyValidation.EmptySceneKeyCode),
            ("", SceneKeyValidation.EmptySceneKeyCode),
            ("   ", SceneKeyValidation.EmptySceneKeyCode),
            ("scene.default.loading/../escape", SceneKeyValidation.MalformedSceneKeyCode),
            ("Scene.Default.Loading", SceneKeyValidation.MalformedSceneKeyCode),
            ("https://cdn.example.test/secret.tscn", SceneKeyValidation.MalformedSceneKeyCode),
            ("/tmp/private/Scene.tscn", SceneKeyValidation.MalformedSceneKeyCode),
            ("scene.default.missing", SceneKeyValidation.UnknownSceneKeyCode)
        };

        foreach (var (key, code) in cases)
        {
            var result = resolver.Resolve(key!);

            TestAssert.True(!result.Succeeded, $"Invalid scene key should fail: {key ?? "<null>"}.");
            TestAssert.Equal(code, result.ErrorCode);
            AssertDiagnosticIsActionable(result.Diagnostic!, code);
            TestAssert.True(result.Path is null, "Failed key resolution must not expose a local scene path.");
        }

        var duplicateResult = SceneCatalog.ValidateDefinitions(
        [
            new SceneCatalogEntryDefinition("scene.default.loading", "res://addons/game_framework_project_default/scenes/default/Loading.tscn"),
            new SceneCatalogEntryDefinition("scene.default.loading", "res://scenes/duplicate/Loading.tscn")
        ]);

        TestAssert.True(!duplicateResult.Succeeded, "Duplicate scene keys should fail catalog validation.");
        TestAssert.True(
            duplicateResult.Diagnostics.Any(diagnostic => diagnostic.Code == SceneKeyValidation.DuplicateSceneKeyCode),
            "Duplicate scene key diagnostic should be emitted.");
        TestAssert.Equal(
            0,
            duplicateResult.ValidEntries.Count(entry => entry.SceneKey == "scene.default.loading"));
    }

    public static void UnsafeScenePathsAreRejectedByCatalogValidation()
    {
        var cases = new (string Path, string Code)[]
        {
            ("http://cdn.example.test/scenes/Loading.tscn", SceneKeyValidation.RemoteScenePathCode),
            ("HTTPS://cdn.example.test/scenes/MainMenu.tscn", SceneKeyValidation.RemoteScenePathCode),
            ("file:///tmp/project/scenes/Loading.tscn", SceneKeyValidation.AbsoluteScenePathCode),
            ("/tmp/project/scenes/Loading.tscn", SceneKeyValidation.AbsoluteScenePathCode),
            ("C:\\project\\scenes\\Loading.tscn", SceneKeyValidation.AbsoluteScenePathCode),
            ("res://../escape/Loading.tscn", SceneKeyValidation.ParentEscapeScenePathCode),
            ("res://scenes\\..\\escape\\Loading.tscn", SceneKeyValidation.ParentEscapeScenePathCode),
            ("user://patches/scenes/Loading.tscn", SceneKeyValidation.UserPatchScenePathCode),
            ("scenes/local/Loading.tscn", SceneKeyValidation.NonResScenePathCode)
        };

        var definitions = cases
            .Select((item, index) => new SceneCatalogEntryDefinition(
                $"scene.invalid.case_{index}",
                item.Path))
            .ToArray();

        var result = SceneCatalog.ValidateDefinitions(definitions);

        TestAssert.True(!result.Succeeded, "Unsafe path definitions should fail validation.");
        TestAssert.Equal(0, result.ValidEntries.Count);
        foreach (var (_, code) in cases)
        {
            TestAssert.True(
                result.Diagnostics.Any(diagnostic => diagnostic.Code == code),
                $"Expected diagnostic code {code}.");
        }
    }

    public static void ValidationDiagnosticsAreActionableAndSanitized()
    {
        var result = SceneCatalog.ValidateDefinitions(
        [
            new SceneCatalogEntryDefinition("scene.default.secret", "/tmp/private/Scene.tscn")
        ]);
        var diagnostic = result.Diagnostics.Single();

        AssertDiagnosticIsActionable(diagnostic, SceneKeyValidation.AbsoluteScenePathCode);
        TestAssert.Equal("scene.default.secret", diagnostic.Context["scene_key"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["path"]);
        TestAssert.True(
            !diagnostic.Context.Values.Any(value => value.Contains("/tmp/private", StringComparison.Ordinal)),
            "Unsafe host-machine path details should not be echoed in diagnostic context.");

        var unsafeKeyResult = new SceneKeyResolver(SceneCatalog.CreateDefault()).Resolve("https://cdn.example.test/secret.tscn");

        TestAssert.Equal(SceneKeyValidation.MalformedSceneKeyCode, unsafeKeyResult.ErrorCode);
        TestAssert.True(
            unsafeKeyResult.Message.Contains("[redacted]", StringComparison.Ordinal),
            "Unsafe malformed scene-key diagnostic message should be redacted.");
        TestAssert.True(
            !unsafeKeyResult.Message.Contains("cdn.example.test", StringComparison.Ordinal),
            "Unsafe malformed scene-key diagnostic message should not expose endpoint details.");
        TestAssert.Equal("[redacted]", unsafeKeyResult.Diagnostic!.Context["scene_key"]);
    }

    public static void InvalidEntriesDoNotTriggerFallbackOrActivationBehavior()
    {
        var result = SceneCatalog.ValidateDefinitions(
        [
            new SceneCatalogEntryDefinition("scene.default.loading", "res://addons/game_framework_project_default/scenes/default/Loading.tscn"),
            new SceneCatalogEntryDefinition("scene.remote.loading", "https://cdn.example.test/manifest/loading.tscn"),
            new SceneCatalogEntryDefinition("scene.patch.loading", "user://patches/loading.tscn")
        ]);

        TestAssert.True(!result.Succeeded, "Remote and patch-like entries should fail local catalog validation.");
        TestAssert.Equal(1, result.ValidEntries.Count);
        TestAssert.True(
            result.Diagnostics.Any(diagnostic => diagnostic.SuggestedAction.Description.Contains("future resource-version", StringComparison.OrdinalIgnoreCase)),
            "Remote diagnostics should keep resource-version behavior out of this resolver.");
        TestAssert.True(
            result.Diagnostics.Any(diagnostic => diagnostic.SuggestedAction.Description.Contains("future patch catalog", StringComparison.OrdinalIgnoreCase)),
            "Patch diagnostics should keep activation behavior out of this resolver.");

        var resolver = new SceneKeyResolver(new SceneCatalog(result.ValidEntries));
        var resolved = resolver.Resolve("scene.default.loading");

        TestAssert.True(resolved.Succeeded, "A separate invalid candidate should not block a valid baseline entry.");
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", resolved.Path);
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static void RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, parameterTypes);
        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        TestAssert.Equal(returnType, method!.ReturnType);
    }

    private static IEnumerable<Type> SceneResolverPublicTypes()
    {
        yield return typeof(ISceneKeyResolver);
        yield return typeof(SceneCatalogEntry);
        yield return typeof(SceneCatalogEntryDefinition);
        yield return typeof(SceneCatalog);
        yield return typeof(SceneKeyResolver);
        yield return typeof(SceneKeyResolutionResult);
        yield return typeof(SceneKeyValidation);
        yield return typeof(SceneKeyValidationDiagnostic);
        yield return typeof(SceneKeyValidationResult);
        yield return typeof(SceneCatalogValidationResult);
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
                "ProjectDefault");
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertDiagnosticIsActionable(SceneKeyValidationDiagnostic diagnostic, string expectedCode)
    {
        TestAssert.Equal(expectedCode, diagnostic.Code);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.Message), "Diagnostic message should be readable.");
        TestAssert.True(
            diagnostic.Severity is FrameworkDiagnosticSeverity.Warning or FrameworkDiagnosticSeverity.Error,
            "Diagnostic severity should classify validation failures.");
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Label), "Diagnostic action label should be present.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Description), "Diagnostic action should explain remediation.");
    }

    private static TException CaptureThrows<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException ex)
        {
            return ex;
        }

        throw new Exception($"Expected exception {typeof(TException).Name} was not thrown.");
    }
}
