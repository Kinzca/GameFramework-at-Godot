using GameFrameworkAtGodot.Core;

internal sealed class TestVersionService : IVersionService
{
    public TestVersionService(VersionBuildMode buildMode)
    {
        Current = new FrameworkVersionInfo(
            "test-framework",
            "1.0.0",
            "test-build",
            "test-config",
            "test-resources",
            buildMode == VersionBuildMode.Release ? "release" : "dev",
            buildMode == VersionBuildMode.Release ? "production" : "local",
            "test",
            buildMode);
    }

    public string ServiceName => "TEST-GF-VERSION";

    public IReadOnlyList<Type> RequiredServices => [];

    public IReadOnlyList<Type> OptionalServices => [];

    public FrameworkVersionInfo Current { get; }

    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public VersionCompatibilityResult CheckResourceManifest(VersionResourceManifestInfo manifestInfo) =>
        VersionCompatibilityResult.Compatible();

    public VersionCompatibilityResult CheckEndpoint(VersionEndpointProfile endpointProfile) =>
        VersionCompatibilityResult.Compatible();

    public VersionCompatibilityResult CheckEnvironment(
        string environmentId,
        VersionEnvironmentPolicyOptions? options = null) =>
        VersionEnvironmentPolicy.CheckEnvironmentAllowed(Current, environmentId, options);

    public VersionEnvironmentResolutionResult ResolveActiveEnvironment(
        VersionEnvironmentPolicyOptions? options = null) =>
        VersionEnvironmentPolicy.Resolve(Current, settingsService: null, options);
}
