using GameFrameworkAtGodot.Core;

internal static class VersionEnvironmentPolicyTests
{
    public static void ChannelMatrixAllowsAndRejectsExpectedEnvironments()
    {
        AssertAllowed("dev", "local");
        AssertAllowed("dev", "dev");
        AssertAllowed("dev", "staging");
        AssertRejected("dev", "production");

        AssertAllowed("internal", "local");
        AssertAllowed("internal", "internal");
        AssertAllowed("internal", "staging");
        AssertRejected("internal", "production");

        AssertAllowed("qa", "qa");
        AssertAllowed("qa", "staging");
        AssertAllowed("qa", "production");
        AssertRejected("qa", "local");

        AssertAllowed("release", "production", VersionBuildMode.Release);
        AssertRejected("release", "staging", VersionBuildMode.Release);

        var safeReleaseOptions = new VersionEnvironmentPolicyOptions(allowReleaseStagingOverride: true);
        AssertAllowed("release", "staging", VersionBuildMode.Release, safeReleaseOptions);
        AssertRejected("release", "local", VersionBuildMode.Release, safeReleaseOptions);
    }

    public static void UnsupportedChannelAndEnvironmentProduceStableIssues()
    {
        var unsupportedChannel = VersionEnvironmentPolicy.CheckEnvironmentAllowed(
            Version("public", "production", VersionBuildMode.Release),
            "production");
        var unsafeEnvironment = VersionEnvironmentPolicy.CheckEnvironmentAllowed(
            Version("dev", "local"),
            "/Users/example/.tokens/prod");

        AssertIssue(
            unsupportedChannel,
            "gf.version.channel.unsupported",
            VersionBuildInfoSchema.ChannelField,
            "public");
        AssertIssue(
            unsafeEnvironment,
            "gf.version.environment.unsupported",
            VersionBuildInfoSchema.EnvironmentField,
            "[redacted]");
    }

