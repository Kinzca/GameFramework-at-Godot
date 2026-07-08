using GameFrameworkAtGodot.Core;

internal static class VersionServiceRootIntegrationTests
{
    public static void RootRegistersVersionServiceAsRequiredCoreLifecycleService()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var version = root.GetService<IVersionService>();
        var descriptor = Descriptor(root, typeof(IVersionService));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(version is VersionService, "Root should expose the default GF-VERSION service.");
        TestAssert.Equal(typeof(VersionService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.RequiredForCoreBoot, "GF-VERSION should be a required Core lifecycle service.");
        TestAssert.True(!descriptor.ReplaceableAdapterSlot, "GF-VERSION is a Core authority, not a replaceable adapter slot.");
        TestAssert.True(!descriptor.EditorOnly, "GF-VERSION should be runtime Core, not editor-only.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "GF-VERSION should initialize after diagnostics.");
        TestAssert.True(descriptor.OptionalServices.Contains(typeof(ISettingsService)), "GF-VERSION may use GF-SETTINGS for environment overrides.");

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IVersionService)).State);
    }

    public static void CurrentVersionAvailableAfterCoreInitialization()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var version = root.GetService<IVersionService>();
        var service = (VersionService)version;
        var snapshot = service.GetHealthSnapshot();
        var environment = version.ResolveActiveEnvironment();

        TestAssert.Equal(VersionBuildInfoLoadStatus.Succeeded, snapshot.LoadStatus);
        TestAssert.True(snapshot.MetadataLoaded, "Committed build-info metadata should load in local editor runs.");
        TestAssert.True(snapshot.IsPlaceholder, "Story 006 should keep local/editor metadata explicitly marked as placeholder.");
        TestAssert.True(!snapshot.ReleaseAuthoritative, "Local/editor placeholder metadata must not be release-authoritative.");
        TestAssert.Equal(VersionBuildInfoSchema.DefaultResourcePath, snapshot.SourcePath);
        TestAssert.Equal("local-editor-placeholder", version.Current.BuildId);
        TestAssert.Equal("dev", version.Current.Channel);
        TestAssert.Equal("local", version.Current.Environment);
        TestAssert.Equal("editor", version.Current.Platform);
        TestAssert.Equal(VersionBuildMode.Development, version.Current.BuildMode);
        TestAssert.True(environment.Succeeded, "Default metadata environment should resolve through GF-VERSION.");
        TestAssert.Equal("local", environment.ActiveEnvironment);
    }

    public static void MissingMetadataDegradesHealthWithoutBlockingCoreBoot()
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            versionService: new VersionService(new MissingBuildInfoSource()));

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var version = (VersionService)root.GetService<IVersionService>();
        var snapshot = version.GetHealthSnapshot();
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));
        var versionHealth = health.Results.Single(result => result.ReporterId == "gf.version.health");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IVersionService)).State);
        TestAssert.Equal(VersionBuildInfoLoadStatus.MissingFile, snapshot.LoadStatus);
        TestAssert.True(!snapshot.MetadataLoaded, "Missing build metadata should be visible as degraded state.");
        TestAssert.Equal("local-editor-fallback", version.Current.BuildId);
        TestAssert.Equal("dev", version.Current.Channel);
        TestAssert.Equal("local", version.Current.Environment);
        TestAssert.True(diagnostics.Any(record => record.Code == "gf.version.build_info.missing_file" && !record.BlocksBoot), "Missing metadata should emit a non-blocking GF-VERSION diagnostic.");
        TestAssert.Equal(HealthStatus.Degraded, versionHealth.Status);
        TestAssert.Equal(HealthStatus.Degraded, health.Status);
        TestAssert.True(health.BlockingDiagnostics.All(record => record.SystemId != "GF-VERSION"), "GF-VERSION degraded metadata should not block Core-only boot.");
    }

    public static void CoreOnlyBootDoesNotRequireProjectDefaultNetworkPlatformOrBuildTooling()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var version = root.GetService<IVersionService>();
        var resourceCheck = version.CheckResourceManifest(new VersionResourceManifestInfo(
            VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
            version.Current.AppVersion,
            version.Current.ResourceManifestVersion,
            version.Current.BuildId,
            version.Current.ConfigBuildId,
            version.Current.Channel,
            version.Current.Platform,
            minimumAppVersion: null));
        var endpointCheck = version.CheckEndpoint(new VersionEndpointProfile(
            "endpoint.default.local",
            version.Current.Environment,
            version.Current.Channel,
            version.Current.Platform,
            minimumAppVersion: null,
            buildId: null));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(resourceCheck.Succeeded, "GF-VERSION should check resource manifest identity without GF-RESOURCE patch activation.");
        TestAssert.True(endpointCheck.Succeeded, "GF-VERSION should check endpoint identity without opening network transports.");
        TestAssert.True(!root.Context.Services.Descriptors.Any(descriptor =>
            descriptor.ServiceType.FullName?.Contains("Build", StringComparison.OrdinalIgnoreCase) == true &&
            descriptor.RequiredForCoreBoot), "Story 006 must not introduce a GF-BUILD required Core service.");
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private sealed class MissingBuildInfoSource : IVersionBuildInfoSource
    {
        public string SourcePath => VersionBuildInfoSchema.DefaultResourcePath;

        public Task<VersionBuildInfoSourceReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(VersionBuildInfoSourceReadResult.Missing(SourcePath));
        }
    }

}
