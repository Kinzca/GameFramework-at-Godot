using GameFrameworkAtGodot.Core;

internal static class VersionEndpointCompatibilityTests
{
    public static void AllowedEndpointProfilesPassForApprovedChannelEnvironmentPairs()
    {
        foreach (var (channel, environment, buildMode) in new[]
        {
            ("dev", "local", VersionBuildMode.Development),
            ("qa", "staging", VersionBuildMode.Qa),
            ("release", "production", VersionBuildMode.Release)
        })
        {
            var current = Version(channel, environment, "macos", buildMode);
            var endpoint = new VersionEndpointProfile(
                $"endpoint.{channel}.{environment}",
                environment,
                channel,
                "macos",
                minimumAppVersion: "1.2.0",
                buildId: current.BuildId,
                configBuildId: current.ConfigBuildId,
                minimumBuildNumber: 40);

            var result = VersionEndpointCompatibility.Check(current, endpoint);

            TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.Status);
            TestAssert.True(result.Succeeded, $"{channel}/{environment} endpoint should be allowed.");
            TestAssert.Equal(0, result.Issues.Count);
        }
    }

    public static void ReleaseLocalEndpointIsRejectedByPolicy()
    {
        var result = VersionEndpointCompatibility.Check(
            Version("release", "production", "macos", VersionBuildMode.Release),
            new VersionEndpointProfile("endpoint.release.local", "local", "release", "macos"));

        AssertSingleIssue(
            result,
            "gf.version.endpoint.environment_disallowed_for_channel",
            VersionBuildInfoSchema.EnvironmentField,
            "local");
    }

    public static void UnknownEndpointEnvironmentIsRejectedDeterministically()
    {
        var result = VersionEndpointCompatibility.Check(
            Version("qa", "staging", "macos", VersionBuildMode.Qa),
            new VersionEndpointProfile("endpoint.qa.mars", "mars", "qa", "macos"));

        AssertSingleIssue(
            result,
            "gf.version.endpoint.environment_unsupported",
            VersionBuildInfoSchema.EnvironmentField,
            "mars");
    }

    public static void EndpointMismatchesProduceStableBlockingIssues()
    {
        var result = VersionEndpointCompatibility.Check(
            Version("qa", "staging", "macos", VersionBuildMode.Qa, appVersion: "1.2.3-app", buildNumber: 42),
            new VersionEndpointProfile(
                "endpoint.qa.mismatched",
                "staging",
                "release",
                "windows",
                minimumAppVersion: "2.0.0",
                buildId: "build-other",
                configBuildId: "config-other",
                minimumBuildNumber: 100));

        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.True(!result.Succeeded, "Mismatched endpoint profile should block endpoint activation.");
        TestAssert.Equal(
            string.Join(
                "|",
                new[]
                {
                    "gf.version.endpoint.channel_mismatch",
                    "gf.version.endpoint.platform_mismatch",
                    "gf.version.endpoint.minimum_app_too_high",
                    "gf.version.endpoint.build_id_mismatch",
                    "gf.version.endpoint.config_build_mismatch",
                    "gf.version.endpoint.minimum_build_number_too_high"
                }),
            string.Join("|", result.Issues.Select(issue => issue.Code)));

        foreach (var issue in result.Issues)
        {
            TestAssert.Equal(VersionCompatibilitySeverity.Error, issue.Severity);
            TestAssert.Equal(VersionCompatibilityImpact.BlocksEndpointActivation, issue.Impact);
        }
    }

    public static void OptionalEndpointPlatformAndBuildConstraintsMayBeAbsent()
    {
        var result = VersionEndpointCompatibility.Check(
            Version("dev", "local", "macos", VersionBuildMode.Development),
            new VersionEndpointProfile("endpoint.dev.local", "local", "dev"));

        TestAssert.True(result.Succeeded, "Endpoint profile should not require optional platform or build constraints.");
        TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.Status);
    }

    public static void EndpointProfilesRejectRawEndpointIdentifiers()
    {
        foreach (var endpointId in new[]
        {
            "api.example.com",
            "api.example.com/v1/login",
            "backend/prod/login",
            "https://api.example.test/login?token=secret",
            "endpoint.qa.login?token=secret",
            "Endpoint.Qa.Login"
        })
        {
            TestAssert.Throws<ArgumentException>(() => new VersionEndpointProfile(endpointId, "qa", "internal", "macos"));
        }
    }

    public static void EndpointCompatibilitySourceAvoidsNetworkTransportScope()
    {
        var source = ReadRuntimeSource("VersionEndpointCompatibility.cs");

        foreach (var forbidden in new[]
        {
            "System.Net",
            "HttpClient",
            "WebSocket",
            "TcpClient",
            "HttpRequest",
            "WebRequest",
            "Socket",
            "INetworkRequestService",
            "IDownloadService",
            "IRealtime",
            "GeekServer",
            "Protobuf"
        })
        {
            TestAssert.True(
                !source.Contains(forbidden, StringComparison.Ordinal),
                "Endpoint compatibility should not implement concrete network behavior: " + forbidden);
        }
    }

    private static void AssertSingleIssue(
        VersionCompatibilityResult result,
        string code,
        string fieldName,
        string? actualValue)
    {
        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.True(!result.Succeeded, "Expected endpoint compatibility check to fail.");
        var issue = result.Issues.Single();
        TestAssert.Equal(code, issue.Code);
        TestAssert.Equal(fieldName, issue.FieldName);
        TestAssert.Equal(actualValue, issue.ActualValue);
        TestAssert.Equal(VersionCompatibilityImpact.BlocksEndpointActivation, issue.Impact);
    }

    private static FrameworkVersionInfo Version(
        string channel,
        string environment,
        string platform,
        VersionBuildMode buildMode,
        string appVersion = "1.2.3-app",
        int? buildNumber = 42)
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            appVersion,
            "build-20260706",
            "config-20260706",
            "resources-20260706",
            channel,
            environment,
            platform,
            buildMode,
            buildNumber);
    }

    private static string ReadRuntimeSource(string fileName)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", fileName);
        TestAssert.True(File.Exists(path), "Expected runtime source to exist: " + fileName);
        return File.ReadAllText(path);
    }
}
