using GameFrameworkAtGodot.Core;

internal static class NetworkSettingsPolicyHandoffTests
{
    public static void SettingsEnvironmentPreferenceAppliesWithoutMutatingBuildMetadata()
    {
        var current = Version("dev", "local", VersionBuildMode.Development);
        var version = new StaticVersionService(current);
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "staging");

        var result = NetworkEndpointPolicy.CheckActivation(
            version,
            settings,
            NetworkEndpointActivationKind.Request,
            "endpoint.dev.staging");

        TestAssert.Equal(NetworkEndpointPolicyStatus.Allowed, result.Status);
        TestAssert.True(result.Succeeded, "Allowed settings preference should select the effective network environment.");
        TestAssert.Equal("staging", result.EnvironmentId);
        TestAssert.Equal("local", current.Environment);
        TestAssert.Equal("local", version.Current.Environment);
        TestAssert.True(settings.TryGet<string>(VersionEnvironmentSettingsKeys.EnvironmentOverride, out var stored), "Settings override should remain a mutable preference.");
        TestAssert.Equal("staging", stored);
    }

    public static void RejectedSettingsEnvironmentPreferenceBlocksEndpointActivation()
    {
        var current = Version("release", "production", VersionBuildMode.Release);
        var version = new StaticVersionService(current);
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "local");

        var result = NetworkEndpointPolicy.CheckActivation(
            version,
            settings,
            NetworkEndpointActivationKind.Download,
            "endpoint.release.local");

        TestAssert.Equal(NetworkEndpointPolicyStatus.EnvironmentPolicyRejected, result.Status);
        TestAssert.True(!result.Succeeded, "Rejected settings preference must block endpoint activation before download transport starts.");
        TestAssert.Equal("production", result.EnvironmentId);
        TestAssert.Equal("production", current.Environment);
        TestAssert.Equal("gf.version.environment.disallowed_for_channel", result.IssueCodes.Single());
        AssertDiagnosticsSanitized(result);
    }

    public static void MissingSettingsServiceKeepsMetadataEnvironmentAndWarnsOnly()
    {
        var current = Version("dev", "local", VersionBuildMode.Development);
        var result = NetworkEndpointPolicy.CheckActivation(
            new StaticVersionService(current),
            settingsService: null,
            NetworkEndpointActivationKind.Realtime,
            "endpoint.dev.local");

        TestAssert.Equal(NetworkEndpointPolicyStatus.Allowed, result.Status);
        TestAssert.True(result.Succeeded, "Missing GF-SETTINGS should keep immutable metadata environment.");
        TestAssert.Equal("local", result.EnvironmentId);
        TestAssert.Equal("gf.version.environment.settings_unavailable", result.IssueCodes.Single());
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, result.Diagnostics.Single().Severity);
        AssertDiagnosticsSanitized(result);
    }

    public static void UnsafeSettingsPreferenceIsRedactedFromNetworkPolicyDiagnostics()
    {
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "access_token");

        var result = NetworkEndpointPolicy.CheckActivation(
            new StaticVersionService(Version("dev", "local", VersionBuildMode.Development)),
            settings,
            NetworkEndpointActivationKind.Request,
            "endpoint.dev.local");

        TestAssert.Equal(NetworkEndpointPolicyStatus.EnvironmentPolicyRejected, result.Status);
        TestAssert.True(!result.Succeeded, "Unsafe settings preference should be rejected by GF-VERSION policy.");
        TestAssert.Equal("local", result.EnvironmentId);
        TestAssert.Equal("gf.version.environment.unsupported", result.IssueCodes.Single());
        AssertDiagnosticsSanitized(result);
    }

    public static void NetworkEndpointPolicyDoesNotRewriteCommittedBuildInfo()
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "addons", "game_framework", "generated", "version", "build-info.json");
        TestAssert.True(File.Exists(path), "Committed build-info should exist for immutability evidence.");
        var before = File.ReadAllText(path);
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "staging");

        var result = NetworkEndpointPolicy.CheckActivation(
            new StaticVersionService(Version("dev", "local", VersionBuildMode.Development)),
            settings,
            NetworkEndpointActivationKind.Request,
            "endpoint.dev.staging");
        var after = File.ReadAllText(path);

        TestAssert.True(result.Succeeded, "Network policy should evaluate settings preference without touching build metadata files.");
        TestAssert.Equal(before, after);
    }

    private static void AssertDiagnosticsSanitized(NetworkEndpointPolicyResult result)
    {
        TestAssert.True(result.Diagnostics.Count > 0, "Policy outcome should include handoff diagnostics.");
        foreach (var diagnostic in result.Diagnostics)
        {
            TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
            TestAssert.Equal(
                "compatibility_status|endpoint_id|environment_id|issue_code",
                string.Join("|", diagnostic.Context.Keys.OrderBy(key => key, StringComparer.Ordinal)));

            foreach (var value in diagnostic.Context.Values)
            {
                TestAssert.True(
                    !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("token", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("secret", StringComparison.OrdinalIgnoreCase) &&
                    !value.Contains("/Users/", StringComparison.Ordinal),
                    "Network endpoint policy diagnostics should stay sanitized.");
            }
        }
    }

    private static FrameworkVersionInfo Version(
        string channel,
        string environment,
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
            "macos",
            buildMode,
            buildNumber: 47);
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
