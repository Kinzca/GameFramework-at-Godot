using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ResourceCatalogTests
{
    public static void ResourceCatalogContractsExposeApprovedCoreSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IResourceService)), "IResourceService should be lifecycle-compatible.");
        RequireMethod(typeof(IResourceService), nameof(IResourceService.Resolve), typeof(ResourceResolveResult), typeof(string));
        RequireGenericMethod(typeof(IResourceService), nameof(IResourceService.Load), returnsGenericArgument: true, returnsGenericArgumentTask: false, typeof(string), typeof(ResourceLoadOptions));
        RequireGenericMethod(typeof(IResourceService), nameof(IResourceService.LoadAsync), returnsGenericArgument: false, returnsGenericArgumentTask: true, typeof(string), typeof(ResourceLoadOptions), typeof(CancellationToken));
        RequireGenericMethod(typeof(IResourceService), nameof(IResourceService.TryGetCached), typeof(bool), typeof(string), typeof(object).MakeByRefType());
        RequireMethod(typeof(IResourceService), nameof(IResourceService.InspectCache), typeof(ResourceCacheLookupResult), typeof(string));
        RequireGenericMethod(typeof(IResourceService), nameof(IResourceService.InspectCache), typeof(ResourceCacheLookupResult), typeof(string));
        RequireMethod(typeof(IResourceService), nameof(IResourceService.Release), typeof(ResourceReleaseResult), typeof(string));
        RequireMethod(typeof(IResourceLoadAdapter), nameof(IResourceLoadAdapter.LoadAsync), typeof(Task<ResourceLoadAdapterResult>), typeof(ResourceLoadAdapterRequest), typeof(CancellationToken));

        RequireProperty(typeof(ResourceKey), nameof(ResourceKey.Value), typeof(string));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.ResourceKey), typeof(string));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.Category), typeof(ResourceCatalogCategory));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.Path), typeof(string));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.ExpectedType), typeof(string));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.Source), typeof(ResourceCatalogSource));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.DiagnosticName), typeof(string));
        RequireProperty(typeof(ResourceCatalogEntry), nameof(ResourceCatalogEntry.DisplayName), typeof(string));
        RequireProperty(typeof(ResourceCatalog), nameof(ResourceCatalog.Entries), typeof(IReadOnlyList<ResourceCatalogEntry>));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.Status), typeof(ResourceResolveStatus));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.ResourceKey), typeof(string));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.Category), typeof(ResourceCatalogCategory));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.ExpectedType), typeof(string));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.Source), typeof(ResourceCatalogSource));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.ErrorCode), typeof(string));
        RequireProperty(typeof(ResourceResolveResult), nameof(ResourceResolveResult.Message), typeof(string));
        RequireProperty(typeof(ResourceLoadOptions), nameof(ResourceLoadOptions.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(ResourceLoadOptions), nameof(ResourceLoadOptions.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(ResourceLoadOptions), nameof(ResourceLoadOptions.ReportProgress), typeof(bool));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.Status), typeof(ResourceCacheLookupStatus));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.ResourceKey), typeof(string));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.ErrorCode), typeof(string));
        RequireProperty(typeof(ResourceCacheLookupResult), nameof(ResourceCacheLookupResult.Message), typeof(string));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.ResourceKey), typeof(string));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.ResourcePath), typeof(string));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.Category), typeof(ResourceCatalogCategory));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.ExpectedType), typeof(string));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.LoadMode), typeof(ResourceLoadMode));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.CachePolicy), typeof(ResourceCachePolicy));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.Source), typeof(ResourceCatalogSource));
        RequireProperty(typeof(ResourceLoadAdapterRequest), nameof(ResourceLoadAdapterRequest.ReportProgress), typeof(bool));
        RequireProperty(typeof(ResourceLoadAdapterResult), nameof(ResourceLoadAdapterResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ResourceLoadAdapterResult), nameof(ResourceLoadAdapterResult.Status), typeof(ResourceLoadAdapterStatus));
        RequireProperty(typeof(ResourceLoadAdapterResult), nameof(ResourceLoadAdapterResult.Resource), typeof(object));
        RequireProperty(typeof(ResourceLoadAdapterResult), nameof(ResourceLoadAdapterResult.ErrorCode), typeof(string));
        RequireProperty(typeof(ResourceLoadAdapterResult), nameof(ResourceLoadAdapterResult.Message), typeof(string));
        RequireProperty(typeof(ResourceReleaseResult), nameof(ResourceReleaseResult.Succeeded), typeof(bool));
        RequireProperty(typeof(ResourceReleaseResult), nameof(ResourceReleaseResult.Status), typeof(ResourceReleaseStatus));
        RequireProperty(typeof(ResourceReleaseResult), nameof(ResourceReleaseResult.ResourceKey), typeof(string));
        RequireProperty(typeof(ResourceReleaseResult), nameof(ResourceReleaseResult.Message), typeof(string));
        RequireProperty(typeof(ResourceReleaseResult), nameof(ResourceReleaseResult.ErrorCode), typeof(string));

        foreach (var type in ResourcePublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void DefaultResourceCatalogResolvesSceneKeysWithoutDeferredSystems()
    {
        var catalog = GameFrameworkAtGodot.ProjectDefault.ProjectDefaultRuntimeCatalog.CreateResourceCatalog();

        TestAssert.Equal(3, catalog.Entries.Count);
        var loading = catalog.Entries.Single(entry => entry.ResourceKey == "scene.default.loading");
        var mainMenu = catalog.Entries.Single(entry => entry.ResourceKey == "scene.default.main_menu");
        var loadingUi = catalog.Entries.Single(entry => entry.ResourceKey == "ui.default.loading");

        TestAssert.Equal(ResourceCatalogCategory.Scene, loading.Category);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", loading.Path);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/MainMenu.tscn", mainMenu.Path);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, loading.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, loading.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, loading.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.BuiltIn, loading.Source);
        TestAssert.Equal("default-loading", loading.DiagnosticName);
        TestAssert.Equal("Default Main Menu", mainMenu.DisplayName);
        TestAssert.Equal(ResourceCatalogCategory.Ui, loadingUi.Category);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", loadingUi.Path);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, loadingUi.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, loadingUi.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.Session, loadingUi.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.EditorAuthored, loadingUi.Source);
        TestAssert.Equal("default-loading-ui", loadingUi.DiagnosticName);

        TestAssert.True(catalog.TryGet("scene.default.loading", out var resolvedEntry), "Known resource key should resolve through the catalog.");
        TestAssert.Equal(loading, resolvedEntry);
        TestAssert.True(catalog.TryGet("ui.default.loading", out var resolvedUiEntry), "Known UI resource key should resolve through the catalog.");
        TestAssert.Equal(loadingUi, resolvedUiEntry);

        var resolved = catalog.Resolve("scene.default.main_menu");

        TestAssert.True(resolved.Succeeded, "Known resource key should produce a successful public resolution.");
        TestAssert.Equal(ResourceResolveStatus.Resolved, resolved.Status);
        TestAssert.Equal("scene.default.main_menu", resolved.ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Scene, resolved.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, resolved.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, resolved.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, resolved.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.BuiltIn, resolved.Source);
        TestAssert.Equal("Resource key resolved.", resolved.Message);
        TestAssert.True(typeof(ResourceResolveResult).GetProperty("Path") is null, "Public resource resolve result must not expose catalog-owned paths.");

        var unknown = catalog.Resolve("scene.default.missing");

        TestAssert.True(!unknown.Succeeded, "Unknown resource key should fail without throwing.");
        TestAssert.Equal(ResourceResolveStatus.UnknownKey, unknown.Status);
        TestAssert.Equal("gf.resource.key.unknown", unknown.ErrorCode);
    }

    public static void ResourceMetadataSupportsCatalogCategoriesLoadModesAndCachePolicies()
    {
        var ui = ResourceCatalogEntry.Ui(
            "ui.default.loading_panel",
            "res://ui/default/LoadingPanel.tscn",
            ResourceLoadMode.Threaded,
            ResourceCachePolicy.Session,
            ResourceCatalogSource.EditorAuthored,
            diagnosticName: "default-loading-panel",
            displayName: "Default Loading Panel");
        var config = new ResourceCatalogEntry(
            "config.projectdefault.startup",
            ResourceCatalogCategory.Config,
            "res://addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes",
            ResourceCatalogEntry.BytesExpectedType,
            ResourceLoadMode.Synchronous,
            ResourceCachePolicy.Permanent,
            ResourceCatalogSource.GeneratedConfig);
        var generic = new ResourceCatalogEntry(
            "resource.test.generic",
            ResourceCatalogCategory.Generic,
            "res://addons/game_framework/test/generic.tres");
        var catalog = new ResourceCatalog([ui, config, generic]);

        TestAssert.Equal(3, catalog.Entries.Count);
        TestAssert.True(catalog.TryGet("ui.default.loading_panel", out var resolvedUi), "UI resource key should resolve.");
        TestAssert.Equal(ResourceCatalogCategory.Ui, resolvedUi!.Category);
        TestAssert.Equal(ResourceLoadMode.Threaded, resolvedUi.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.Session, resolvedUi.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.EditorAuthored, resolvedUi.Source);
        TestAssert.True(catalog.TryGet("config.projectdefault.startup", out var resolvedConfig), "Config resource key should resolve.");
        TestAssert.Equal(ResourceCatalogCategory.Config, resolvedConfig!.Category);
        TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, resolvedConfig.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.Synchronous, generic.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.None, generic.CachePolicy);
        TestAssert.Equal(ResourceCatalogSource.BuiltIn, generic.Source);

        var options = new ResourceLoadOptions(ResourceLoadMode.DeferredSynchronous, ResourceCachePolicy.SceneTransition, reportProgress: true);

        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, options.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, options.CachePolicy);
        TestAssert.True(options.ReportProgress, "Load progress preference should be plain metadata.");
        TestAssert.True(Enum.GetValues<ResourceLoadMode>().Contains(ResourceLoadMode.Synchronous), "Synchronous load mode should exist.");
        TestAssert.True(Enum.GetValues<ResourceLoadMode>().Contains(ResourceLoadMode.DeferredSynchronous), "Deferred synchronous load mode should exist.");
        TestAssert.True(Enum.GetValues<ResourceLoadMode>().Contains(ResourceLoadMode.Threaded), "Threaded load mode should exist.");
        TestAssert.True(Enum.GetValues<ResourceCachePolicy>().Contains(ResourceCachePolicy.None), "None cache policy should exist.");
        TestAssert.True(Enum.GetValues<ResourceCachePolicy>().Contains(ResourceCachePolicy.SceneTransition), "Scene transition cache policy should exist.");
        TestAssert.True(Enum.GetValues<ResourceCachePolicy>().Contains(ResourceCachePolicy.Session), "Session cache policy should exist.");
        TestAssert.True(Enum.GetValues<ResourceCachePolicy>().Contains(ResourceCachePolicy.Permanent), "Permanent cache policy should exist.");
    }

    public static void ResourceContractsRejectInvalidKeysAndDuplicateCatalogEntries()
    {
        var catalog = ResourceCatalog.CreateDefault();

        TestAssert.Equal("scene.default.loading", new ResourceKey(" scene.default.loading ").Value);
        TestAssert.True(!catalog.TryGet("Scene.Default.Loading", out _), "Malformed uppercase keys should not resolve.");
        TestAssert.Equal(ResourceResolveStatus.InvalidKey, catalog.Resolve("Scene.Default.Loading").Status);
        TestAssert.Equal("gf.resource.key.invalid", catalog.Resolve("https://cdn.example.test/secret.tscn").ErrorCode);
        TestAssert.Throws<ArgumentException>(() => new ResourceKey("scene.default.loading/../escape"));
        TestAssert.Throws<ArgumentException>(() => new ResourceCatalogEntry("scene.bad.absolute", ResourceCatalogCategory.Scene, "/tmp/Loading.tscn", ResourceCatalogEntry.PackedSceneExpectedType));
        TestAssert.Throws<ArgumentException>(() => new ResourceCatalogEntry("scene.bad.parent", ResourceCatalogCategory.Scene, "res://../Loading.tscn", ResourceCatalogEntry.PackedSceneExpectedType));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new ResourceCatalogEntry("resource.bad.category", (ResourceCatalogCategory)999, "res://valid/path.tres"));

        var duplicateKey = "scene.default.loading";
        var duplicateEntries = new[]
        {
            ResourceCatalogEntry.Scene(duplicateKey, "res://addons/game_framework_project_default/scenes/default/Loading.tscn"),
            ResourceCatalogEntry.Scene(duplicateKey, "res://addons/game_framework_project_default/scenes/default/OtherLoading.tscn")
        };
        var ex = CaptureThrows<InvalidOperationException>(() => new ResourceCatalog(duplicateEntries));

        TestAssert.Equal($"Duplicate resource key is not allowed: {duplicateKey}", ex.Message);
    }

    public static void ResourceContractsAvoidRuntimeLoadAndDeferredSystemDrift()
    {
        foreach (var type in ResourcePublicTypes())
        {
            AssertPublicApiIsPlain(type);
            foreach (var memberType in PublicApiTypes(type))
            {
                var name = memberType.FullName ?? memberType.Name;
                TestAssert.True(
                    !ContainsAny(
                        name,
                        "ResourceLoader",
                        "SceneTree",
                        "Variant",
                        "FairyGUI",
                        "SoundManager",
                        "PlatformSdk",
                        "Luban",
                        "Json",
                        "Excel",
                        "ProjectDefault"),
                    $"{type.Name} should not expose deferred runtime/tooling type {name}.");
            }
        }

        foreach (var path in ResourceContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens())
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{path} must stay contract/catalog-only and avoid runtime token {token}.");
            }
        }
    }

    private static IReadOnlyList<Type> ResourcePublicTypes()
    {
        return
        [
            typeof(IResourceService),
            typeof(ResourceKey),
            typeof(ResourceCatalogEntry),
            typeof(ResourceCatalog),
            typeof(ResourceCatalogCategory),
            typeof(ResourceCatalogSource),
            typeof(ResourceLoadMode),
            typeof(ResourceCachePolicy),
            typeof(ResourceCacheLookupStatus),
            typeof(ResourceCacheLookupResult),
            typeof(ResourceLoadAdapterStatus),
            typeof(ResourceLoadAdapterRequest),
            typeof(ResourceLoadAdapterResult),
            typeof(IResourceLoadAdapter),
            typeof(LocalResourceLoadAdapter),
            typeof(ResourceService),
            typeof(ResourceResolveStatus),
            typeof(ResourceResolveResult),
            typeof(ResourceLoadOptions),
            typeof(ResourceReleaseStatus),
            typeof(ResourceReleaseResult)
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
        var method = FindMethod(owner, name, genericMethod: false, parameterTypes);
        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static MethodInfo RequireGenericMethod(
        Type owner,
        string name,
        Type expectedReturnType,
        params Type[] parameterTypes)
    {
        return RequireGenericMethod(owner, name, expectedReturnType, returnsGenericArgument: false, returnsGenericArgumentTask: false, parameterTypes);
    }

    private static MethodInfo RequireGenericMethod(
        Type owner,
        string name,
        bool returnsGenericArgument,
        bool returnsGenericArgumentTask,
        params Type[] parameterTypes)
    {
        return RequireGenericMethod(owner, name, typeof(object), returnsGenericArgument, returnsGenericArgumentTask, parameterTypes);
    }

    private static MethodInfo RequireGenericMethod(
        Type owner,
        string name,
        Type expectedReturnType,
        bool returnsGenericArgument,
        bool returnsGenericArgumentTask,
        params Type[] parameterTypes)
    {
        var method = FindMethod(owner, name, genericMethod: true, parameterTypes);
        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        var effectiveReturnType = expectedReturnType;
        if (returnsGenericArgument)
        {
            effectiveReturnType = method!.GetGenericArguments().Single();
        }
        else if (returnsGenericArgumentTask)
        {
            effectiveReturnType = typeof(Task<>).MakeGenericType(method!.GetGenericArguments().Single());
        }

        TestAssert.Equal(effectiveReturnType, method!.ReturnType);
        return method;
    }

    private static MethodInfo? FindMethod(
        Type owner,
        string name,
        bool genericMethod,
        Type[] parameterTypes)
    {
        return owner.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.IsGenericMethodDefinition == genericMethod &&
                HasMatchingParameters(candidate, parameterTypes));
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
        if (type.IsByRef)
        {
            type = type.GetElementType()!;
        }

        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType.IsGenericType)
        {
            return effectiveType.GetGenericArguments().Any(IsForbiddenPayloadType);
        }

        if (effectiveType.IsGenericParameter)
        {
            return false;
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(effectiveType) ||
            ContainsAny(
                effectiveType.FullName ?? effectiveType.Name,
                "ResourceLoader",
                "SceneTree",
                "Variant",
                "FairyGUI",
                "SoundManager",
                "PlatformSdk",
                "Luban");
    }

    private static IReadOnlyList<string> ResourceContractSourceFiles()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        return
        [
            Path.Combine(runtimeRoot, "IResourceService.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalog.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogEntry.cs"),
            Path.Combine(runtimeRoot, "ResourceKey.cs"),
            Path.Combine(runtimeRoot, "ResourceResolveResult.cs"),
            Path.Combine(runtimeRoot, "ResourceLoadOptions.cs"),
            Path.Combine(runtimeRoot, "ResourceCacheLookupResult.cs"),
            Path.Combine(runtimeRoot, "ResourceLoadAdapterRequest.cs"),
            Path.Combine(runtimeRoot, "ResourceLoadAdapterResult.cs"),
            Path.Combine(runtimeRoot, "IResourceLoadAdapter.cs"),
            Path.Combine(runtimeRoot, "LocalResourceLoadAdapter.cs"),
            Path.Combine(runtimeRoot, "ResourceService.cs"),
            Path.Combine(runtimeRoot, "ResourceReleaseResult.cs")
        ];
    }

    private static IReadOnlyList<string> ForbiddenSourceTokens()
    {
        return
        [
            "ResourceLoader",
            "SceneTree",
            "FileAccess",
            "ChangeSceneToFile",
            "ChangeSceneToPacked",
            "Luban",
            "Excel",
            "JsonSerializer",
            "http://",
            "https://",
            "/Users/",
            "/tmp/"
        ];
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

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }
}