    public static void SettingsOverrideAppliesWhenAllowed()
    {
        var settings = Settings("staging");
        var result = VersionEnvironmentPolicy.Resolve(Version("dev", "local"), settings);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.OverrideApplied, result.Status);
        TestAssert.True(result.Succeeded, "Allowed settings override should succeed.");
        TestAssert.True(result.OverrideApplied, "Allowed settings override should be marked as applied.");
        TestAssert.Equal("staging", result.ActiveEnvironment);
        TestAssert.Equal("local", result.MetadataEnvironment);
        TestAssert.Equal("staging", result.RequestedEnvironment);
        TestAssert.Equal(0, result.Issues.Count);
        TestAssert.Equal("gf.version.environment.override_applied", result.Diagnostics.Single().Code);
        TestAssert.True(settings.TryGet<string>(VersionEnvironmentSettingsKeys.EnvironmentOverride, out var stored), "Override should remain in GF-SETTINGS.");
        TestAssert.Equal("staging", stored);
    }

    public static void ReleaseOverrideRequiresExplicitSafePolicy()
    {
        var rejected = VersionEnvironmentPolicy.Resolve(
            Version("release", "production", VersionBuildMode.Release),
            Settings("staging"));
        var allowed = VersionEnvironmentPolicy.Resolve(
            Version("release", "production", VersionBuildMode.Release),
            Settings("staging"),
            new VersionEnvironmentPolicyOptions(allowReleaseStagingOverride: true));

        TestAssert.Equal(VersionEnvironmentResolutionStatus.OverrideRejected, rejected.Status);
        TestAssert.True(!rejected.Succeeded, "Release staging override should be rejected by default.");
        TestAssert.Equal("production", rejected.ActiveEnvironment);
        AssertIssue(
            rejected.PolicyResult,
            "gf.version.environment.disallowed_for_channel",
            VersionBuildInfoSchema.EnvironmentField,
            "staging");

        TestAssert.Equal(VersionEnvironmentResolutionStatus.OverrideApplied, allowed.Status);
        TestAssert.True(allowed.Succeeded, "Explicit safe release policy should allow staging.");
        TestAssert.Equal("staging", allowed.ActiveEnvironment);
    }

    public static void MissingSettingsServiceFallsBackWithDiagnostic()
    {
        var result = VersionEnvironmentPolicy.Resolve(Version("dev", "local"), settingsService: null);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.SettingsUnavailable, result.Status);
        TestAssert.True(result.Succeeded, "Missing GF-SETTINGS should warn but keep metadata usable.");
        TestAssert.Equal("local", result.ActiveEnvironment);
        AssertIssue(
            result.PolicyResult,
            "gf.version.environment.settings_unavailable",
            VersionEnvironmentSettingsKeys.EnvironmentOverride,
            null);
        var diagnostic = result.Diagnostics.Single();
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.Equal("GF-VERSION", diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing settings service should not block Core boot.");
    }

    public static void UnsafeCustomSettingsKeyIsRedactedFromIssuesAndDiagnostics()
    {
        var options = new VersionEnvironmentPolicyOptions("/Users/example/.tokens/environment.override");
        var result = VersionEnvironmentPolicy.Resolve(Version("dev", "local"), settingsService: null, options);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.SettingsUnavailable, result.Status);
        TestAssert.Equal("[redacted]", result.Issues.Single().FieldName);
        var diagnostic = result.Diagnostics.Single();
        TestAssert.Equal("[redacted]", diagnostic.Context["settings_key"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["field_name"]);
    }

    public static void MetadataEnvironmentPolicyFailureIsDiagnosed()
    {
        var result = VersionEnvironmentPolicy.Resolve(
            Version("release", "local", VersionBuildMode.Release),
            settingsService: null);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.MetadataEnvironment, result.Status);
        TestAssert.True(!result.Succeeded, "Invalid metadata environment should fail policy resolution.");
        TestAssert.Equal("local", result.ActiveEnvironment);
        AssertIssue(
            result.PolicyResult,
            "gf.version.environment.disallowed_for_channel",
            VersionBuildInfoSchema.EnvironmentField,
            "local");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, result.Diagnostics.Single().Severity);
    }

    private static void AssertAllowed(
        string channel,
        string environment,
        VersionBuildMode buildMode = VersionBuildMode.Development,
        VersionEnvironmentPolicyOptions? options = null)
    {
        var result = VersionEnvironmentPolicy.CheckEnvironmentAllowed(Version(channel, environment, buildMode), environment, options);
        TestAssert.True(result.Succeeded, $"{channel}/{environment} should be allowed.");
        TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.Status);
    }

    private static void AssertRejected(
        string channel,
        string environment,
        VersionBuildMode buildMode = VersionBuildMode.Development,
        VersionEnvironmentPolicyOptions? options = null)
    {
        var result = VersionEnvironmentPolicy.CheckEnvironmentAllowed(Version(channel, environment, buildMode), environment, options);
        TestAssert.True(!result.Succeeded, $"{channel}/{environment} should be rejected.");
        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.Equal("gf.version.environment.disallowed_for_channel", result.Issues.Single().Code);
    }

    private static void AssertIssue(
        VersionCompatibilityResult result,
        string code,
        string fieldName,
        string? actualValue)
    {
        TestAssert.True(!result.Succeeded || result.Status == VersionCompatibilityStatus.CompatibleWithWarnings, "Issue assertion expects a warning or failure.");
        var issue = result.Issues.Single();
        TestAssert.Equal(code, issue.Code);
        TestAssert.Equal(fieldName, issue.FieldName);
        TestAssert.Equal(actualValue, issue.ActualValue);
    }

    private static FrameworkVersionInfo Version(
        string channel,
        string environment,
        VersionBuildMode buildMode = VersionBuildMode.Development)
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            "1.0.0-app",
            "build-20260706",
            "config-20260706",
            "resources-20260706",
            channel,
            environment,
            "editor",
            buildMode);
    }

    private static SettingsService Settings(string environment)
    {
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, environment);
        return settings;
    }
}
