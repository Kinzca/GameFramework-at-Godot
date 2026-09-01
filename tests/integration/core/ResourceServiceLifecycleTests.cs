using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ResourceServiceLifecycleTests
{
    public static void RootRegistersResourceServiceAsRequiredCoreLifecycleService()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resource = root.GetService<IResourceService>();
        var resourceDescriptor = Descriptor(root, typeof(IResourceService));
        var adapterDescriptor = Descriptor(root, typeof(IResourceLoadAdapter));
        var loadingResolution = resource.Resolve("scene.default.loading");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(typeof(ResourceService), resourceDescriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, resourceDescriptor.Category);
        TestAssert.True(resourceDescriptor.RequiredForCoreBoot, "GF-RESOURCE should be registered as a required Core lifecycle service.");
        TestAssert.Equal(ServiceLifecycleState.Ready, resourceDescriptor.State);
        TestAssert.True(resourceDescriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "GF-RESOURCE should initialize after diagnostics is available.");
        TestAssert.True(!resourceDescriptor.EditorOnly, "GF-RESOURCE should be runtime Core, not editor-only.");
        TestAssert.Equal(typeof(LocalResourceLoadAdapter), adapterDescriptor.ImplementationType);
        TestAssert.True(adapterDescriptor.ReplaceableAdapterSlot, "Default resource adapter should be marked as a replaceable Core adapter slot.");
        TestAssert.True(!adapterDescriptor.RequiredForCoreBoot, "The default adapter slot should not become a separate Core boot requirement.");
        TestAssert.Equal(ResourceResolveStatus.UnknownKey, loadingResolution.Status);
        TestAssert.True(
            !ResourceCatalog.CreateDefault().Entries.Any(),
            "Core-only GF-RESOURCE catalog should remain empty until Project Default explicitly supplies its catalog.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IResourceService)).State);
    }

    public static void RootUsesPreRegisteredResourceLoadAdapterSlot()
    {
        var registry = new ServiceRegistry();
        var adapter = new TrackingResourceLoadAdapter();
        registry.Register<IResourceLoadAdapter>(
            adapter,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        var root = new FrameworkRootRuntime(
            new FrameworkContext(registry, new BufferedFrameworkDiagnostics()),
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog()));

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resource = root.GetService<IResourceService>();
        var loaded = resource.LoadAsync<object>("scene.default.loading", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var adapterDescriptor = Descriptor(root, typeof(IResourceLoadAdapter));

        TestAssert.True(loaded is not null, "ResourceService should return the pre-registered adapter result.");
        TestAssert.Equal(typeof(TrackingResourceLoadAdapter), adapterDescriptor.ImplementationType);
        TestAssert.True(adapterDescriptor.ReplaceableAdapterSlot, "Pre-registered resource adapter should retain replaceable slot metadata.");
        TestAssert.Equal(1, adapter.LoadCount);
        TestAssert.Equal("scene.default.loading", adapter.LastResourceKey);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void RequiredCoreCatalogFailureBlocksBootAndEmitsDiagnostics()
    {
        using var fixture = ResourceCatalogFixture.Create();
        var resourceService = new ResourceService(
        [
            ResourceCatalogEntryDefinition.Scene(
                "scene.core.missing",
                "res://addons/game_framework_project_default/scenes/default/MissingCoreScene.tscn",
                bootImpact: ResourceCatalogBootImpact.CoreRequired)
        ], new ResourceCatalogValidationOptions(fixture.Root, checkLocalFiles: true));
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            resourceService: resourceService);

        TestAssert.Throws<InvalidOperationException>(() => root.BootAsync(CancellationToken.None).GetAwaiter().GetResult());
        var descriptor = Descriptor(root, typeof(IResourceService));
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var catalogDiagnostic = diagnostics.Single(record => record.Code == ResourceCatalogValidation.MissingLocalFileCode);
        var serviceDiagnostic = diagnostics.Single(record => record.Code == "gf.services.initialization_failed" &&
            record.Context["service_name"] == "GF-RESOURCE");

        TestAssert.Equal(FrameworkBootState.Failed, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Failed, descriptor.State);
        TestAssert.Equal("GF-RESOURCE", catalogDiagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, catalogDiagnostic.Severity);
        TestAssert.True(catalogDiagnostic.BlocksBoot, "Core-required missing resources should block boot.");
        TestAssert.True(serviceDiagnostic.BlocksBoot, "Service initialization failure should remain boot-blocking.");
        TestAssert.True(diagnostics.Any(record => record.Code == "gf.boot.boot_failed" && record.BlocksBoot), "Root boot failure should remain visible after GF-RESOURCE failure.");
    }

    public static void ProjectDefaultCatalogFailureDoesNotBlockCoreOnlyBoot()
    {
        using var fixture = ResourceCatalogFixture.Create();
        fixture.Write("assets/core/present_resource.tres", "core placeholder");
        var resourceService = new ResourceService(
        [
            new ResourceCatalogEntryDefinition(
                "resource.core.present",
                ResourceCatalogCategory.Generic,
                "res://assets/core/present_resource.tres",
                bootImpact: ResourceCatalogBootImpact.CoreRequired),
            ResourceCatalogEntryDefinition.Ui(
                "ui.projectdefault.missing",
                "res://ui/default/MissingLoadingPanel.tscn",
                bootImpact: ResourceCatalogBootImpact.ProjectDefault)
        ], new ResourceCatalogValidationOptions(fixture.Root, checkLocalFiles: true));
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            resourceService: resourceService);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resource = root.GetService<IResourceService>();
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var projectDefaultDiagnostic = diagnostics.Single(record => record.Code == ResourceCatalogValidation.MissingLocalFileCode);

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IResourceService)).State);
        TestAssert.True(resource.Resolve("resource.core.present").Succeeded, "Valid Core catalog entries should remain available.");
        TestAssert.Equal(ResourceResolveStatus.UnknownKey, resource.Resolve("ui.projectdefault.missing").Status);
        TestAssert.Equal("GF-RESOURCE", projectDefaultDiagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, projectDefaultDiagnostic.Severity);
        TestAssert.True(!projectDefaultDiagnostic.BlocksBoot, "Project Default resource catalog issues must not block Core-only boot.");
        TestAssert.True(!diagnostics.Any(record => record.SystemId == "GF-RESOURCE" && record.BlocksBoot), "Project Default catalog diagnostics must not accidentally block Core-only boot.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class ResourceCatalogFixture : IDisposable
    {
        private ResourceCatalogFixture(string root)
        {
            Root = root;
        }

        public string Root { get; }

        public static ResourceCatalogFixture Create()
        {
            var root = Path.Combine(Path.GetTempPath(), "gf-resource-lifecycle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            return new ResourceCatalogFixture(root);
        }

        public void Write(string relativePath, string contents)
        {
            var path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }

    private sealed class TrackingResourceLoadAdapter : IResourceLoadAdapter
    {
        public string AdapterName => "test.resource.tracking";

        public int LoadCount { get; private set; }

        public string? LastResourceKey { get; private set; }

        public Task<ResourceLoadAdapterResult> LoadAsync(
            ResourceLoadAdapterRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            LastResourceKey = request.ResourceKey;
            return Task.FromResult(ResourceLoadAdapterResult.Loaded(new object()));
        }
    }
}
