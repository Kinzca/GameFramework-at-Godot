using System.Reflection;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildProfileContractTests
{
    public static void ValidProfileContractExposesAllRequiredFields()
    {
        var result = new BuildProfileSchemaParser().ParseJson(ValidJson());

        TestAssert.True(result.Succeeded, "Valid release profile should parse and validate.");
        TestAssert.Equal(BuildProfileValidationStatus.Valid, result.Report.Status);
        TestAssert.Equal(0, result.Report.Issues.Count);
        TestAssert.True(result.Report.CanContinue, "Valid release profile should continue to later GF-BUILD stages.");

        var profile = result.Profile!;
        TestAssert.Equal("local-dev", profile.ProfileId);
        TestAssert.Equal("macos", profile.TargetPlatform);
        TestAssert.Equal("dev", profile.Channel);
        TestAssert.Equal("local", profile.Environment);
        TestAssert.Equal("development", profile.BuildMode);
        TestAssert.True(!profile.IncludeProjectDefault, "Valid fixture should preserve includeProjectDefault=false.");
        TestAssert.Equal(2, profile.SelectedOptionalPackages.Count);
        TestAssert.Equal("fairygui", profile.SelectedOptionalPackages[0]);
        TestAssert.Equal("sound_manager", profile.SelectedOptionalPackages[1]);
        TestAssert.Equal(0, profile.SelectedPlatformSdkPackages.Count);
        TestAssert.Equal("1.0.0", profile.AppVersion);
        TestAssert.Equal("20260706.1", profile.BuildNumber);
        TestAssert.Equal("res-20260706", profile.ResourceManifestVersion);
        TestAssert.True(profile.SigningProfileId is null, "Signing profile id may be null without embedding secrets.");

        foreach (var property in new[]
        {
            nameof(BuildProfile.ProfileId),
            nameof(BuildProfile.TargetPlatform),
            nameof(BuildProfile.Channel),
            nameof(BuildProfile.Environment),
            nameof(BuildProfile.BuildMode),
            nameof(BuildProfile.IncludeProjectDefault),
            nameof(BuildProfile.SelectedOptionalPackages),
            nameof(BuildProfile.SelectedPlatformSdkPackages),
            nameof(BuildProfile.AppVersion),
            nameof(BuildProfile.BuildNumber),
            nameof(BuildProfile.ResourceManifestVersion),
            nameof(BuildProfile.SigningProfileId)
        })
        {
            RequireProperty(typeof(BuildProfile), property);
        }

        RequireProperty(typeof(BuildProfileValidationReport), nameof(BuildProfileValidationReport.Status));
        RequireProperty(typeof(BuildProfileValidationReport), nameof(BuildProfileValidationReport.CanContinue));
        RequireProperty(typeof(BuildProfileValidationReport), nameof(BuildProfileValidationReport.Issues));
        RequireProperty(typeof(BuildProfileIssue), nameof(BuildProfileIssue.Code));
        RequireProperty(typeof(BuildProfileIssue), nameof(BuildProfileIssue.Severity));
        RequireProperty(typeof(BuildProfileIssue), nameof(BuildProfileIssue.Field));
        RequireProperty(typeof(BuildProfileIssue), nameof(BuildProfileIssue.Context));
    }

    public static void MissingUnsupportedAndMalformedValuesProduceStableBlockingIssues()
    {
        var json = ValidJson()
            .Replace("  \"profileId\": \"local-dev\",\n", string.Empty, StringComparison.Ordinal)
            .Replace("\"buildMode\": \"development\"", "\"buildMode\": \"internal\"", StringComparison.Ordinal)
            .Replace("\"channel\": \"dev\"", "\"channel\": \"public-store\"", StringComparison.Ordinal)
            .Replace("\"environment\": \"local\"", "\"environment\": \"liveops\"", StringComparison.Ordinal)
            .Replace(
                "\"selectedOptionalPackages\": [\"fairygui\", \"sound_manager\"]",
                "\"selectedOptionalPackages\": [\"fairygui\", \"fairygui\", \"Bad Package\"]",
                StringComparison.Ordinal)
            .Replace("\"1.0.0\"", "\"v1\"", StringComparison.Ordinal)
            .Replace("\"res-20260706\"", "\"res 20260706\"", StringComparison.Ordinal);

        var result = new BuildProfileSchemaParser().ParseJson(json);
        var codes = result.Report.Issues.Select(issue => issue.Code).ToArray();

        TestAssert.Equal(BuildProfileValidationStatus.Blocking, result.Report.Status);
        TestAssert.True(!result.Report.CanContinue, "Blocking release profile should not continue.");
        RequireIssue(result.Report, "gf.build.profile.missing_field", BuildProfileSchema.ProfileIdField);
        RequireIssue(result.Report, "gf.build.profile.blank_value", BuildProfileSchema.ProfileIdField);
        RequireIssue(result.Report, "gf.build.profile.unsupported_value", BuildProfileSchema.BuildModeField);
        RequireIssue(result.Report, "gf.build.profile.unsupported_value", BuildProfileSchema.ChannelField);
        RequireIssue(result.Report, "gf.build.profile.unsupported_value", BuildProfileSchema.EnvironmentField);
        RequireIssue(result.Report, "gf.build.profile.duplicate_package_id", $"{BuildProfileSchema.SelectedOptionalPackagesField}[1]");
        RequireIssue(result.Report, "gf.build.profile.invalid_package_id", $"{BuildProfileSchema.SelectedOptionalPackagesField}[2]");
        RequireIssue(result.Report, "gf.build.profile.invalid_version", BuildProfileSchema.AppVersionField);
        RequireIssue(result.Report, "gf.build.profile.invalid_resource_manifest_version", BuildProfileSchema.ResourceManifestVersionField);

        var repeated = new BuildProfileSchemaParser().ParseJson(json);
        TestAssert.Equal(string.Join("|", codes), string.Join("|", repeated.Report.Issues.Select(issue => issue.Code)));
    }

    public static void UnknownFutureTargetPlatformWarnsAndPlatformSdkSelectionsRemainDataOnly()
    {
        var json = ValidJson(targetPlatform: "console_x", platformSdkPackages: "[\"platform_console_x\"]");
        var result = new BuildProfileSchemaParser().ParseJson(json);

        TestAssert.True(result.Succeeded, "Unknown but syntactically valid target platform should warn, not block Story 001.");
        TestAssert.Equal(BuildProfileValidationStatus.Warning, result.Report.Status);
        RequireIssue(result.Report, "gf.build.profile.unknown_target_platform", BuildProfileSchema.TargetPlatformField);
        TestAssert.Equal("platform_console_x", result.Profile!.SelectedPlatformSdkPackages[0]);
        TestAssert.True(
            !result.Report.Issues.Any(issue => issue.Code.Contains("adr", StringComparison.OrdinalIgnoreCase)),
            "Target-platform ADR approval is deferred to later preflight scope.");
    }

    public static void SecretsCredentialsAndMachineLocalPathsAreRejectedAndRedacted()
    {
        const string SecretValue = "Bearer sk-live-secret";
        const string LocalPath = "/Users/example/signing/export.p12";
        var json =
            "{\n" +
            "  \"profileId\": \"local-dev\",\n" +
            "  \"targetPlatform\": \"macos\",\n" +
            "  \"channel\": \"dev\",\n" +
            "  \"environment\": \"local\",\n" +
            "  \"buildMode\": \"development\",\n" +
            "  \"includeProjectDefault\": true,\n" +
            "  \"selectedOptionalPackages\": [\"fairygui\"],\n" +
            "  \"selectedPlatformSdkPackages\": [\"platform_macos\"],\n" +
            "  \"appVersion\": \"1.0.0\",\n" +
            $"  \"buildNumber\": \"{LocalPath}\",\n" +
            "  \"resourceManifestVersion\": \"res-20260706\",\n" +
            $"  \"signingProfileId\": \"{SecretValue}\",\n" +
            "  \"authHeaders\": { \"Authorization\": \"Bearer sk-do-not-commit\" },\n" +
            "  \"serviceToken\": \"sk-do-not-commit\"\n" +
            "}";

        var result = new BuildProfileSchemaParser().ParseJson(json);

        TestAssert.Equal(BuildProfileValidationStatus.Blocking, result.Report.Status);
        RequireIssue(result.Report, "gf.build.profile.unsafe_field", "authHeaders");
        RequireIssue(result.Report, "gf.build.profile.unsafe_field", "serviceToken");
        RequireIssue(result.Report, "gf.build.profile.unsafe_value", BuildProfileSchema.BuildNumberField);
        RequireIssue(result.Report, "gf.build.profile.unsafe_value", BuildProfileSchema.SigningProfileIdField);

        foreach (var issue in result.Report.Issues.Where(issue => issue.Code.Contains("unsafe", StringComparison.Ordinal)))
        {
            TestAssert.True(
                issue.Context.Values.Contains(BuildProfileValidator.Redacted),
                "Unsafe issues should expose redacted context values.");
            AssertDoesNotContain(issue.Message, SecretValue);
            AssertDoesNotContain(issue.Action, SecretValue);
            AssertDoesNotContain(string.Join("|", issue.Context.Values), SecretValue);
            AssertDoesNotContain(issue.Message, LocalPath);
            AssertDoesNotContain(issue.Action, LocalPath);
            AssertDoesNotContain(string.Join("|", issue.Context.Values), LocalPath);
        }
    }

    public static void MachineLocalAbsolutePathsAreRejectedAcrossCommonPrefixes()
    {
        foreach (var localPath in new[]
        {
            "/opt/signing/profile",
            "/Applications/Godot.app/Contents/MacOS/Godot",
            "/mnt/ci/signing",
            "/root/.secrets/build",
            "/workspace/build/signing",
            "~/Library/Application Support/signing",
            "C:\\Users\\builder\\signing\\profile",
            "D:/ci/signing/profile",
            "file:///Users/builder/signing/profile"
        })
        {
            var json = ValidJson().Replace(
                "\"buildNumber\": \"20260706.1\"",
                $"\"buildNumber\": \"{EscapeJson(localPath)}\"",
                StringComparison.Ordinal);

            var result = new BuildProfileSchemaParser().ParseJson(json);

            TestAssert.Equal(BuildProfileValidationStatus.Blocking, result.Report.Status);
            RequireIssue(result.Report, "gf.build.profile.unsafe_value", BuildProfileSchema.BuildNumberField);
            foreach (var issue in result.Report.Issues.Where(issue => issue.Code.Contains("unsafe", StringComparison.Ordinal)))
            {
                TestAssert.True(
                    issue.Context.Values.Contains(BuildProfileValidator.Redacted),
                    "Unsafe path issues should expose redacted context values.");
                AssertDoesNotContain(issue.Message, localPath);
                AssertDoesNotContain(issue.Action, localPath);
                AssertDoesNotContain(string.Join("|", issue.Context.Values), localPath);
            }
        }

        foreach (var resourceUri in new[]
        {
            "res://addons/game_framework/generated/version/build-info.json",
            "user://local/build-info.json"
        })
        {
            TestAssert.True(
                !BuildProfileValidator.ContainsUnsafeValue(resourceUri),
                "Godot resource URIs should not be treated as machine-local absolute paths.");
        }
    }

    public static void ParserRejectsInvalidJsonAndSchemaTypes()
    {
        var blank = new BuildProfileSchemaParser().ParseJson("");
        TestAssert.Equal(BuildProfileValidationStatus.Blocking, blank.Report.Status);
        RequireIssue(blank.Report, "gf.build.profile.invalid_json", string.Empty);
        TestAssert.True(blank.Profile is null, "Blank JSON should not construct a profile.");

        var arrayRoot = new BuildProfileSchemaParser().ParseJson("[]");
        TestAssert.Equal(BuildProfileValidationStatus.Blocking, arrayRoot.Report.Status);
        RequireIssue(arrayRoot.Report, "gf.build.profile.invalid_schema", string.Empty);

        var wrongType = new BuildProfileSchemaParser().ParseJson(
            ValidJson()
                .Replace("\"includeProjectDefault\": false", "\"includeProjectDefault\": \"false\"", StringComparison.Ordinal)
                .Replace("\"selectedOptionalPackages\": [\"fairygui\", \"sound_manager\"]", "\"selectedOptionalPackages\": \"fairygui\"", StringComparison.Ordinal));

        TestAssert.Equal(BuildProfileValidationStatus.Blocking, wrongType.Report.Status);
        RequireIssue(wrongType.Report, "gf.build.profile.invalid_type", BuildProfileSchema.IncludeProjectDefaultField);
        RequireIssue(wrongType.Report, "gf.build.profile.invalid_type", BuildProfileSchema.SelectedOptionalPackagesField);
    }

    public static void DirectValidatorKeepsValidWarningAndBlockingStatesStable()
    {
        var validator = new BuildProfileValidator();
        var valid = validator.Validate(ValidProfile());
        var warning = validator.Validate(ValidProfile(targetPlatform: "console_x"));
        var blocking = validator.Validate(ValidProfile(buildMode: "shipping"));

        TestAssert.Equal(BuildProfileValidationStatus.Valid, valid.Status);
        TestAssert.Equal(BuildProfileValidationStatus.Warning, warning.Status);
        TestAssert.Equal(BuildProfileValidationStatus.Blocking, blocking.Status);
        TestAssert.True(valid.CanContinue, "Valid report should continue.");
        TestAssert.True(warning.CanContinue, "Warning report should continue to later explicit preflight gates.");
        TestAssert.True(!blocking.CanContinue, "Blocking report should stop.");
    }

    public static void BuildProfileContractStaysToolingOnlyAndRuntimeIndependent()
    {
        var root = TestRepository.FindRepositoryRoot();
        var sourceFiles = Directory.GetFiles(
                Path.Combine(root, "src", "GameFrameworkManager.Core"),
                "BuildProfile*.cs",
                SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToArray();

        TestAssert.True(sourceFiles.Length >= 9, "GF-BUILD profile contract should have model and service source files.");
        foreach (var file in sourceFiles)
        {
            var source = File.ReadAllText(file);
            foreach (var forbidden in new[]
            {
                "GameFrameworkAtGodot.Core",
                "GameFramework.Runtime.Core",
                "GameFramework.ProjectDefault",
                "Godot",
                "FairyGUI",
                "SoundManager",
                "PhantomCamera",
                "Steamworks",
                "GooglePlay",
                "GameCenter"
            })
            {
                TestAssert.True(
                    !source.Contains(forbidden, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} must not depend on runtime, Project Default, middleware, or platform SDK namespaces.");
            }
        }

        var managerCoreProject = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "GameFrameworkManager.Core.csproj"));
        TestAssert.True(
            !managerCoreProject.Contains("ProjectReference", StringComparison.Ordinal),
            "GF-BUILD profile contract should stay in Manager.Core without runtime project references.");
    }

    public static void RepositoryDebugProfilesCoverDesktopAndMobileTargets()
    {
        var root = TestRepository.FindRepositoryRoot();
        var profilesRoot = Path.Combine(root, "profiles");
        TestAssert.True(Directory.Exists(profilesRoot), "Repository should commit GF-BUILD debug release profiles.");

        var expectedTargets = new HashSet<string>(StringComparer.Ordinal)
        {
            "linux",
            "windows",
            "macos",
            "android",
            "ios"
        };
        var parser = new BuildProfileSchemaParser();
        var profiles = new List<(string RelativePath, BuildProfile Profile, BuildProfileValidationStatus Status, bool Succeeded)>();
        foreach (var profileFile in Directory.GetFiles(profilesRoot, "*-debug.json", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal))
        {
            var result = parser.ParseJson(File.ReadAllText(profileFile));
            if (result.Profile is not null &&
                result.Profile.ProfileId.EndsWith("-debug", StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(result.Profile.TargetPlatform))
            {
                profiles.Add((Path.GetRelativePath(root, profileFile).Replace(Path.DirectorySeparatorChar, '/'), result.Profile, result.Report.Status, result.Succeeded));
            }
        }

        TestAssert.Equal(expectedTargets.Count, profiles.Count);

        var actualTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (relativePath, profile, status, succeeded) in profiles)
        {
            TestAssert.True(succeeded, "Committed debug profile should be schema-valid: " + relativePath);
            TestAssert.Equal(BuildProfileValidationStatus.Valid, status);
            TestAssert.True(profile.ProfileId.EndsWith("-debug", StringComparison.Ordinal), "Debug profile id should end with -debug: " + relativePath);
            TestAssert.Equal("dev", profile.Channel);
            TestAssert.Equal("local", profile.Environment);
            TestAssert.Equal("development", profile.BuildMode);
            TestAssert.True(profile.IncludeProjectDefault, "Template debug profiles should include Project Default shell: " + relativePath);
            TestAssert.Equal(0, profile.SelectedPlatformSdkPackages.Count);
            TestAssert.True(profile.SigningProfileId is null, "Committed debug profiles must not include signing credentials or local ids: " + relativePath);
            actualTargets.Add(profile.TargetPlatform);
        }

        TestAssert.Equal(
            string.Join(",", expectedTargets.Order(StringComparer.Ordinal)),
            string.Join(",", actualTargets.Order(StringComparer.Ordinal)));
    }

    private static BuildProfile ValidProfile(
        string targetPlatform = "macos",
        string buildMode = "development")
    {
        return new BuildProfile
        {
            ProfileId = "local-dev",
            TargetPlatform = targetPlatform,
            Channel = "dev",
            Environment = "local",
            BuildMode = buildMode,
            IncludeProjectDefault = true,
            SelectedOptionalPackages = ["fairygui"],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.0.0",
            BuildNumber = "20260706.1",
            ResourceManifestVersion = "res-20260706",
            SigningProfileId = null
        };
    }

    private static string ValidJson(
        string targetPlatform = "macos",
        string platformSdkPackages = "[]")
    {
        return
            "{\n" +
            "  \"profileId\": \"local-dev\",\n" +
            $"  \"targetPlatform\": \"{targetPlatform}\",\n" +
            "  \"channel\": \"dev\",\n" +
            "  \"environment\": \"local\",\n" +
            "  \"buildMode\": \"development\",\n" +
            "  \"includeProjectDefault\": false,\n" +
            "  \"selectedOptionalPackages\": [\"fairygui\", \"sound_manager\"],\n" +
            $"  \"selectedPlatformSdkPackages\": {platformSdkPackages},\n" +
            "  \"appVersion\": \"1.0.0\",\n" +
            "  \"buildNumber\": \"20260706.1\",\n" +
            "  \"resourceManifestVersion\": \"res-20260706\",\n" +
            "  \"signingProfileId\": null\n" +
            "}";
    }

    private static void RequireIssue(BuildProfileValidationReport report, string code, string field)
    {
        TestAssert.True(
            report.Issues.Any(issue => issue.Code == code && issue.Field == field),
            $"Expected issue {code} for field {field}.");
    }

    private static void RequireProperty(Type type, string propertyName)
    {
        var property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{type.Name}.{propertyName} should exist.");
    }

    private static void AssertDoesNotContain(string value, string unexpected)
    {
        TestAssert.True(
            !value.Contains(unexpected, StringComparison.Ordinal),
            $"Value should not contain unsafe raw metadata: {unexpected}");
    }

    private static string EscapeJson(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }
}
