using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildPreflightValidationTests
{
    public static void LocalProfilePassesBaselinePreflightWithoutPlatformSdks()
    {
        using var temp = new TempProject();
        var profile = LocalProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.True(report.Status == BuildPreflightStatus.Passed, "Expected Passed, got " + report.Status + ": " + DescribeIssues(report));
        TestAssert.True(report.CanContinue, "Valid local profile with generated metadata/config and no Platform SDK should continue.");
        RequireCheck(report, "gf.build.preflight.profile", BuildPreflightStatus.Passed);
        RequireCheck(report, "gf.build.preflight.build_info", BuildPreflightStatus.Passed);
        RequireCheck(report, "gf.build.preflight.toolchain", BuildPreflightStatus.Passed);
        RequireCheck(report, "gf.build.preflight.generated_config", BuildPreflightStatus.Passed);
        RequireCheck(report, "gf.build.preflight.platform_sdk", BuildPreflightStatus.Passed);
        TestAssert.True(report.Issues.Count == 0, "Baseline preflight should not emit issues.");
    }

    public static void ToolAvailabilityRecordsPassWarningBlockerAndNotRunEvidence()
    {
        using var temp = new TempProject();
        var profile = LocalProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildPreflightService().Validate(
            profile,
            Options(
                temp.Root,
                godot: BuildToolAvailability.NotRun("godot", "4.7", "Manual Godot probe skipped in this test."),
                dotNet: BuildToolAvailability.VersionMismatch("dotnet", "8.0", "7.0.400", "Wrong SDK selected.", "dotnet")));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireCheck(report, "gf.build.preflight.toolchain", BuildPreflightStatus.Blocked);
        RequireIssue(report, "gf.build.preflight.tool_not_run");
        RequireIssue(report, "gf.build.preflight.tool_version_mismatch");
    }

    public static void BuildInfoInvalidFieldTypesBlockPreflight()
    {
        using var temp = new TempProject();
        var profile = ReleaseProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile, allowReleaseAuthoritative: true);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var buildInfoPath = BuildInfoPath(temp.Root);
        var malformedJson = File.ReadAllText(buildInfoPath)
            .Replace("\"app_version\": \"1.2.3\"", "\"app_version\": true", StringComparison.Ordinal)
            .Replace("\"build_number\": 2026070601", "\"build_number\": 1.5", StringComparison.Ordinal)
            .Replace("\"release_authoritative\": true", "\"release_authoritative\": \"true\"", StringComparison.Ordinal);
        File.WriteAllText(buildInfoPath, malformedJson);

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.build_info_invalid_field_type");
        TestAssert.True(
            report.Issues.Any(issue =>
                issue.Code == "gf.build.preflight.build_info_invalid_field_type" &&
                issue.Context.TryGetValue("field_name", out var fieldName) &&
                fieldName == "release_authoritative"),
            "release_authoritative must be a boolean and string values must not silently pass release preflight.");
        TestAssert.True(
            report.Issues.Any(issue =>
                issue.Code == "gf.build.preflight.build_info_invalid_field_type" &&
                issue.Context.TryGetValue("field_name", out var fieldName) &&
                fieldName == "build_number"),
            "build_number must be an integer or null and decimal values must not pass release preflight.");
    }

    public static void MissingGeneratedConfigBlocksWithoutRegeneration()
    {
        using var temp = new TempProject();
        var profile = LocalProfile();
        SeedProject(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.generated_config_missing");
        foreach (var relativePath in BuildPreflightOptions.DefaultRequiredGeneratedConfigPaths)
        {
            TestAssert.True(!File.Exists(Path.Combine(temp.Root, relativePath.Replace('/', Path.DirectorySeparatorChar))), "Preflight must not regenerate config: " + relativePath);
        }
    }

    public static void SelectedPackageRequiresLockTargetAndPluginDescriptor()
    {
        using var temp = new TempProject();
        var addon = InstallableAddon("sample_plugin", "addons/sample_plugin");
        var profile = LocalProfile(selectedOptionalPackages: ["sample_plugin"]);
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root, addon);
        WriteLock(temp.Root, addon);

        var missingTarget = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildPreflightStatus.Blocked, missingTarget.Status);
        RequireIssue(missingTarget, "gf.build.preflight.package_target_missing");

        Directory.CreateDirectory(Path.Combine(temp.Root, "addons", "sample_plugin"));
        var missingPluginCfg = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        TestAssert.Equal(BuildPreflightStatus.Blocked, missingPluginCfg.Status);
        RequireIssue(missingPluginCfg, "gf.build.preflight.package_plugin_cfg_missing");
    }

    public static void SelectedPackageUnsafeTargetPathBlocksWithoutThrowing()
    {
        using var temp = new TempProject();
        var addon = InstallableAddon("unsafe_plugin", "../unsafe_plugin");
        var profile = LocalProfile(selectedOptionalPackages: ["unsafe_plugin"]);
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root, addon);
        WriteLock(temp.Root, addon);

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.package_target_path_unsafe");
    }

    public static void ManifestAndLockUnsafePathsBlockBeforeExternalRead()
    {
        using var temp = new TempProject();
        var profile = LocalProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var unsafeManifest = new BuildPreflightService().Validate(
            profile,
            Options(temp.Root, manifestPaths: ["../outside-manifest.json"]));
        TestAssert.Equal(BuildPreflightStatus.Blocked, unsafeManifest.Status);
        RequireIssue(unsafeManifest, "gf.build.preflight.manifest_path_unsafe");

        var unsafeLock = new BuildPreflightService().Validate(
            profile,
            Options(temp.Root, lockFilePath: "../outside-lock.json"));
        TestAssert.Equal(BuildPreflightStatus.Blocked, unsafeLock.Status);
        RequireIssue(unsafeLock, "gf.build.preflight.lock_path_unsafe");
    }

    public static void ManualSelectedPackageIsBlockedAsNonReproducible()
    {
        using var temp = new TempProject();
        var addon = ManualAddon("limboai", "addons/limboai");
        var profile = LocalProfile(selectedOptionalPackages: ["limboai"]);
        SeedProject(temp.Root, "res://addons/limboai/plugin.cfg");
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root, addon);
        WriteLock(temp.Root, addon);
        Directory.CreateDirectory(Path.Combine(temp.Root, "addons", "limboai"));
        File.WriteAllText(Path.Combine(temp.Root, "addons", "limboai", "plugin.cfg"), "[plugin]\nname=\"limboai\"\n");

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.manual_package_selected");
    }

    public static void PlatformSdkSelectionRequiresTargetPlatformAdrBeforeSdkFiles()
    {
        using var temp = new TempProject();
        var profile = LocalProfile(selectedPlatformSdkPackages: ["steam"]);
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.platform_sdk_adr_missing");
        TestAssert.True(
            !report.Issues.Any(issue => issue.Code == "gf.build.preflight.package_target_missing" && issue.Context.Values.Contains("steam")),
            "Unapproved Platform SDK must fail at ADR gate before requiring local SDK files.");
    }

    public static void ReleaseDiagnosticsPolicyBlocksDebugSurfacesAndRedactsContext()
    {
        using var temp = new TempProject();
        var profile = ReleaseProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile, allowReleaseAuthoritative: true);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var report = new BuildPreflightService().Validate(
            profile,
            Options(
                temp.Root,
                releaseDebugUiEnabled: true,
                releaseRemoteDebuggerEnabled: true,
                releaseVerboseDiagnosticsEnabled: true,
                diagnosticContext: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["local_log_path"] = "/Users/example/.secrets/build.log",
                    ["auth_token"] = "token=release-secret"
                }));

        TestAssert.Equal(BuildPreflightStatus.Blocked, report.Status);
        RequireIssue(report, "gf.build.preflight.release_debug_ui_enabled");
        RequireIssue(report, "gf.build.preflight.release_remote_debugger_enabled");
        RequireIssue(report, "gf.build.preflight.release_verbose_diagnostics_enabled");
        RequireIssue(report, "gf.build.preflight.release_diagnostic_context_unsafe");

        var issueText = string.Join("|", report.Issues.SelectMany(issue =>
            new[] { issue.Message, issue.Action }.Concat(issue.Context.Values)));
        TestAssert.True(issueText.Contains(BuildProfileValidator.Redacted, StringComparison.Ordinal), "Unsafe release context should be redacted.");
        TestAssert.True(!issueText.Contains("/Users/example", StringComparison.Ordinal), "Unsafe local paths must not leak.");
        TestAssert.True(!issueText.Contains("release-secret", StringComparison.Ordinal), "Unsafe tokens must not leak.");
    }

    public static void ReleaseDiagnosticsInspectMcpRuntimeAutoloadInsteadOfTrustingOptionFlags()
    {
        using var temp = new TempProject();
        var profile = ReleaseProfile();
        SeedProject(temp.Root);
        SeedGeneratedConfig(temp.Root);
        SeedBuildInfo(temp.Root, profile, allowReleaseAuthoritative: true);
        WriteManifest(temp.Root);
        WriteLock(temp.Root);

        var noAutoloadOrReleaseFilter = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(noAutoloadOrReleaseFilter, "gf.build.preflight.release_mcp_export_filter_missing");

        File.WriteAllText(
            Path.Combine(temp.Root, "project.godot"),
            "[autoload]\nMCPRuntime=\"*res://addons/godot_mcp/runtime/mcp_runtime.gd\"\n");
        var ungated = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.Equal(BuildPreflightStatus.Blocked, ungated.Status);
        RequireIssue(ungated, "gf.build.preflight.release_remote_debugger_enabled");
        var remoteIssue = ungated.Issues.Single(issue =>
            issue.Code == "gf.build.preflight.release_remote_debugger_enabled");
        TestAssert.Equal("MCPRuntime", remoteIssue.Context["autoload_name"]);
        TestAssert.Equal(
            "res://addons/godot_mcp/runtime/mcp_runtime.gd",
            remoteIssue.Context["actual_path"]);

        File.WriteAllText(
            Path.Combine(temp.Root, "project.godot"),
            "[autoload]\nMCPRuntime=\"*res://addons/game_framework/runtime/mcp_runtime_release_gate.gd\"\n");
        var missingGate = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(missingGate, "gf.build.preflight.release_mcp_gate_missing");

        var gatePath = Path.Combine(temp.Root, "addons", "game_framework", "runtime", "mcp_runtime_release_gate.gd");
        Directory.CreateDirectory(Path.GetDirectoryName(gatePath)!);
        File.Copy(
            Path.Combine(TestRepository.FindRepositoryRoot(), "addons", "game_framework", "runtime", "mcp_runtime_release_gate.gd"),
            gatePath);
        var missingExportFilter = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(missingExportFilter, "gf.build.preflight.release_mcp_export_filter_missing");

        File.WriteAllText(
            Path.Combine(temp.Root, "export_presets.cfg"),
            "[preset.0]\nname=\"macOS Debug Preflight\"\nplatform=\"macOS\"\nexclude_filter=\"\"\n" +
            "[preset.1]\nname=\"macOS Release Preflight\"\nplatform=\"macOS\"\nexclude_filter=\"addons/godot_mcp/**\"\n");
        var gated = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));

        TestAssert.True(
            !gated.Issues.Any(issue => issue.Code.StartsWith("gf.build.preflight.release_mcp_", StringComparison.Ordinal) ||
                                       issue.Code == "gf.build.preflight.release_remote_debugger_enabled"),
            "The approved tracked gate and export exclusion should satisfy the MCP Release boundary.");

        File.WriteAllText(
            Path.Combine(temp.Root, "export_presets.cfg"),
            "[preset.0]\nname=\"macOS Debug Preflight\"\nplatform=\"macOS\"\n" +
            "exclude_filter=\"addons/godot_mcp/**\"\nexclude_filter=\"addons/godot_mcp/**\"\n" +
            "[preset.1]\nname=\"macOS Release Preflight\"\nplatform=\"macOS\"\n");
        var duplicateFilterMask = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(duplicateFilterMask, "gf.build.preflight.release_mcp_export_filter_missing");

        File.WriteAllText(
            Path.Combine(temp.Root, "export_presets.cfg"),
            "[preset.0]\nname=\"macOS Release Preflight\"\nplatform=\"macOS\"\n" +
            "exclude_filter=\"xaddons/godot_mcp/**\"\n");
        var substringFilterMask = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(substringFilterMask, "gf.build.preflight.release_mcp_export_filter_missing");

        File.WriteAllText(
            Path.Combine(temp.Root, "export_presets.cfg"),
            "[preset.0]\nname=\"macOS Release Preflight\"\nplatform=\"macOS\"\nexclude_filter=\"addons/godot_mcp/**\"\n");

        File.WriteAllText(
            gatePath,
            "extends Node\nconst RELEASE_GATE_CONTRACT := \"gf.mcp.release-gate.v1\"\nfunc _enter_tree():\n\tprocess_mode = Node.PROCESS_MODE_DISABLED\n\tset_process(false)\nfunc _ready():\n\tif not OS.is_debug_build():\n\t\tpass\n\tload(MCP_RUNTIME_SCRIPT_PATH)\n");
        var tamperedGate = new BuildPreflightService().Validate(profile, PassingOptions(temp.Root));
        RequireIssue(tamperedGate, "gf.build.preflight.release_mcp_gate_invalid");
    }

    public static void EvidenceDocumentsPreflightBoundariesAndStoryStatus()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, "ccgs-data/production/qa/evidence/gf-build-preflight-validation.md"));
        var story = File.ReadAllText(Path.Combine(root, "ccgs-data/production/epics/gf-build-release-profile-export-evidence/story-003-build-preflight-validation.md"));
        var epic = File.ReadAllText(Path.Combine(root, "ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md"));
        var source = File.ReadAllText(Path.Combine(root, "src/GameFrameworkManager.Core/Services/BuildPreflightService.cs"));

        RequireContains(evidence, "GF-BUILD Preflight Validation Evidence", "Evidence should name Story 003 scope.");
        RequireContains(evidence, "PASS - BUILD PREFLIGHT VALIDATION IMPLEMENTED", "Evidence should record the implemented verdict.");
        RequireContains(evidence, "pass / warning / blocker / not-run", "Evidence should document local tool status boundaries.");
        RequireContains(evidence, "Build-info schema type safety", "Evidence should document build-info type validation.");
        RequireContains(evidence, "Manifest and lock path safety", "Evidence should document manifest/lock path safety.");
        RequireContains(evidence, "Lock file alone is not accepted as proof", "Evidence should document manifest/lock/file proof boundary.");
        RequireContains(evidence, "Platform SDK", "Evidence should document Platform SDK ADR gate.");
        RequireContains(story, "tests/integration/tools/BuildPreflightValidationTests.cs", "Story should cite the integration tests.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-build-preflight-validation.md", "Story should cite the evidence file.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story evidence status should be updated after implementation.");
        RequireContains(epic, "| 003 | [Build Preflight Validation](story-003-build-preflight-validation.md) | Integration | Complete |", "Epic should mirror Story 003 completed status after story-done.");
        TestAssert.True(!source.Contains("GodotSharp", StringComparison.Ordinal), "GF-BUILD preflight should not depend on GodotSharp.");
        TestAssert.True(!source.Contains("FairyGUI", StringComparison.Ordinal), "GF-BUILD preflight should not depend on UI middleware.");
    }

    private static BuildProfile LocalProfile(
        IReadOnlyList<string>? selectedOptionalPackages = null,
        IReadOnlyList<string>? selectedPlatformSdkPackages = null)
    {
        return new BuildProfile
        {
            ProfileId = "local-dev",
            TargetPlatform = "editor",
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = selectedOptionalPackages ?? [],
            SelectedPlatformSdkPackages = selectedPlatformSdkPackages ?? [],
            AppVersion = "1.2.3",
            BuildNumber = "20260706",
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

    private static BuildPreflightOptions PassingOptions(string root)
    {
        return Options(root);
    }

    private static BuildPreflightOptions Options(
        string root,
        BuildToolAvailability? godot = null,
        BuildToolAvailability? dotNet = null,
        bool releaseDebugUiEnabled = false,
        bool releaseRemoteDebuggerEnabled = false,
        bool releaseVerboseDiagnosticsEnabled = false,
        IReadOnlyList<string>? manifestPaths = null,
        string? lockFilePath = null,
        IReadOnlyDictionary<string, string>? diagnosticContext = null)
    {
        return new BuildPreflightOptions
        {
            RepositoryRoot = root,
            Godot = godot ?? BuildToolAvailability.Available("godot", "4.7", "4.7.stable.mono", "Godot"),
            DotNet = dotNet ?? BuildToolAvailability.Available("dotnet", "8.0", "8.0.100", "dotnet"),
            ManifestPaths = manifestPaths ?? BuildPreflightOptions.DefaultManifestPaths,
            LockFilePath = lockFilePath ?? "framework.addons.lock.json",
            ReleaseDebugUiEnabled = releaseDebugUiEnabled,
            ReleaseRemoteDebuggerEnabled = releaseRemoteDebuggerEnabled,
            ReleaseVerboseDiagnosticsEnabled = releaseVerboseDiagnosticsEnabled,
            DiagnosticContext = diagnosticContext ?? new Dictionary<string, string>(StringComparer.Ordinal)
        };
    }

    private static void SeedProject(string root, string enabledPluginPath = "")
    {
        File.WriteAllText(
            Path.Combine(root, "GameFramework-at-Godot.csproj"),
            "<Project Sdk=\"Godot.NET.Sdk/4.7.0\"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>");
        File.WriteAllText(
            Path.Combine(root, "project.godot"),
            string.IsNullOrWhiteSpace(enabledPluginPath)
                ? "[application]\nconfig/name=\"Preflight Test\"\n"
                : "[editor_plugins]\nenabled=PackedStringArray(\"" + enabledPluginPath + "\")\n");
    }

    private static void SeedGeneratedConfig(string root)
    {
        foreach (var relativePath in BuildPreflightOptions.DefaultRequiredGeneratedConfigPaths)
        {
            var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "generated");
        }
    }

    private static void SeedBuildInfo(
        string root,
        BuildProfile profile,
        bool allowReleaseAuthoritative = false)
    {
        var result = new BuildInfoGenerator().Generate(
            profile,
            new BuildInfoGenerationOptions
            {
                RepositoryRoot = root,
                FrameworkVersion = "0.2.0-framework",
                ConfigBuildId = "config-20260706",
                AllowReleaseAuthoritative = allowReleaseAuthoritative
            });
        TestAssert.True(result.Succeeded, "Build-info generation should succeed for preflight test setup: " + string.Join(",", result.Issues.Select(issue => issue.Code)));
    }

    private static string BuildInfoPath(string root)
    {
        return Path.Combine(root, BuildInfoGenerationOptions.DefaultOutputPath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static AddonEntry InstallableAddon(string id, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = "optional",
            Version = "1111111111111111111111111111111111111111",
            Kind = "godot_addon",
            SourceKind = "zip",
            SourceUrl = "https://example.com/" + id + "-1111111111111111111111111111111111111111.zip",
            TargetPath = targetPath,
            ArchiveSubdir = targetPath,
            EnablePlugin = true,
            PluginName = id,
            Description = "Test addon."
        };
    }

    private static AddonEntry ManualAddon(string id, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = "optional",
            Version = "manual",
            Kind = "godot_addon",
            SourceKind = "manual",
            SourceUrl = "",
            TargetPath = targetPath,
            ArchiveSubdir = "",
            EnablePlugin = true,
            PluginName = id,
            Description = "Manual test addon."
        };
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

    private static void RequireCheck(BuildPreflightReport report, string checkId, BuildPreflightStatus expectedStatus)
    {
        var check = report.Checks.FirstOrDefault(check => check.CheckId == checkId);
        TestAssert.True(check is not null, "Expected check to exist: " + checkId);
        TestAssert.Equal(expectedStatus, check!.Status);
    }

    private static void RequireIssue(BuildPreflightReport report, string code)
    {
        TestAssert.True(report.Issues.Any(issue => issue.Code == code), "Expected issue code: " + code);
    }

    private static string DescribeIssues(BuildPreflightReport report)
    {
        return string.Join(" | ", report.Issues.Select(issue => issue.Code + ":" + string.Join(",", issue.Context.Select(pair => pair.Key + "=" + pair.Value))));
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }
}
