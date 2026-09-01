using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ResourceConfigCatalogIntegrationTests
{
    public static void GeneratedStartupSceneKeysValidateAgainstResourceCatalogAndFiles()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        using var installedPackage = new ProjectDefaultPackageFixture();
        var config = CreateConfigService(repositoryRoot);
        var configLoad = config.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var startup = DefaultStartupSettingsReader.Read(config, new BufferedFrameworkDiagnostics());
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var resourceService = CreateInitializedResourceService(catalog);

        var validation = ResourceConfigCatalogValidator.ValidateSceneKeys(
            resourceService,
            catalog,
            StartupSceneKeys(startup),
            installedPackage.Root);

        TestAssert.True(configLoad.Succeeded, "Generated config should load before resource catalog enrichment checks.");
        TestAssert.True(validation.Succeeded, "Generated startup scene keys should validate against GF-RESOURCE and local scene files.");
        TestAssert.Equal(2, validation.Checks.Count);
        AssertValidSceneKey(validation.Checks.Single(check => check.FieldName == "main_menu_scene_key"), startup.MainSceneKey);
        AssertValidSceneKey(validation.Checks.Single(check => check.FieldName == "loading_scene_key"), startup.LoadingSceneKey);

        foreach (var sceneKey in new[] { startup.LoadingSceneKey, startup.MainSceneKey })
        {
            var loaded = resourceService.LoadAsync<object>(sceneKey, null, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            var cache = resourceService.InspectCache<object>(sceneKey);
            var release = resourceService.Release(sceneKey);
            var releasedCache = resourceService.InspectCache<object>(sceneKey);

            TestAssert.True(loaded is not null, "GF-RESOURCE should return an adapter-owned resource reference for: " + sceneKey);
            TestAssert.Equal(ResourceCacheLookupStatus.Hit, cache.Status);
            TestAssert.Equal(ResourceReleaseStatus.Released, release.Status);
            TestAssert.Equal(ResourceCacheLookupStatus.Released, releasedCache.Status);
        }
    }

    public static void ConfigBackedCatalogValidationRunsAfterIndependentResourceBoot()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        using var installedPackage = new ProjectDefaultPackageFixture();
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var resourceService = CreateInitializedResourceService(catalog);
        var preConfigResolution = resourceService.Resolve(DefaultStartupSettingsKeys.DefaultLoadingSceneKey);
        var config = CreateConfigService(repositoryRoot);

        TestAssert.True(preConfigResolution.Succeeded, "GF-RESOURCE baseline catalog should resolve default scene keys before GF-CONFIG loads.");
        TestAssert.True(!resourceService.RequiredServices.Contains(typeof(IConfigService)), "GF-RESOURCE bootstrap must not require IConfigService.");
        TestAssert.True(!resourceService.OptionalServices.Contains(typeof(IConfigService)), "GF-RESOURCE should not hide a GF-CONFIG boot dependency as optional service metadata.");
        TestAssert.True(!config.IsLoaded, "Config service should still be unloaded before the post-boot enrichment phase.");

        var configLoad = config.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var startup = DefaultStartupSettingsReader.Read(config, new BufferedFrameworkDiagnostics());
        var validation = ResourceConfigCatalogValidator.ValidateSceneKeys(
            resourceService,
            catalog,
            StartupSceneKeys(startup),
            installedPackage.Root);

        TestAssert.True(configLoad.Succeeded, "GF-CONFIG should load generated startup config after GF-RESOURCE is already initialized.");
        TestAssert.True(validation.Succeeded, "Config-backed catalog validation should run after both services are available.");
    }

    public static void MissingGeneratedSceneKeyIsDiagnosticAndDoesNotBlockCoreBoot()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var resourceService = CreateInitializedResourceService(catalog);

        var validation = ResourceConfigCatalogValidator.ValidateSceneKeys(
            resourceService,
            catalog,
            [new ResourceConfigCatalogKey("main_menu_scene_key", "scene.default.missing")],
            repositoryRoot);
        var failed = validation.FailedChecks.Single();

        TestAssert.True(!validation.Succeeded, "Missing Project Default generated scene keys should fail the Project Default proof path.");
        TestAssert.Equal(ResourceConfigCatalogValidationStatus.MissingCatalogEntry, failed.Status);
        TestAssert.Equal("gf.resource.key.unknown", failed.ErrorCode);
        TestAssert.True(!failed.LocalFileChecked, "Unknown keys should fail at catalog resolution before local file checks.");

        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(
            ResourceResolveStatus.UnknownKey,
            root.GetService<IResourceService>().Resolve(DefaultStartupSettingsKeys.DefaultLoadingSceneKey).Status);
        TestAssert.True(
            !root.Context.Services.Descriptors.Any(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            "Core GF-RESOURCE boot remains valid and free of Project Default registrations when a Project Default proof key is missing outside boot.");
        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void ConfigBackedCatalogRuntimeAvoidsPatchActivationScope()
    {
        foreach (var relativePath in new[]
        {
            "src/GameFramework.Runtime.Core/Runtime/ResourceConfigCatalogValidator.cs",
            "src/GameFramework.Runtime.Core/Runtime/ResourceConfigCatalogValidationResult.cs",
            "src/GameFramework.Runtime.Core/Runtime/ResourceConfigCatalogKeyCheck.cs"
        })
        {
            var source = ReadRepositoryFile(relativePath);

            RejectContains(source, "cdn", relativePath);
            RejectContains(source, "http://", relativePath);
            RejectContains(source, "https://", relativePath);
            RejectContains(source, "download", relativePath);
            RejectContains(source, "PatchCatalog", relativePath);
            RejectContains(source, "ActivatePatch", relativePath);
            RejectContains(source, "VersionManifest", relativePath);
        }
    }

    private static ConfigService CreateConfigService(string repositoryRoot)
    {
        return new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(repositoryRoot)));
    }

    private static ResourceService CreateInitializedResourceService(ResourceCatalog catalog)
    {
        var resourceService = new ResourceService(catalog);
        var registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(new DiagnosticsService());
        resourceService.InitializeAsync(new FrameworkContext(registry, new BufferedFrameworkDiagnostics()), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return resourceService;
    }

    private static IReadOnlyList<ResourceConfigCatalogKey> StartupSceneKeys(DefaultStartupSettings startup)
    {
        return
        [
            new ResourceConfigCatalogKey("main_menu_scene_key", startup.MainSceneKey),
            new ResourceConfigCatalogKey("loading_scene_key", startup.LoadingSceneKey)
        ];
    }

    private static void AssertValidSceneKey(ResourceConfigCatalogKeyCheck check, string expectedKey)
    {
        TestAssert.True(check.Succeeded, check.Message);
        TestAssert.Equal(expectedKey, check.ResourceKey);
        TestAssert.Equal(ResourceConfigCatalogValidationStatus.Valid, check.Status);
        TestAssert.Equal(ResourceResolveStatus.Resolved, check.ResourceResolveStatus);
        TestAssert.Equal(ResourceCatalogCategory.Scene, check.Category);
        TestAssert.Equal(ResourceCatalogEntry.PackedSceneExpectedType, check.ExpectedType);
        TestAssert.Equal(ResourceLoadMode.DeferredSynchronous, check.LoadMode);
        TestAssert.Equal(ResourceCachePolicy.SceneTransition, check.CachePolicy);
        TestAssert.True(check.LocalFileChecked, "S4-05 should check S4-02 local scene files where repository context is available.");
        TestAssert.True(check.LocalFileExists, "The S4-02 local scene file should exist for: " + expectedKey);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RejectContains(string source, string token, string relativePath)
    {
        TestAssert.True(!source.Contains(token, StringComparison.OrdinalIgnoreCase), $"Runtime source should not implement ADR-0017 patch/update behavior in S4-05: {relativePath} token={token}");
    }
}
