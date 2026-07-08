using GameFrameworkAtGodot.Core;

internal static class NetworkEndpointPolicyTests
{
    public static void EndpointPolicyAllowsApprovedChannelEnvironmentPairsBeforeTransportActivation()
    {
        foreach (var (kind, channel, environment, buildMode) in new[]
        {
            (NetworkEndpointActivationKind.Request, "dev", "local", VersionBuildMode.Development),
            (NetworkEndpointActivationKind.Download, "qa", "staging", VersionBuildMode.Qa),
            (NetworkEndpointActivationKind.Realtime, "release", "production", VersionBuildMode.Release)
        })
        {
            var version = new StaticVersionService(Version(channel, environment, "macos", buildMode));
            var result = NetworkEndpointPolicy.CheckActivation(
                version,
                settingsService: null,
                kind,
                $"endpoint.{channel}.{environment}",
                new VersionEnvironmentPolicyOptions(reportMissingSettingsService: false));

            TestAssert.Equal(NetworkEndpointPolicyStatus.Allowed, result.Status);
            TestAssert.True(result.Succeeded, $"{kind} endpoint should pass policy for {channel}/{environment}.");
            TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.CompatibilityStatus);
            TestAssert.Equal(environment, result.EnvironmentId);
            TestAssert.Equal(0, result.IssueCodes.Count);
            TestAssert.Equal(0, result.Diagnostics.Count);
        }
    }

    public static void ReleaseLocalEndpointBlocksAllNetworkActivationKinds()
    {
        foreach (var kind in new[]
        {
            NetworkEndpointActivationKind.Request,
            NetworkEndpointActivationKind.Download,
            NetworkEndpointActivationKind.Realtime
        })
        {
            var result = NetworkEndpointPolicy.CheckActivation(
                new StaticVersionService(Version("release", "production", "macos", VersionBuildMode.Release)),
                kind,
                new VersionEndpointProfile("endpoint.release.local", "local", "release", "macos"));

            TestAssert.Equal(NetworkEndpointPolicyStatus.EndpointCompatibilityRejected, result.Status);
            TestAssert.True(!result.Succeeded, "Release/local endpoint activation must be blocked before transport startup.");
            TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.CompatibilityStatus);
            TestAssert.Equal("endpoint.release.local", result.EndpointId);
            TestAssert.Equal("local", result.EnvironmentId);
            TestAssert.Equal("gf.version.endpoint.environment_disallowed_for_channel", result.IssueCodes.Single());
            AssertNetworkPolicyDiagnostics(result);
        }
    }

    public static void MissingVersionServiceBlocksEndpointActivationWithoutTransport()
    {
        foreach (var kind in new[]
        {
            NetworkEndpointActivationKind.Request,
            NetworkEndpointActivationKind.Download,
            NetworkEndpointActivationKind.Realtime
        })
        {
            var result = NetworkEndpointPolicy.CheckActivation(
                versionService: null,
                settingsService: null,
                kind,
                "endpoint.dev.local");

            TestAssert.Equal(NetworkEndpointPolicyStatus.VersionServiceUnavailable, result.Status);
            TestAssert.True(!result.Succeeded, "Endpoint activation cannot proceed when GF-VERSION is absent.");
            TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.CompatibilityStatus);
            TestAssert.Equal(NetworkEndpointPolicy.MissingVersionIssueCode, result.IssueCodes.Single());
            AssertNetworkPolicyDiagnostics(result);
        }
    }

    public static void MissingVersionServiceStillRejectsRawEndpointIdentifiersBeforeDiagnostics()
    {
        foreach (var endpointId in new[]
        {
            "api.example.com",
            "api.example.com/v1/login",
            "https://api.example.test/login?token=secret",
            "endpoint.dev.local?token=secret",
            "Endpoint.Dev.Local"
        })
        {
            TestAssert.Throws<ArgumentException>(() => NetworkEndpointPolicy.CheckActivation(
                versionService: null,
                settingsService: null,
                NetworkEndpointActivationKind.Request,
                endpointId));
        }
    }

    public static void ExplicitEndpointProfileOverloadAppliesEnvironmentOptions()
    {
        var version = new StaticVersionService(Version("release", "production", "macos", VersionBuildMode.Release));
        var endpoint = new VersionEndpointProfile(
            "endpoint.release.staging",
            "staging",
            "release",
            "macos");

        var rejected = NetworkEndpointPolicy.CheckActivation(
            version,
            NetworkEndpointActivationKind.Request,
            endpoint);
        var allowed = NetworkEndpointPolicy.CheckActivation(
            version,
            NetworkEndpointActivationKind.Request,
            endpoint,
            new VersionEnvironmentPolicyOptions(allowReleaseStagingOverride: true));

        TestAssert.Equal(NetworkEndpointPolicyStatus.EndpointCompatibilityRejected, rejected.Status);
        TestAssert.True(!rejected.Succeeded, "Release/staging must be rejected without an explicit policy override.");
        TestAssert.Equal(NetworkEndpointPolicyStatus.Allowed, allowed.Status);
        TestAssert.True(allowed.Succeeded, "Explicit profile overload must honor release staging policy options.");
        TestAssert.Equal("endpoint.release.staging", allowed.EndpointId);
        TestAssert.Equal("staging", allowed.EnvironmentId);
    }

    public static void ExplicitEndpointProfileOverloadDoesNotBypassDisallowedEnvironments()
    {
        var version = new StaticVersionService(Version("release", "production", "macos", VersionBuildMode.Release));
        var result = NetworkEndpointPolicy.CheckActivation(
            version,
            NetworkEndpointActivationKind.Request,
            new VersionEndpointProfile("endpoint.release.local", "local", "release", "macos"),
            new VersionEnvironmentPolicyOptions(allowReleaseStagingOverride: true));

        TestAssert.Equal(NetworkEndpointPolicyStatus.EndpointCompatibilityRejected, result.Status);
        TestAssert.True(!result.Succeeded, "Explicit profile overload must not convert disallowed release/local endpoints into active environment matches.");
        TestAssert.Equal("gf.version.endpoint.environment_disallowed_for_channel", result.IssueCodes.Single());
    }

    public static void EndpointPolicyRunsWithoutConcreteRequestDownloadOrRealtimeAdapters()
    {
        var version = new StaticVersionService(Version("dev", "local", "macos", VersionBuildMode.Development));
        var request = NetworkEndpointPolicy.CheckActivation(
            version,
            settingsService: null,
            NetworkEndpointActivationKind.Request,
            "endpoint.dev.local",
            new VersionEnvironmentPolicyOptions(reportMissingSettingsService: false));
        var download = NetworkEndpointPolicy.CheckActivation(
            version,
            settingsService: null,
            NetworkEndpointActivationKind.Download,
            "endpoint.dev.local",
            new VersionEnvironmentPolicyOptions(reportMissingSettingsService: false));
        var realtime = NetworkEndpointPolicy.CheckActivation(
            version,
            settingsService: null,
            NetworkEndpointActivationKind.Realtime,
            "endpoint.dev.local",
            new VersionEnvironmentPolicyOptions(reportMissingSettingsService: false));
        var source = ReadRuntimeSource("NetworkEndpointPolicy.cs");

        TestAssert.True(request.Succeeded, "Request policy should not require INetworkRequestService.");
        TestAssert.True(download.Succeeded, "Download policy should not require IDownloadService.");
        TestAssert.True(realtime.Succeeded, "Realtime policy should not require IRealtimeConnectionService.");

        foreach (var forbidden in new[]
        {
            "HttpClient",
            "WebSocket",
            "TcpClient",
            "HttpRequest",
            "WebRequest",
            "Socket",
            "INetworkRequestService",
            "IDownloadService",
            "IRealtimeConnectionService",
            "GeekServer",
            "Protobuf"
        })
        {
            TestAssert.True(
                !source.Contains(forbidden, StringComparison.Ordinal),
                "Endpoint policy should stay transport-free: " + forbidden);
        }
    }

    private static void AssertNetworkPolicyDiagnostics(NetworkEndpointPolicyResult result)
    {
        TestAssert.True(result.Diagnostics.Count > 0, "Blocked endpoint policy should produce diagnostics.");
        foreach (var diagnostic in result.Diagnostics)
        {
            TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
            TestAssert.True(!diagnostic.BlocksBoot, "Endpoint policy diagnostics should not block Core boot.");
            TestAssert.Equal(FrameworkDiagnosticAudience.ReleaseManager, diagnostic.Audience);
            TestAssert.Equal(
                "compatibility_status|endpoint_id|environment_id|issue_code",
                string.Join("|", diagnostic.Context.Keys.OrderBy(key => key, StringComparer.Ordinal)));
            TestAssert.Equal(result.EndpointId, diagnostic.Context["endpoint_id"]);
            TestAssert.Equal(result.EnvironmentId, diagnostic.Context["environment_id"]);
            TestAssert.Equal(result.CompatibilityStatus.ToString(), diagnostic.Context["compatibility_status"]);
            TestAssert.True(result.IssueCodes.Contains(diagnostic.Context["issue_code"], StringComparer.Ordinal), "Diagnostic issue code should come from policy result.");
        }
    }

    private static FrameworkVersionInfo Version(
        string channel,
        string environment,
        string platform,
        VersionBuildMode buildMode)
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            "1.2.3-app",
            "build-20260707",
            "config-20260707",
            "resources-20260707",
            channel,
            environment,
            platform,
            buildMode,
            buildNumber: 47);
    }

    private static string ReadRuntimeSource(string fileName)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", fileName);
        TestAssert.True(File.Exists(path), "Expected runtime source to exist: " + fileName);
        return File.ReadAllText(path);
    }

    private sealed class StaticVersionService : IVersionService
    {
        public StaticVersionService(FrameworkVersionInfo current)
        {
            Current = current;
        }

        public string ServiceName => "GF-VERSION";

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

        public VersionCompatibilityResult CheckResourceManifest(VersionResourceManifestInfo manifestInfo)
        {
            return VersionResourceManifestCompatibility.Check(Current, manifestInfo);
        }

        public VersionCompatibilityResult CheckEndpoint(VersionEndpointProfile endpointProfile)
        {
            return VersionEndpointCompatibility.Check(Current, endpointProfile);
        }

        public VersionCompatibilityResult CheckEnvironment(
            string environmentId,
            VersionEnvironmentPolicyOptions? options = null)
        {
            return VersionEnvironmentPolicy.CheckEnvironmentAllowed(Current, environmentId, options);
        }

        public VersionEnvironmentResolutionResult ResolveActiveEnvironment(
            VersionEnvironmentPolicyOptions? options = null)
        {
            return VersionEnvironmentPolicy.Resolve(Current, settingsService: null, options);
        }
    }
}
