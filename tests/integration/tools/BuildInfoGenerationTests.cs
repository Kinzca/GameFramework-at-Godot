using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildInfoGenerationTests
{
    public static void ValidProfileGeneratesVersionBuildInfoArtifact()
    {
        using var temp = new TempProject();
        var result = new BuildInfoGenerator().Generate(DevelopmentProfile(), DevelopmentOptions(temp.Root));

        TestAssert.Equal(BuildInfoGenerationStatus.Generated, result.Status);
        TestAssert.True(result.Changed, "First generation should write metadata.");
        TestAssert.Equal(BuildInfoGenerationOptions.DefaultOutputPath, result.OutputPath);
        TestAssert.Equal(0, result.Issues.Count);
        TestAssert.True(File.Exists(OutputPath(temp.Root)), "Generated build-info.json should exist.");

        using var document = JsonDocument.Parse(File.ReadAllText(OutputPath(temp.Root)));
        var root = document.RootElement;
        TestAssert.Equal(1, root.GetProperty("schema_version").GetInt32());
        TestAssert.Equal("0.2.0-framework", root.GetProperty("framework_version").GetString());
        TestAssert.Equal("1.2.3", root.GetProperty("app_version").GetString());
        TestAssert.Equal("local-dev-20260706", root.GetProperty("build_id").GetString());
        TestAssert.Equal(20260706, root.GetProperty("build_number").GetInt32());
        TestAssert.Equal("config-20260706", root.GetProperty("config_build_id").GetString());
        TestAssert.Equal("res-20260706", root.GetProperty("resource_manifest_version").GetString());
        TestAssert.Equal("dev", root.GetProperty("channel").GetString());
        TestAssert.Equal("local", root.GetProperty("environment").GetString());
        TestAssert.Equal("editor", root.GetProperty("platform").GetString());
        TestAssert.Equal("development", root.GetProperty("build_mode").GetString());
        TestAssert.True(root.GetProperty("is_placeholder").GetBoolean(), "Development metadata should remain placeholder.");
        TestAssert.True(!root.GetProperty("release_authoritative").GetBoolean(), "Development metadata should not be authoritative.");
    }

    public static void RepeatedGenerationReportsUnchangedForIdenticalMetadata()
    {
        using var temp = new TempProject();
        var generator = new BuildInfoGenerator();
        var profile = DevelopmentProfile();
        var options = DevelopmentOptions(temp.Root);

        var first = generator.Generate(profile, options);
        var firstText = File.ReadAllText(OutputPath(temp.Root));
        var second = generator.Generate(profile, options);
        var secondText = File.ReadAllText(OutputPath(temp.Root));

        TestAssert.Equal(BuildInfoGenerationStatus.Generated, first.Status);
        TestAssert.Equal(BuildInfoGenerationStatus.Unchanged, second.Status);
        TestAssert.True(!second.Changed, "Second identical generation should not rewrite metadata.");
        TestAssert.Equal(firstText, secondText);
        TestAssert.Equal(firstText, second.Json);
    }

    public static void InvalidProfileAndUnsafeMetadataDoNotWriteBuildInfo()
    {
        using var temp = new TempProject();
        var invalidProfile = DevelopmentProfile(buildNumber: "/Users/example/signing/export.p12");
        var invalid = new BuildInfoGenerator().Generate(invalidProfile, DevelopmentOptions(temp.Root));

        TestAssert.Equal(BuildInfoGenerationStatus.InvalidProfile, invalid.Status);
        TestAssert.True(!File.Exists(OutputPath(temp.Root)), "Invalid profile must not write build-info.json.");
        TestAssert.True(invalid.Issues.Any(issue => issue.Code == "gf.build.profile.unsafe_value"), "Invalid profile should surface existing profile diagnostics.");
        TestAssert.True(
            invalid.Issues.SelectMany(issue => issue.Context.Values).Contains(BuildProfileValidator.Redacted),
            "Unsafe profile values should be redacted.");

        var unsafeMetadata = new BuildInfoGenerator().Generate(
            DevelopmentProfile(),
            DevelopmentOptions(temp.Root, withUnsafeConfigBuildId: true));

        TestAssert.Equal(BuildInfoGenerationStatus.InvalidProfile, unsafeMetadata.Status);
        TestAssert.True(!File.Exists(OutputPath(temp.Root)), "Unsafe generated metadata input must not write build-info.json.");
        TestAssert.True(unsafeMetadata.Issues.Any(issue => issue.Code == "gf.build.build_info.unsafe_metadata"), "Unsafe metadata should have a stable code.");
    }

    public static void WarningProfileUnsupportedByGfVersionSchemaDoesNotWriteBuildInfo()
    {
        using var temp = new TempProject();
        var profile = DevelopmentProfile(targetPlatform: "console_x");
        var profileReport = new BuildProfileValidator().Validate(profile);

        var result = new BuildInfoGenerator().Generate(profile, DevelopmentOptions(temp.Root));

        TestAssert.Equal(BuildProfileValidationStatus.Warning, profileReport.Status);
        TestAssert.True(profileReport.CanContinue, "Story 001 keeps unknown future platforms as profile warnings.");
        TestAssert.Equal(BuildInfoGenerationStatus.InvalidProfile, result.Status);
        TestAssert.True(!File.Exists(OutputPath(temp.Root)), "GF-BUILD must not write metadata that GF-VERSION cannot load.");
        TestAssert.True(
            result.Issues.Any(issue => issue.Code == "gf.build.build_info.unsupported_version_schema_value" && issue.Field == "platform"),
            "Unsupported GF-VERSION schema values should block build-info generation.");
    }

    public static void UnsafeOutputPathsAreRejectedBeforeWrite()
    {
        using var temp = new TempProject();
        foreach (var outputPath in new[]
        {
            "../escape/build-info.json",
            "/tmp/build-info.json",
            "addons/game_framework/generated/version/../../../../escape.json"
        })
        {
            var result = new BuildInfoGenerator().Generate(
                DevelopmentProfile(),
                new BuildInfoGenerationOptions
                {
                    RepositoryRoot = temp.Root,
                    OutputPath = outputPath,
                    FrameworkVersion = "0.2.0-framework",
                    ConfigBuildId = "config-20260706"
                });

            TestAssert.Equal(BuildInfoGenerationStatus.UnsafeOutputPath, result.Status);
            TestAssert.True(!result.Changed, "Unsafe output paths should not write.");
            TestAssert.True(result.Issues.Any(issue => issue.Code == "gf.build.build_info.unsafe_output_path"), "Unsafe path should have a stable code.");
        }
    }

    public static void WriteFailureReturnsSanitizedDiagnostic()
    {
        using var temp = new TempProject();
        var directoryAsFile = Path.Combine(temp.Root, "addons", "game_framework", "generated", "version", "build-info.json");
        Directory.CreateDirectory(directoryAsFile);

        var result = new BuildInfoGenerator().Generate(DevelopmentProfile(), DevelopmentOptions(temp.Root));

        TestAssert.Equal(BuildInfoGenerationStatus.WriteFailed, result.Status);
        TestAssert.True(!result.Changed, "Write failure should not claim a changed artifact.");
        TestAssert.True(result.Issues.Any(issue => issue.Code == "gf.build.build_info.write_failed"), "Write failure should have a stable code.");
        var issueText = string.Join("|", result.Issues.SelectMany(issue =>
            new[] { issue.Message, issue.Action }.Concat(issue.Context.Values)));
        TestAssert.True(!issueText.Contains(temp.Root, StringComparison.Ordinal), "Write diagnostics must not expose local temp roots.");
        TestAssert.True(!issueText.Contains("/Users/", StringComparison.Ordinal), "Write diagnostics must not expose user-home paths.");
    }

    public static void ReleaseAuthoritativeMetadataRequiresExplicitOption()
    {
        using var temp = new TempProject();
        var generator = new BuildInfoGenerator();
        var releaseProfile = ReleaseProfile();

        var nonAuthoritative = generator.Generate(
            releaseProfile,
            ReleaseOptions(temp.Root, allowReleaseAuthoritative: false));
        using var nonAuthoritativeJson = JsonDocument.Parse(nonAuthoritative.Json);

        TestAssert.Equal(BuildInfoGenerationStatus.Generated, nonAuthoritative.Status);
        TestAssert.True(nonAuthoritativeJson.RootElement.GetProperty("is_placeholder").GetBoolean(), "Release profile should remain placeholder until explicitly allowed.");
        TestAssert.True(!nonAuthoritativeJson.RootElement.GetProperty("release_authoritative").GetBoolean(), "Release profile should not become authoritative by default.");

        var authoritative = generator.Generate(
            releaseProfile,
            ReleaseOptions(temp.Root, allowReleaseAuthoritative: true));
        using var authoritativeJson = JsonDocument.Parse(authoritative.Json);

        TestAssert.Equal(BuildInfoGenerationStatus.Generated, authoritative.Status);
        TestAssert.True(!authoritativeJson.RootElement.GetProperty("is_placeholder").GetBoolean(), "Allowed release metadata should not be placeholder.");
        TestAssert.True(authoritativeJson.RootElement.GetProperty("release_authoritative").GetBoolean(), "Allowed release metadata should be authoritative.");
    }

    public static void BuildInfoGeneratorStaysToolingOnlyAndSchemaNamed()
    {
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Services", "BuildInfoGenerator.cs"));

        foreach (var forbidden in new[]
        {
            "GameFrameworkAtGodot.Core",
            "GameFramework.Runtime.Core",
            "Godot",
            "FairyGUI",
            "SoundManager",
            "PhantomCamera",
            "ISettingsService",
            "SettingsService"
        })
        {
            TestAssert.True(!source.Contains(forbidden, StringComparison.Ordinal), "GF-BUILD generator should remain tooling-only: " + forbidden);
        }

        foreach (var fieldName in new[]
        {
            "\"schema_version\"",
            "\"framework_version\"",
            "\"app_version\"",
            "\"build_id\"",
            "\"build_number\"",
            "\"config_build_id\"",
            "\"resource_manifest_version\"",
            "\"channel\"",
            "\"environment\"",
            "\"platform\"",
            "\"build_mode\"",
            "\"is_placeholder\"",
            "\"release_authoritative\""
        })
        {
            TestAssert.True(source.Contains(fieldName, StringComparison.Ordinal), "Generator should write GF-VERSION schema field: " + fieldName);
        }

        TestAssert.True(
            source.Contains("TryReadExistingOutput", StringComparison.Ordinal) &&
            source.Contains("BuildIoFailureResult", StringComparison.Ordinal),
            "Existing output reads should be inside the same sanitized IO failure boundary as writes.");
    }

    private static BuildProfile DevelopmentProfile(string buildNumber = "20260706", string targetPlatform = "editor")
    {
        return new BuildProfile
        {
            ProfileId = "local-dev",
            TargetPlatform = targetPlatform,
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = ["fairygui"],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.2.3",
            BuildNumber = buildNumber,
            ResourceManifestVersion = "res-20260706"
        };
    }

    private static BuildProfile ReleaseProfile()
    {
        return new BuildProfile
        {
            ProfileId = "release-macos",
            TargetPlatform = "macos",
            Channel = "release",
            Environment = "production",
            BuildMode = "release",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = [],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.2.3",
            BuildNumber = "2026070601",
            ResourceManifestVersion = "res-20260706"
        };
    }

    private static BuildInfoGenerationOptions DevelopmentOptions(string root, bool withUnsafeConfigBuildId = false)
    {
        return new BuildInfoGenerationOptions
        {
            RepositoryRoot = root,
            FrameworkVersion = "0.2.0-framework",
            ConfigBuildId = withUnsafeConfigBuildId ? "/Users/example/generated-config" : "config-20260706"
        };
    }

    private static BuildInfoGenerationOptions ReleaseOptions(string root, bool allowReleaseAuthoritative)
    {
        return new BuildInfoGenerationOptions
        {
            RepositoryRoot = root,
            FrameworkVersion = "0.2.0-framework",
            ConfigBuildId = "config-20260706",
            BuildId = "release-macos-2026070601",
            AllowReleaseAuthoritative = allowReleaseAuthoritative
        };
    }

    private static string OutputPath(string root)
    {
        return Path.Combine(root, "addons", "game_framework", "generated", "version", "build-info.json");
    }
}
