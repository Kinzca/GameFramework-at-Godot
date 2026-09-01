using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildExportBoundaryTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-export-boundary.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/story-005-export-preset-and-platform-boundary.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md";

    public static void LocalLinuxProfileValidatesPresetGeneratedArtifactsAndGenericBoundary()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile();
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildExportBoundaryStatus.Warning, report.Status);
        TestAssert.True(report.CanContinue, "Dry-run export evidence should warn but not block generic/local export boundary.");
        RequireCheck(report, "gf.build.export.profile", BuildExportBoundaryStatus.Passed);
        RequireCheck(report, "gf.build.export.preset", BuildExportBoundaryStatus.Passed);
        RequireCheck(report, "gf.build.export.generated_artifacts", BuildExportBoundaryStatus.Passed);
        RequireCheck(report, "gf.build.export.platform_sdk", BuildExportBoundaryStatus.Passed);
        RequireCheck(report, "gf.build.export.signing", BuildExportBoundaryStatus.Passed);
        RequireCheck(report, "gf.build.export.invocation", BuildExportBoundaryStatus.Warning);
        RequireIssue(report, "gf.build.export.invocation_dry_run_only");
        TestAssert.True(!report.Issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Blocking), "Generic Linux boundary should have no blockers.");
    }

    public static void InvokedExportEvidenceRequiresCapturedExistingArtifact()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile();
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);
        WriteExportArtifact(temp.Root, "build/preflight/linux/GameFramework-at-Godot.x86_64");

        var missingCapturedPath = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(
                temp.Root,
                exportInvocation: BuildExportInvocationEvidence.Invoked("build/preflight/linux/missing-artifact.x86_64", "godot export produced an artifact.")));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missingCapturedPath.Status);
        RequireIssue(missingCapturedPath, "gf.build.export.artifact_missing");

        var missingEvidencePath = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(
                temp.Root,
                exportInvocation: BuildExportInvocationEvidence.Invoked("", "godot export ran but no artifact was captured.")));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missingEvidencePath.Status);
        RequireIssue(missingEvidencePath, "gf.build.export.artifact_path_missing");

        var unsafeEvidencePath = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(
                temp.Root,
                exportInvocation: BuildExportInvocationEvidence.Invoked("../outside-artifact.zip", "godot export path escaped.")));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, unsafeEvidencePath.Status);
        RequireIssue(unsafeEvidencePath, "gf.build.export.invocation_artifact_path_unsafe");

        var ready = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(
                temp.Root,
                exportInvocation: BuildExportInvocationEvidence.Invoked("build/preflight/linux/GameFramework-at-Godot.x86_64", "godot export produced an artifact.")));

        RequireCheck(ready, "gf.build.export.invocation", BuildExportBoundaryStatus.Passed);
        TestAssert.True(!ready.Issues.Any(issue => issue.Code.StartsWith("gf.build.export.artifact", StringComparison.Ordinal)), "Existing captured export artifact should satisfy invocation evidence.");
    }

    public static void ExportPresetStatesAreDeterministic()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile();
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var missing = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missing.Status);
        RequireIssue(missing, "gf.build.export.preset_missing");
        RequireCheckContext(missing, "gf.build.export.preset", "preset_status", BuildExportPresetStatus.Missing.ToString());

        WriteMalformedExportPreset(temp.Root);
        var malformed = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, malformed.Status);
        RequireIssue(malformed, "gf.build.export.preset_malformed");
        RequireCheckContext(malformed, "gf.build.export.preset", "preset_status", BuildExportPresetStatus.Malformed.ToString());

        WriteMacExportPreset(temp.Root);
        var targetMissing = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, targetMissing.Status);
        RequireIssue(targetMissing, "gf.build.export.preset_target_missing");

        var unsupported = new BuildExportBoundaryService().Validate(
            LinuxProfile(targetPlatform: "steamdeck"),
            PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, unsupported.Status);
        RequireIssue(unsupported, "gf.build.export.target_unsupported");
        RequireCheckContext(unsupported, "gf.build.export.preset", "preset_status", BuildExportPresetStatus.Unsupported.ToString());
    }

    public static void GeneratedArtifactsMustExistAndBeIncludedByPreset()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile();
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var missing = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missing.Status);
        RequireIssue(missing, "gf.build.export.build_info_missing");
        RequireIssue(missing, "gf.build.export.resource_manifest_missing");

        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root, exportFilter: "scenes", includeFilter: "packages/project_default/payload/scenes/default/*");

        var unproven = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, unproven.Status);
        RequireIssue(unproven, "gf.build.export.generated_artifact_inclusion_unproven");
    }

    public static void PlatformSdkSelectionRequiresAdrBeforeSdkFiles()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile(selectedPlatformSdkPackages: ["steam"]);
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.export.platform_sdk_adr_missing");
        TestAssert.True(
            !report.Issues.Any(issue => issue.Code == "gf.build.export.platform_sdk_target_missing"),
            "Unapproved Platform SDK must fail at ADR gate before local SDK file checks.");
    }

    public static void ApprovedPlatformSdkRequiresManifestLockAndLocalTarget()
    {
        using var temp = new TempProject();
        var addon = InstallableAddon("steam", "addons/steam");
        var profile = LinuxProfile(selectedPlatformSdkPackages: ["steam"]);
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root, addon);
        WriteLock(temp.Root, addon);

        var missingTarget = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(temp.Root, approvedPlatformSdkPackages: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steam" }));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missingTarget.Status);
        RequireIssue(missingTarget, "gf.build.export.platform_sdk_target_missing");

        var targetPath = Path.Combine(temp.Root, "addons", "steam");
        Directory.CreateDirectory(targetPath);
        var missingPluginConfig = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(temp.Root, approvedPlatformSdkPackages: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steam" }));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missingPluginConfig.Status);
        RequireIssue(missingPluginConfig, "gf.build.export.platform_sdk_plugin_cfg_missing");

        File.WriteAllText(Path.Combine(targetPath, "plugin.cfg"), "[plugin]\nname=\"steam\"\n");
        var ready = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(temp.Root, approvedPlatformSdkPackages: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steam" }));

        TestAssert.True(!ready.Issues.Any(issue => issue.Code.StartsWith("gf.build.export.platform_sdk_", StringComparison.Ordinal) && issue.Severity == BuildExportIssueSeverity.Blocking), "Approved SDK package should pass manifest/lock/local proof once target and plugin.cfg exist.");
    }

    public static void ApprovedPlatformSdkRejectsManualAndUninstallableSources()
    {
        using var manualProject = new TempProject();
        var manualAddon = ManualAddon("steam", "addons/steam");
        var manualProfile = LinuxProfile(selectedPlatformSdkPackages: ["steam"]);
        SeedBuildInfo(manualProject.Root, manualProfile);
        SeedResourceManifest(manualProject.Root);
        WriteLinuxExportPreset(manualProject.Root);
        WriteManifest(manualProject.Root, manualAddon);
        WriteLock(manualProject.Root, manualAddon);
        WritePluginTarget(manualProject.Root, manualAddon);

        var manualReport = new BuildExportBoundaryService().Validate(
            manualProfile,
            PassingOptions(manualProject.Root, approvedPlatformSdkPackages: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steam" }));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, manualReport.Status);
        RequireIssue(manualReport, "gf.build.export.platform_sdk_manual_package_selected");

        using var missingSourceProject = new TempProject();
        var missingSourceAddon = InstallableAddon("steam", "addons/steam");
        missingSourceAddon.SourceKind = "git";
        missingSourceAddon.SourceUrl = "https://example.com/steam.git";
        var missingSourceProfile = LinuxProfile(selectedPlatformSdkPackages: ["steam"]);
        SeedBuildInfo(missingSourceProject.Root, missingSourceProfile);
        SeedResourceManifest(missingSourceProject.Root);
        WriteLinuxExportPreset(missingSourceProject.Root);
        WriteManifest(missingSourceProject.Root, missingSourceAddon);
        WriteLock(missingSourceProject.Root, missingSourceAddon);
        WritePluginTarget(missingSourceProject.Root, missingSourceAddon);

        var missingSourceReport = new BuildExportBoundaryService().Validate(
            missingSourceProfile,
            PassingOptions(missingSourceProject.Root, approvedPlatformSdkPackages: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "steam" }));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, missingSourceReport.Status);
        RequireIssue(missingSourceReport, "gf.build.export.platform_sdk_package_not_installable");
    }

    public static void SigningContextRejectsCredentialsAndRedacts()
    {
        using var temp = new TempProject();
        var profile = LinuxProfile(signingProfileId: "internal-linux-dev");
        SeedBuildInfo(temp.Root, profile);
        SeedResourceManifest(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildExportBoundaryService().Validate(
            profile,
            PassingOptions(
                temp.Root,
                signingContext: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["profile_id"] = "internal-linux-dev",
                    ["p12_path"] = "/Users/example/signing/release.p12",
                    ["auth_token"] = "token=secret-value"
                }));

        TestAssert.Equal(BuildExportBoundaryStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.export.signing_context_unsafe");
        var issueText = string.Join("|", report.Issues.SelectMany(issue =>
            new[] { issue.Message, issue.Action }.Concat(issue.Context.Values)));
        TestAssert.True(issueText.Contains(BuildProfileValidator.Redacted, StringComparison.Ordinal), "Unsafe signing context should be redacted.");
        TestAssert.True(!issueText.Contains("/Users/example", StringComparison.Ordinal), "Machine-local signing paths must not leak.");
        TestAssert.True(!issueText.Contains("secret-value", StringComparison.Ordinal), "Signing tokens must not leak.");
    }

    public static void EvidenceDocumentsExportBoundaryAndStoryStatus()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, EvidenceRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        var story = File.ReadAllText(Path.Combine(root, StoryRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        var epic = File.ReadAllText(Path.Combine(root, EpicRelativePath.Replace('/', Path.DirectorySeparatorChar)));
        var source = File.ReadAllText(Path.Combine(root, "src/GameFrameworkManager.Core/Services/BuildExportBoundaryService.cs"));

        RequireContains(evidence, "GF-BUILD Export Preset And Platform Boundary Evidence", "Evidence should name Story 005 scope.");
        RequireContains(evidence, "PASS - EXPORT BOUNDARY IMPLEMENTED", "Evidence should record the implemented verdict.");
        RequireContains(evidence, "present / missing / unsupported / malformed / not-run", "Evidence should document export preset states.");
        RequireContains(evidence, "Platform SDK", "Evidence should document Platform SDK ADR/file boundary.");
        RequireContains(evidence, "signingProfileId", "Evidence should document signing id-only policy.");
        RequireContains(evidence, "dry-run", "Evidence should record dry-run/not-run/blocked export invocation semantics.");
        RequireContains(story, "tests/integration/tools/BuildExportBoundaryTests.cs", "Story should cite the integration tests.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-build-export-boundary.md", "Story should cite the evidence file.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story evidence status should be updated after implementation.");
        RequireContains(epic, "| 005 | [Export Preset And Platform Boundary](story-005-export-preset-and-platform-boundary.md) | Integration | Complete |", "Epic should mirror Story 005 complete status after story-done.");
        TestAssert.True(!source.Contains("GodotSharp", StringComparison.Ordinal), "GF-BUILD export boundary should not depend on GodotSharp.");
        TestAssert.True(!source.Contains("FairyGUI", StringComparison.Ordinal), "GF-BUILD export boundary should not depend on UI middleware.");
        TestAssert.True(!source.Contains("GameFramework.Runtime.Core", StringComparison.Ordinal), "GF-BUILD export boundary should remain tooling-only.");
    }

    public static void RepositoryExportPresetMatrixCoversDesktopAndMobileProfiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var exportPresetsPath = Path.Combine(root, "export_presets.cfg");
        TestAssert.True(File.Exists(exportPresetsPath), "Root export_presets.cfg should be committed for template preflight.");

        var expectedProfiles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["profiles/linux-debug.json"] = "Linux Debug Preflight",
            ["profiles/windows-debug.json"] = "Windows Debug Preflight",
            ["profiles/macos-debug.json"] = "macOS Debug Preflight",
            ["profiles/android-debug.json"] = "Android Debug Preflight",
            ["profiles/ios-debug.json"] = "iOS Debug Preflight"
        };

        foreach (var pair in expectedProfiles)
        {
            using var temp = new TempProject();
            File.Copy(exportPresetsPath, Path.Combine(temp.Root, "export_presets.cfg"));
            WriteManifest(temp.Root);
            WriteLock(temp.Root);

            var profilePath = Path.Combine(root, pair.Key.Replace('/', Path.DirectorySeparatorChar));
            TestAssert.True(File.Exists(profilePath), "Expected committed GF-BUILD profile: " + pair.Key);
            var parsed = new BuildProfileSchemaParser().ParseJson(File.ReadAllText(profilePath));
            TestAssert.True(parsed.Succeeded, "Committed GF-BUILD profile should parse: " + pair.Key);
            var profile = parsed.Profile!;
            SeedBuildInfo(temp.Root, profile);
            SeedResourceManifest(temp.Root);

            var report = new BuildExportBoundaryService().Validate(profile, PassingOptions(temp.Root));
            TestAssert.Equal(BuildExportBoundaryStatus.Warning, report.Status);
            TestAssert.True(report.CanContinue, "Debug profile export boundary should be dry-run-continuable: " + pair.Key);
            RequireCheck(report, "gf.build.export.profile", BuildExportBoundaryStatus.Passed);
            RequireCheck(report, "gf.build.export.preset", BuildExportBoundaryStatus.Passed);
            RequireCheck(report, "gf.build.export.generated_artifacts", BuildExportBoundaryStatus.Passed);
            RequireCheck(report, "gf.build.export.platform_sdk", BuildExportBoundaryStatus.Passed);
            RequireCheck(report, "gf.build.export.signing", BuildExportBoundaryStatus.Passed);
            RequireIssue(report, "gf.build.export.invocation_dry_run_only");
            RequireCheckContext(report, "gf.build.export.preset", "preset_name", pair.Value);
        }
    }

    private static BuildProfile LinuxProfile(
        string targetPlatform = "linux",
        IReadOnlyList<string>? selectedPlatformSdkPackages = null,
        string? signingProfileId = null)
    {
        return new BuildProfile
        {
            ProfileId = "linux-dev",
            TargetPlatform = targetPlatform,
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = [],
            SelectedPlatformSdkPackages = selectedPlatformSdkPackages ?? [],
            AppVersion = "1.2.3",
            BuildNumber = "20260707",
            ResourceManifestVersion = "res-20260707",
            SigningProfileId = signingProfileId
        };
    }

    private static BuildExportBoundaryOptions PassingOptions(
        string root,
        IReadOnlySet<string>? approvedPlatformSdkPackages = null,
        IReadOnlyDictionary<string, string>? signingContext = null,
        BuildExportInvocationEvidence? exportInvocation = null)
    {
        return new BuildExportBoundaryOptions
        {
            RepositoryRoot = root,
            Godot = BuildToolAvailability.Available("godot", "4.7", "4.7.stable.mono", "Godot"),
            ExportInvocation = exportInvocation ?? BuildExportInvocationEvidence.DryRun("godot --headless --export-debug Linux Debug Preflight dry-run boundary."),
            ApprovedPlatformSdkPackages = approvedPlatformSdkPackages ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            SigningContext = signingContext ?? new Dictionary<string, string>(StringComparer.Ordinal)
        };
    }

    private static void SeedBuildInfo(string root, BuildProfile profile)
    {
        var result = new BuildInfoGenerator().Generate(
            profile,
            new BuildInfoGenerationOptions
            {
                RepositoryRoot = root,
                FrameworkVersion = "0.2.0-framework",
                ConfigBuildId = "config-20260707"
            });
        TestAssert.True(result.Succeeded, "Build-info generation should succeed for export boundary test setup: " + string.Join(",", result.Issues.Select(issue => issue.Code)));
    }

    private static void SeedResourceManifest(string root)
    {
        var path = Path.Combine(root, ResourceManifestGenerationOptions.DefaultOutputPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(
            path,
            """
            {
              "manifest_format_version": "gf-resource-manifest.v1",
              "app_version": "1.2.3",
              "resource_manifest_version": "res-20260707",
              "catalog_entries": [],
              "package_entries": []
            }
            """);
    }

    private static void WriteLinuxExportPreset(
        string root,
        string exportFilter = "all_resources",
        string includeFilter = "")
    {
        File.WriteAllText(
            Path.Combine(root, "export_presets.cfg"),
            $"""
            [preset.0]
            name="Linux Debug Preflight"
            platform="Linux"
            runnable=true
            export_filter="{exportFilter}"
            include_filter="{includeFilter}"
            exclude_filter=""
            export_path="build/preflight/linux/GameFramework-at-Godot.x86_64"

            [preset.0.options]
            binary_format/architecture="x86_64"
            """);
    }

    private static void WriteExportArtifact(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "export artifact");
    }

    private static void WriteMacExportPreset(string root)
    {
        File.WriteAllText(
            Path.Combine(root, "export_presets.cfg"),
            """
            [preset.0]
            name="macOS Debug Preflight"
            platform="macOS"
            runnable=true
            export_filter="all_resources"
            include_filter=""
            exclude_filter=""
            export_path="build/preflight/macos/GameFramework-at-Godot.zip"
            """);
    }

    private static void WriteMalformedExportPreset(string root)
    {
        File.WriteAllText(
            Path.Combine(root, "export_presets.cfg"),
            """
            [preset.0]
            name="Broken"
            export_filter="all_resources"
            """);
    }

    private static AddonEntry InstallableAddon(string id, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = "platform_sdk",
            Version = "1111111111111111111111111111111111111111",
            Kind = "godot_addon",
            SourceKind = "zip",
            SourceUrl = "https://example.com/" + id + "-1111111111111111111111111111111111111111.zip",
            TargetPath = targetPath,
            ArchiveSubdir = targetPath,
            EnablePlugin = true,
            PluginName = id,
            Description = "Test platform SDK addon."
        };
    }

    private static AddonEntry ManualAddon(string id, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = "platform_sdk",
            Version = "manual",
            Kind = "godot_addon",
            SourceKind = "manual",
            TargetPath = targetPath,
            EnablePlugin = true,
            PluginName = id,
            Description = "Manual test platform SDK addon."
        };
    }

    private static void WritePluginTarget(string root, AddonEntry addon)
    {
        var targetPath = Path.Combine(root, addon.TargetPath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(targetPath);
        File.WriteAllText(Path.Combine(targetPath, "plugin.cfg"), "[plugin]\nname=\"" + addon.PluginName + "\"\n");
    }

    private static void WriteManifest(string root, params AddonEntry[] addons)
    {
        var manifest = new AddonManifest
        {
            ManifestVersion = "1",
            GodotVersion = "4.7",
            Addons = addons.ToList()
        };
        File.WriteAllText(
            Path.Combine(root, "framework.addons.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    }

    private static void WriteLock(string root, params AddonEntry[] addons)
    {
        var lockFile = new LockFile();
        foreach (var addon in addons)
        {
            lockFile.Installed.Add(new LockEntry
            {
                Id = addon.Id,
                Name = addon.Name,
                Category = addon.Category,
                Version = addon.Version,
                SourceUrl = addon.SourceUrl,
                TargetPath = addon.TargetPath,
                Enabled = addon.EnablePlugin
            });
        }

        File.WriteAllText(
            Path.Combine(root, "framework.addons.lock.json"),
            JsonSerializer.Serialize(lockFile, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    }

    private static void RequireCheck(BuildExportBoundaryReport report, string checkId, BuildExportBoundaryStatus expectedStatus)
    {
        var check = report.Checks.FirstOrDefault(check => check.CheckId == checkId);
        TestAssert.True(check is not null, "Expected check to exist: " + checkId);
        TestAssert.Equal(expectedStatus, check!.Status);
    }

    private static void RequireCheckContext(BuildExportBoundaryReport report, string checkId, string key, string expected)
    {
        var check = report.Checks.FirstOrDefault(check => check.CheckId == checkId);
        TestAssert.True(check is not null, "Expected check to exist: " + checkId);
        TestAssert.True(check!.Context.TryGetValue(key, out var actual), "Expected check context key: " + key);
        TestAssert.Equal(expected, actual);
    }

    private static void RequireIssue(BuildExportBoundaryReport report, string code)
    {
        TestAssert.True(report.Issues.Any(issue => issue.Code == code), "Expected issue code: " + code + " in " + DescribeIssues(report));
    }

    private static string DescribeIssues(BuildExportBoundaryReport report)
    {
        return string.Join(" | ", report.Issues.Select(issue => issue.Code + ":" + string.Join(",", issue.Context.Select(pair => pair.Key + "=" + pair.Value))));
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }
}
