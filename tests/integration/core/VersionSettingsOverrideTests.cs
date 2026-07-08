using GameFrameworkAtGodot.Core;

internal static class VersionSettingsOverrideTests
{
    public static void SettingsOverrideAppliesThroughGfSettingsWithoutMetadataMutation()
    {
        var (path, current, original) = LoadCommittedBuildInfo();
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "staging");

        var result = VersionEnvironmentPolicy.Resolve(current, settings);
        var after = File.ReadAllText(path);

        TestAssert.Equal(original, after);
        TestAssert.Equal(VersionEnvironmentResolutionStatus.OverrideApplied, result.Status);
        TestAssert.True(result.Succeeded, "Allowed override should succeed.");
        TestAssert.Equal("staging", result.ActiveEnvironment);
        TestAssert.Equal(current.Environment, result.MetadataEnvironment);
        TestAssert.True(settings.TryGet<string>(VersionEnvironmentSettingsKeys.EnvironmentOverride, out var stored), "GF-SETTINGS override should remain readable.");
        TestAssert.Equal("staging", stored);
    }

    public static void RejectedOverrideKeepsMetadataEnvironmentAndReportsDiagnostics()
    {
        var current = Version("release", "production", VersionBuildMode.Release);
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "local");

        var result = VersionEnvironmentPolicy.Resolve(current, settings);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.OverrideRejected, result.Status);
        TestAssert.True(!result.Succeeded, "Rejected override should fail policy resolution.");
        TestAssert.Equal("production", result.ActiveEnvironment);
        TestAssert.Equal("production", result.MetadataEnvironment);
        TestAssert.Equal("local", result.RequestedEnvironment);
        var issue = result.Issues.Single();
        TestAssert.Equal("gf.version.environment.disallowed_for_channel", issue.Code);
        TestAssert.Equal("local", issue.ActualValue);

        var diagnostic = result.Diagnostics.Single();
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, diagnostic.Severity);
        TestAssert.Equal("GF-VERSION", diagnostic.SystemId);
        TestAssert.Equal("production", diagnostic.Context["active_environment"]);
        TestAssert.Equal("production", diagnostic.Context["metadata_environment"]);
        TestAssert.Equal("local", diagnostic.Context["requested_environment"]);
        TestAssert.Equal("local", diagnostic.Context["actual_value"]);
        TestAssert.True(!diagnostic.BlocksBoot, "Policy diagnostics should not directly block boot in Story 003.");
    }

    public static void InvalidSettingsOverrideValueIsRejectedAndRedacted()
    {
        var settings = new SettingsService();
        settings.Set(VersionEnvironmentSettingsKeys.EnvironmentOverride, "access_token");

        var result = VersionEnvironmentPolicy.Resolve(Version("dev", "local"), settings);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.InvalidOverride, result.Status);
        TestAssert.True(!result.Succeeded, "Unsupported override should fail policy resolution.");
        TestAssert.Equal("local", result.ActiveEnvironment);
        TestAssert.Equal("[redacted]", result.RequestedEnvironment);
        var issue = result.Issues.Single();
        TestAssert.Equal("gf.version.environment.unsupported", issue.Code);
        TestAssert.Equal("[redacted]", issue.ActualValue);
        var diagnostic = result.Diagnostics.Single();
        TestAssert.Equal("[redacted]", diagnostic.Context["requested_environment"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["actual_value"]);
    }

    public static void MissingSettingsServiceKeepsMetadataEnvironment()
    {
        var result = VersionEnvironmentPolicy.Resolve(Version("dev", "local"), settingsService: null);

        TestAssert.Equal(VersionEnvironmentResolutionStatus.SettingsUnavailable, result.Status);
        TestAssert.True(result.Succeeded, "Missing settings service should be a warning boundary.");
        TestAssert.Equal("local", result.ActiveEnvironment);
        TestAssert.Equal("local", result.MetadataEnvironment);
        TestAssert.Equal("gf.version.environment.settings_unavailable", result.Issues.Single().Code);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, result.Diagnostics.Single().Severity);
    }

    private static (string Path, FrameworkVersionInfo Current, string Original) LoadCommittedBuildInfo()
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "addons", "game_framework", "generated", "version", "build-info.json");
        TestAssert.True(File.Exists(path), "Committed build-info.json should exist.");

        var original = File.ReadAllText(path);
        var load = new VersionBuildInfoMetadataLoader()
            .LoadJson(original, new VersionBuildInfoLoadOptions(VersionBuildInfoSchema.DefaultResourcePath));

        TestAssert.True(load.Succeeded, "Committed build-info.json should remain loadable before override tests.");
        TestAssert.True(load.VersionInfo is not null, "Loaded build-info should include version identity.");
        return (path, load.VersionInfo!, original);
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
}
