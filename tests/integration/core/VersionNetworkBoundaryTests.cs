using GameFrameworkAtGodot.Core;

internal static class VersionNetworkBoundaryTests
{
    public static void EndpointCompatibilityRunsWithoutNetworkAdapters()
    {
        var result = VersionEndpointCompatibility.Check(
            Version("dev", "local", "macos", VersionBuildMode.Development),
            new VersionEndpointProfile("endpoint.dev.local", "local", "dev", "macos"));

        TestAssert.True(result.Succeeded, "Endpoint compatibility should run without GF-NETWORK services.");
        TestAssert.Equal(0, result.Issues.Count);
    }

    public static void RejectedEndpointDiagnosticsExposeOnlySanitizedCompatibilityContext()
    {
        var endpoint = new VersionEndpointProfile(
            "endpoint.release.login",
            "/Users/example/.tokens/local",
            "release",
            "macos");
        var result = VersionEndpointCompatibility.Check(
            Version("release", "production", "macos", VersionBuildMode.Release),
            endpoint);
        var diagnostics = VersionEndpointCompatibility.CreateDiagnostics(endpoint, result);

        TestAssert.True(!result.Succeeded, "Unsafe endpoint compatibility context should be rejected.");
        TestAssert.True(diagnostics.Count > 0, "Rejected endpoint compatibility should produce diagnostics.");

        foreach (var diagnostic in diagnostics)
        {
            TestAssert.Equal("GF-VERSION", diagnostic.SystemId);
            TestAssert.Equal(FrameworkDiagnosticAudience.ReleaseManager, diagnostic.Audience);
            TestAssert.True(!diagnostic.BlocksBoot, "Endpoint compatibility cannot block Core boot without GF-NETWORK.");
            TestAssert.Equal(
                "endpoint_id|environment_id|issue_code|status",
                string.Join("|", diagnostic.Context.Keys.OrderBy(key => key, StringComparer.Ordinal)));
            TestAssert.Equal("endpoint.release.login", diagnostic.Context["endpoint_id"]);
            TestAssert.Equal("[redacted]", diagnostic.Context["environment_id"]);
            TestAssert.True(
                diagnostic.Context["status"] is nameof(VersionCompatibilityStatus.Incompatible),
                "Diagnostic status should be a stable enum name.");
            TestAssert.True(
                diagnostic.Context["issue_code"].StartsWith("gf.version.endpoint.", StringComparison.Ordinal),
                "Diagnostic issue code should stay in the GF-VERSION endpoint namespace.");

            foreach (var value in diagnostic.Context.Values)
            {
                AssertSanitized(value);
            }
        }
    }

    public static void EndpointDiagnosticsFallbackUnsafeIssueCodes()
    {
        var endpoint = new VersionEndpointProfile("endpoint.qa.login", "staging", "qa", "macos");
        var issue = new VersionCompatibilityIssue(
            "https://api.example.test/login?token=secret",
            VersionCompatibilitySeverity.Error,
            VersionBuildInfoSchema.EnvironmentField,
            "staging",
            "production",
            VersionCompatibilityImpact.BlocksEndpointActivation,
            "Unsafe external issue code should not leak into diagnostics.");
        var result = VersionCompatibilityResult.FromIssues([issue], "Endpoint compatibility failed.");
        var diagnostics = VersionEndpointCompatibility.CreateDiagnostics(endpoint, result);

        TestAssert.Equal(1, diagnostics.Count);
        TestAssert.Equal("gf.version.endpoint.compatibility_failed", diagnostics[0].Code);
        TestAssert.Equal("gf.version.endpoint.compatibility_failed", diagnostics[0].Context["issue_code"]);
        foreach (var value in diagnostics[0].Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("api.example", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("/Users/", StringComparison.Ordinal) &&
            !value.Contains("token", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("secret", StringComparison.OrdinalIgnoreCase),
            "Endpoint diagnostics should not expose raw URLs, local paths, tokens, or secrets.");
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
            "build-20260706",
            "config-20260706",
            "resources-20260706",
            channel,
            environment,
            platform,
            buildMode);
    }
}
