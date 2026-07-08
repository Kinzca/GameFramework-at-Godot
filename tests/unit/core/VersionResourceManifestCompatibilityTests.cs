using GameFrameworkAtGodot.Core;

internal static class VersionResourceManifestCompatibilityTests
{
    public static void CompatibleBaselineManifestPassesWithoutIssues()
    {
        var result = VersionResourceManifestCompatibility.Check(Current(), MatchingManifest());

        TestAssert.Equal(VersionCompatibilityStatus.Compatible, result.Status);
        TestAssert.True(result.Succeeded, "Matching baseline resource manifest should be compatible.");
        TestAssert.Equal(0, result.Issues.Count);
        TestAssert.True(
            VersionResourceManifestCompatibility.SupportedManifestFormatVersions.Contains(
                VersionResourceManifestCompatibility.CurrentManifestFormatVersion),
            "Supported manifest format list should include the current format.");
    }

    public static void MismatchedManifestFieldsProduceDeterministicBlockingIssues()
    {
        var result = VersionResourceManifestCompatibility.Check(
            Current(),
            new VersionResourceManifestInfo(
                VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
                "2.0.0-app",
                "resources-other",
                "build-other",
                "config-other",
                "release",
                "windows"));

        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.True(!result.Succeeded, "Mismatched resource manifest should block activation.");
        TestAssert.Equal(
            string.Join(
                "|",
                new[]
                {
                    "gf.version.resource_manifest.app_version_mismatch",
                    "gf.version.resource_manifest.platform_mismatch",
                    "gf.version.resource_manifest.channel_mismatch",
                    "gf.version.resource_manifest.config_build_mismatch",
                    "gf.version.resource_manifest.resource_version_mismatch",
                    "gf.version.resource_manifest.build_id_mismatch"
                }),
            string.Join("|", result.Issues.Select(issue => issue.Code)));

        foreach (var issue in result.Issues)
        {
            TestAssert.Equal(VersionCompatibilitySeverity.Error, issue.Severity);
            TestAssert.Equal(VersionCompatibilityImpact.BlocksResourceActivation, issue.Impact);
        }
    }

    public static void MinimumAppVersionAboveCurrentIsRejected()
    {
        var compatible = VersionResourceManifestCompatibility.Check(
            Current(appVersion: "1.2.3-app"),
            MatchingManifest(minimumAppVersion: "1.2.0"));
        var incompatible = VersionResourceManifestCompatibility.Check(
            Current(appVersion: "1.2.3-app"),
            MatchingManifest(appVersion: "1.2.3-app", minimumAppVersion: "1.2.4"));

        TestAssert.True(compatible.Succeeded, "Older minimum app version should be accepted.");
        AssertSingleIssue(
            incompatible,
            "gf.version.resource_manifest.minimum_app_too_high",
            "minimum_app_version",
            "1.2.4");
    }

    public static void UnsupportedManifestFormatIsRejected()
    {
        var result = VersionResourceManifestCompatibility.Check(
            Current(),
            MatchingManifest(manifestFormatVersion: "manifest-v99"));

        AssertSingleIssue(
            result,
            "gf.version.resource_manifest.format_unsupported",
            VersionBuildInfoSchema.SchemaVersionField,
            "manifest-v99");
    }

    public static void MissingMandatoryManifestFieldsAreRejectedByPlainModel()
    {
        TestAssert.Throws<ArgumentException>(() => new VersionResourceManifestInfo(
            "",
            "1.2.3-app",
            "resources-20260706",
            "build-20260706",
            "config-20260706",
            "internal",
            "macos"));
        TestAssert.Throws<ArgumentException>(() => new VersionResourceManifestInfo(
            VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
            " ",
            "resources-20260706",
            "build-20260706",
            "config-20260706",
            "internal",
            "macos"));
        TestAssert.Throws<ArgumentException>(() => new VersionResourceManifestInfo(
            VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
            "1.2.3-app",
            "resources-20260706",
            "build-20260706",
            "config-20260706",
            "internal",
            ""));
    }

    public static void ManifestCompatibilitySourceAvoidsNetworkLoadingAndPatchActivation()
    {
        var source = ReadRuntimeSource("VersionResourceManifestCompatibility.cs");

        foreach (var forbidden in new[]
        {
            "System.Net",
            "HttpClient",
            "ResourceLoader",
            "IResourceService",
            "ActivatePatch",
            "Download",
            "FileAccess",
            "DirAccess",
            "ProjectSettings",
            "PackedScene",
            "Node"
        })
        {
            TestAssert.True(
                !source.Contains(forbidden, StringComparison.Ordinal),
                "Resource manifest compatibility should not implement resource loading, network, or patch activation behavior: " + forbidden);
        }
    }

    private static void AssertSingleIssue(
        VersionCompatibilityResult result,
        string code,
        string fieldName,
        string? actualValue)
    {
        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.True(!result.Succeeded, "Expected resource manifest compatibility check to fail.");
        var issue = result.Issues.Single();
        TestAssert.Equal(code, issue.Code);
        TestAssert.Equal(fieldName, issue.FieldName);
        TestAssert.Equal(actualValue, issue.ActualValue);
        TestAssert.Equal(VersionCompatibilityImpact.BlocksResourceActivation, issue.Impact);
    }

    private static FrameworkVersionInfo Current(string appVersion = "1.2.3-app")
    {
        return new FrameworkVersionInfo(
            "4.0.0-framework",
            appVersion,
            "build-20260706",
            "config-20260706",
            "resources-20260706",
            "internal",
            "qa",
            "macos",
            VersionBuildMode.Qa);
    }

    private static VersionResourceManifestInfo MatchingManifest(
        string manifestFormatVersion = VersionResourceManifestCompatibility.CurrentManifestFormatVersion,
        string appVersion = "1.2.3-app",
        string resourceManifestVersion = "resources-20260706",
        string buildId = "build-20260706",
        string configBuildId = "config-20260706",
        string channel = "internal",
        string platform = "macos",
        string? minimumAppVersion = null)
    {
        return new VersionResourceManifestInfo(
            manifestFormatVersion,
            appVersion,
            resourceManifestVersion,
            buildId,
            configBuildId,
            channel,
            platform,
            minimumAppVersion);
    }

    private static string ReadRuntimeSource(string fileName)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", fileName);
        TestAssert.True(File.Exists(path), "Expected runtime source to exist: " + fileName);
        return File.ReadAllText(path);
    }
}
