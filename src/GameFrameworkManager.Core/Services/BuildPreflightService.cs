using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Runs deterministic GF-BUILD preflight checks before export without invoking Godot export or platform SDK APIs.
/// </summary>
public sealed class BuildPreflightService
{
    private const string CheckProfile = "gf.build.preflight.profile";
    private const string CheckBuildInfo = "gf.build.preflight.build_info";
    private const string CheckToolchain = "gf.build.preflight.toolchain";
    private const string CheckGeneratedConfig = "gf.build.preflight.generated_config";
    private const string CheckPackages = "gf.build.preflight.packages";
    private const string CheckPlatformSdk = "gf.build.preflight.platform_sdk";
    private const string CheckReleaseDiagnostics = "gf.build.preflight.release_diagnostics";
    private const string ApprovedMcpRuntimeReleaseGatePath = "res://addons/game_framework/runtime/mcp_runtime_release_gate.gd";
    private const string ApprovedMcpRuntimeReleaseGateContract = "gf.mcp.release-gate.v1";
    private const string ApprovedMcpRuntimeReleaseGateSha256 = "8d7ee0bae8c3aeac475ed9673bfa2c786a3d1a5d88189a9909af9c7d47ddcead";
    private const string McpRuntimeExportExcludeFilter = "addons/godot_mcp/**";
    private const string NoActionRequired = "No action required.";

    private static readonly IReadOnlyList<string> RequiredBuildInfoFields =
    [
        "schema_version",
        "framework_version",
        "app_version",
        "build_id",
        "build_number",
        "config_build_id",
        "resource_manifest_version",
        "channel",
        "environment",
        "platform",
        "build_mode",
        "is_placeholder",
        "release_authoritative"
    ];

    private static readonly IReadOnlySet<string> SafeBuildInfoFieldNames = new HashSet<string>(
        RequiredBuildInfoFields,
        StringComparer.Ordinal);

    private static readonly IReadOnlyList<string> RequiredBuildInfoStringFields =
    [
        "framework_version",
        "app_version",
        "build_id",
        "config_build_id",
        "resource_manifest_version",
        "channel",
        "environment",
        "platform",
        "build_mode"
    ];

    private static readonly IReadOnlyList<string> RequiredBuildInfoBooleanFields =
    [
        "is_placeholder",
        "release_authoritative"
    ];

    private readonly BuildProfileValidator _profileValidator;
    private readonly ManifestService _manifestService;
    private readonly LockFileService _lockFileService;

    /// <summary>Creates the default preflight service.</summary>
    public BuildPreflightService()
        : this(new BuildProfileValidator(), new ManifestService(), new LockFileService())
    {
    }

    /// <summary>Creates a preflight service with explicit dependencies for tests.</summary>
    public BuildPreflightService(
        BuildProfileValidator profileValidator,
        ManifestService manifestService,
        LockFileService lockFileService)
    {
        _profileValidator = profileValidator;
        _manifestService = manifestService;
        _lockFileService = lockFileService;
    }

    /// <summary>Runs all GF-BUILD preflight checks and returns a deterministic redacted report.</summary>
    public BuildPreflightReport Validate(BuildProfile profile, BuildPreflightOptions options)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);

        var repositoryRoot = string.IsNullOrWhiteSpace(options.RepositoryRoot)
            ? Directory.GetCurrentDirectory()
            : Path.GetFullPath(options.RepositoryRoot);

        var checks = new List<BuildPreflightCheckResult>
        {
            ValidateProfile(profile),
            ValidateBuildInfo(repositoryRoot, profile, options),
            ValidateToolchain(repositoryRoot, options),
            ValidateGeneratedConfig(repositoryRoot, options),
            ValidateSelectedPackages(repositoryRoot, profile, options),
            ValidatePlatformSdkAdrGate(profile, options),
            ValidateReleaseDiagnostics(repositoryRoot, profile, options)
        };

        return BuildPreflightReport.FromChecks(checks);
    }

    private BuildPreflightCheckResult ValidateProfile(BuildProfile profile)
    {
        var report = _profileValidator.Validate(profile);
        var issues = report.Issues
            .Select(issue => Issue(
                CheckProfile,
                issue.Code,
                issue.Severity == BuildProfileIssueSeverity.Blocking
                    ? BuildPreflightIssueSeverity.Blocking
                    : BuildPreflightIssueSeverity.Warning,
                issue.Message,
                issue.Action,
                issue.Context))
            .ToList();

        return Check(
            CheckProfile,
            "Build profile schema",
            StatusFromIssues(issues),
            issues.Count == 0 ? "Build profile schema is valid." : "Build profile schema produced diagnostics.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["profile_id"] = Sanitize(profile.ProfileId),
                ["target_platform"] = Sanitize(profile.TargetPlatform),
                ["build_mode"] = Sanitize(profile.BuildMode)
            },
            issues);
    }

    private BuildPreflightCheckResult ValidateBuildInfo(
        string repositoryRoot,
        BuildProfile profile,
        BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        if (!TryResolveInside(repositoryRoot, options.BuildInfoPath, CheckBuildInfo, issues, out var buildInfoPath))
        {
            return Check(
                CheckBuildInfo,
                "GF-VERSION build-info readiness",
                BuildPreflightStatus.Blocked,
                "Build-info path is unsafe.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["build_info_path"] = Sanitize(options.BuildInfoPath)
                },
                issues);
        }

        if (!File.Exists(buildInfoPath))
        {
            issues.Add(Issue(
                CheckBuildInfo,
                "gf.build.preflight.build_info_missing",
                BuildPreflightIssueSeverity.Blocking,
                "Generated build-info.json is missing.",
                "Run the GF-BUILD metadata generation stage before export preflight.",
                RelContext("build_info_path", options.BuildInfoPath)));
            return Check(CheckBuildInfo, "GF-VERSION build-info readiness", BuildPreflightStatus.Blocked, "Build-info artifact is missing.", RelContext("build_info_path", options.BuildInfoPath), issues);
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(buildInfoPath));
        }
        catch (JsonException)
        {
            issues.Add(Issue(
                CheckBuildInfo,
                "gf.build.preflight.build_info_invalid_json",
                BuildPreflightIssueSeverity.Blocking,
                "Generated build-info.json is malformed.",
                "Regenerate build-info.json through GF-BUILD metadata generation.",
                RelContext("build_info_path", options.BuildInfoPath)));
            return Check(CheckBuildInfo, "GF-VERSION build-info readiness", BuildPreflightStatus.Blocked, "Build-info artifact is invalid.", RelContext("build_info_path", options.BuildInfoPath), issues);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                issues.Add(Issue(
                    CheckBuildInfo,
                    "gf.build.preflight.build_info_invalid_schema",
                    BuildPreflightIssueSeverity.Blocking,
                    "Generated build-info.json root must be an object.",
                    "Regenerate build-info.json through GF-BUILD metadata generation.",
                    RelContext("build_info_path", options.BuildInfoPath)));
            }
            else
            {
                var root = document.RootElement;
                ValidateBuildInfoSchema(root, profile, options, issues);
                ScanUnsafeJsonValues(CheckBuildInfo, root, "build_info", issues);
            }
        }

        return Check(
            CheckBuildInfo,
            "GF-VERSION build-info readiness",
            StatusFromIssues(issues),
            issues.Count == 0 ? "Build-info artifact is present and matches the selected profile." : "Build-info artifact needs repair before export.",
            RelContext("build_info_path", options.BuildInfoPath),
            issues);
    }

    private void ValidateBuildInfoSchema(
        JsonElement root,
        BuildProfile profile,
        BuildPreflightOptions options,
        List<BuildPreflightIssue> issues)
    {
        foreach (var field in RequiredBuildInfoFields)
        {
            if (!root.TryGetProperty(field, out _))
            {
                issues.Add(Issue(
                    CheckBuildInfo,
                    "gf.build.preflight.build_info_missing_field",
                    BuildPreflightIssueSeverity.Blocking,
                    "Generated build-info.json is missing a required GF-VERSION field.",
                    "Regenerate build-info.json using the current GF-BUILD metadata schema.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["field_name"] = field
                    }));
                }
        }

        ValidateBuildInfoFieldTypes(root, issues);

        if (root.TryGetProperty("schema_version", out var schemaVersion) &&
            (!schemaVersion.TryGetInt32(out var version) || version != BuildInfoGenerationOptions.CurrentSchemaVersion))
        {
            issues.Add(Issue(
                CheckBuildInfo,
                "gf.build.preflight.build_info_schema_mismatch",
                BuildPreflightIssueSeverity.Blocking,
                "Generated build-info.json schema version is unsupported.",
                "Regenerate build-info.json with the current GF-BUILD metadata generator.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["expected_schema_version"] = BuildInfoGenerationOptions.CurrentSchemaVersion.ToString(),
                    ["actual_schema_version"] = Sanitize(schemaVersion.ToString())
                }));
        }

        RequireBuildInfoValue(root, "app_version", profile.AppVersion, issues);
        RequireBuildInfoValue(root, "resource_manifest_version", profile.ResourceManifestVersion, issues);
        RequireBuildInfoValue(root, "channel", profile.Channel, issues);
        RequireBuildInfoValue(root, "environment", profile.Environment, issues);
        RequireBuildInfoValue(root, "platform", profile.TargetPlatform, issues);
        RequireBuildInfoValue(root, "build_mode", profile.BuildMode, issues);

        if (profile.BuildMode.Equals("release", StringComparison.OrdinalIgnoreCase) &&
            root.TryGetProperty("release_authoritative", out var releaseAuthoritative) &&
            releaseAuthoritative.ValueKind == JsonValueKind.False)
        {
            issues.Add(Issue(
                CheckBuildInfo,
                "gf.build.preflight.release_build_info_not_authoritative",
                BuildPreflightIssueSeverity.Blocking,
                "Release profile is using non-authoritative build metadata.",
                "Regenerate build-info.json with explicit release-authoritative GF-BUILD options after preflight passes.",
                RelContext("build_info_path", options.BuildInfoPath)));
        }
    }

    private void ValidateBuildInfoFieldTypes(JsonElement root, List<BuildPreflightIssue> issues)
    {
        foreach (var fieldName in RequiredBuildInfoStringFields)
        {
            RequireBuildInfoFieldType(root, fieldName, "string", element => element.ValueKind == JsonValueKind.String, issues);
        }

        RequireBuildInfoFieldType(root, "schema_version", "integer", element => element.TryGetInt32(out _), issues);
        RequireBuildInfoFieldType(
            root,
            "build_number",
            "integer or null",
            element => element.ValueKind == JsonValueKind.Null || element.TryGetInt32(out _),
            issues);

        foreach (var fieldName in RequiredBuildInfoBooleanFields)
        {
            RequireBuildInfoFieldType(root, fieldName, "boolean", IsBooleanJsonValue, issues);
        }
    }

    private static void RequireBuildInfoFieldType(
        JsonElement root,
        string fieldName,
        string expectedType,
        Func<JsonElement, bool> matches,
        List<BuildPreflightIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var element) || matches(element))
        {
            return;
        }

        issues.Add(Issue(
            CheckBuildInfo,
            "gf.build.preflight.build_info_invalid_field_type",
            BuildPreflightIssueSeverity.Blocking,
            "Generated build-info.json contains a field with an invalid type.",
            "Regenerate build-info.json using the current GF-BUILD metadata schema.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["field_name"] = fieldName,
                ["expected_type"] = expectedType,
                ["actual_type"] = element.ValueKind.ToString()
            }));
    }

    private static bool IsBooleanJsonValue(JsonElement element)
    {
        return element.ValueKind is JsonValueKind.True or JsonValueKind.False;
    }

    private static void RequireBuildInfoValue(
        JsonElement root,
        string fieldName,
        string expected,
        List<BuildPreflightIssue> issues)
    {
        if (!root.TryGetProperty(fieldName, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var actual = element.GetString() ?? string.Empty;
        if (!actual.Equals(expected, StringComparison.Ordinal))
        {
            issues.Add(Issue(
                CheckBuildInfo,
                "gf.build.preflight.build_info_profile_mismatch",
                BuildPreflightIssueSeverity.Blocking,
                "Generated build-info.json does not match the selected build profile.",
                "Regenerate build-info.json for the selected GF-BUILD profile before export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["field_name"] = fieldName,
                    ["expected_value"] = Sanitize(expected),
                    ["actual_value"] = Sanitize(actual)
                }));
        }
    }

    private BuildPreflightCheckResult ValidateToolchain(string repositoryRoot, BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        if (TryResolveInside(repositoryRoot, options.ProjectFilePath, CheckToolchain, issues, out var projectFilePath))
        {
            if (!File.Exists(projectFilePath))
            {
                issues.Add(Issue(
                    CheckToolchain,
                    "gf.build.preflight.project_file_missing",
                    BuildPreflightIssueSeverity.Blocking,
                    "Godot C# project file is missing.",
                    "Restore GameFramework-at-Godot.csproj before running build preflight.",
                    RelContext("project_file_path", options.ProjectFilePath)));
            }
            else
            {
                var projectText = File.ReadAllText(projectFilePath);
                if (!projectText.Contains("Godot.NET.Sdk/4.7.0", StringComparison.Ordinal))
                {
                    issues.Add(Issue(
                        CheckToolchain,
                        "gf.build.preflight.godot_sdk_mismatch",
                        BuildPreflightIssueSeverity.Blocking,
                        "Godot .NET SDK baseline does not match Godot 4.7.",
                        "Pin the root Godot C# project to Godot.NET.Sdk/4.7.0.",
                        RelContext("project_file_path", options.ProjectFilePath)));
                }

                if (!projectText.Contains("<TargetFramework>net8.0</TargetFramework>", StringComparison.Ordinal))
                {
                    issues.Add(Issue(
                        CheckToolchain,
                        "gf.build.preflight.dotnet_target_missing",
                        BuildPreflightIssueSeverity.Blocking,
                        "Root project does not expose the expected net8.0 baseline.",
                        "Restore the net8.0 target framework for desktop/editor GF-BUILD validation.",
                        RelContext("project_file_path", options.ProjectFilePath)));
                }
            }
        }

        AddToolAvailabilityIssue(options.Godot, issues);
        AddToolAvailabilityIssue(options.DotNet, issues);

        var status = issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Blocking)
            ? BuildPreflightStatus.Blocked
            : issues.Any(issue => issue.Code == "gf.build.preflight.tool_not_run")
                ? BuildPreflightStatus.NotRun
                : issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Warning)
                    ? BuildPreflightStatus.Warning
                    : BuildPreflightStatus.Passed;

        return Check(
            CheckToolchain,
            "Godot 4.7 and .NET SDK readiness",
            status,
            status == BuildPreflightStatus.Passed
                ? "Toolchain evidence is available and project baseline matches."
                : "Toolchain readiness has missing, mismatched, or not-run evidence.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["project_file_path"] = Sanitize(options.ProjectFilePath),
                ["godot_status"] = options.Godot.Status.ToString(),
                ["dotnet_status"] = options.DotNet.Status.ToString()
            },
            issues);
    }

    private static void AddToolAvailabilityIssue(BuildToolAvailability tool, List<BuildPreflightIssue> issues)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["tool_id"] = Sanitize(tool.ToolId),
            ["required_version"] = Sanitize(tool.RequiredVersion),
            ["actual_version"] = Sanitize(tool.ActualVersion),
            ["executable_path"] = Sanitize(tool.ExecutablePath),
            ["message"] = Sanitize(tool.Message)
        };

        switch (tool.Status)
        {
            case BuildToolAvailabilityStatus.Available:
                break;
            case BuildToolAvailabilityStatus.NotRun:
                issues.Add(Issue(
                    CheckToolchain,
                    "gf.build.preflight.tool_not_run",
                    BuildPreflightIssueSeverity.Warning,
                    "Required local tool probe did not run.",
                    "Run the documented Godot/.NET probe command before treating export readiness as final.",
                    context));
                break;
            case BuildToolAvailabilityStatus.Missing:
                issues.Add(Issue(
                    CheckToolchain,
                    "gf.build.preflight.tool_missing",
                    BuildPreflightIssueSeverity.Blocking,
                    "Required local tool is missing.",
                    "Install or configure the required tool path before export preflight can pass.",
                    context));
                break;
            case BuildToolAvailabilityStatus.VersionMismatch:
                issues.Add(Issue(
                    CheckToolchain,
                    "gf.build.preflight.tool_version_mismatch",
                    BuildPreflightIssueSeverity.Blocking,
                    "Required local tool version does not match the baseline.",
                    "Use the pinned Godot/.NET version for this framework before export.",
                    context));
                break;
        }
    }

    private BuildPreflightCheckResult ValidateGeneratedConfig(string repositoryRoot, BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        foreach (var relativePath in options.RequiredGeneratedConfigPaths.Order(StringComparer.Ordinal))
        {
            if (!TryResolveInside(repositoryRoot, relativePath, CheckGeneratedConfig, issues, out var fullPath))
            {
                continue;
            }

            if (!File.Exists(fullPath))
            {
                issues.Add(Issue(
                    CheckGeneratedConfig,
                    "gf.build.preflight.generated_config_missing",
                    BuildPreflightIssueSeverity.Blocking,
                    "Required generated config artifact is missing.",
                    "Run Luban/config generation before export preflight. This preflight does not regenerate config.",
                    RelContext("config_path", relativePath)));
                continue;
            }

            if (new FileInfo(fullPath).Length == 0)
            {
                issues.Add(Issue(
                    CheckGeneratedConfig,
                    "gf.build.preflight.generated_config_empty",
                    BuildPreflightIssueSeverity.Blocking,
                    "Required generated config artifact is empty.",
                    "Regenerate Luban/config output before export preflight.",
                    RelContext("config_path", relativePath)));
            }
        }

        return Check(
            CheckGeneratedConfig,
            "Generated config and Luban output readiness",
            StatusFromIssues(issues),
            issues.Count == 0 ? "Required generated config artifacts are present." : "Generated config artifacts are missing or invalid.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["required_count"] = options.RequiredGeneratedConfigPaths.Count.ToString()
            },
            issues);
    }

    private BuildPreflightCheckResult ValidateSelectedPackages(
        string repositoryRoot,
        BuildProfile profile,
        BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        var selectedOptionalPackages = profile.SelectedOptionalPackages
            .Where(packageId => !string.IsNullOrWhiteSpace(packageId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var approvedSdkPackages = profile.SelectedPlatformSdkPackages
            .Where(packageId => options.ApprovedPlatformSdkPackages.Contains(packageId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var selectedPackages = selectedOptionalPackages.Concat(approvedSdkPackages).ToList();

        var manifestPaths = new List<string>();
        foreach (var manifestPath in options.ManifestPaths)
        {
            if (TryResolveInside(
                    repositoryRoot,
                    manifestPath,
                    CheckPackages,
                    issues,
                    out var fullManifestPath,
                    "gf.build.preflight.manifest_path_unsafe",
                    "manifest_path"))
            {
                manifestPaths.Add(fullManifestPath);
            }
        }

        if (!TryResolveInside(
                repositoryRoot,
                options.LockFilePath,
                CheckPackages,
                issues,
                out var lockFilePath,
                "gf.build.preflight.lock_path_unsafe",
                "lock_path"))
        {
            return Check(CheckPackages, "Selected package manifest and lock readiness", BuildPreflightStatus.Blocked, "Manifest or lock path is unsafe.", PackageContext(selectedPackages), issues);
        }

        if (issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Blocking))
        {
            return Check(CheckPackages, "Selected package manifest and lock readiness", BuildPreflightStatus.Blocked, "Manifest or lock path is unsafe.", PackageContext(selectedPackages), issues);
        }

        AddonManifest manifest;
        try
        {
            manifest = _manifestService.LoadCombined(manifestPaths.ToArray());
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
        {
            if (ex is InvalidDataException &&
                ex.Message.Contains("unsafe project-relative path", StringComparison.OrdinalIgnoreCase) &&
                ex.Message.Contains("target_path", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(Issue(
                    CheckPackages,
                    "gf.build.preflight.package_target_path_unsafe",
                    BuildPreflightIssueSeverity.Blocking,
                    "A package target path escapes the repository root.",
                    "Use repository-relative target_path values inside the project before selecting packages for export.",
                    PackageContext(selectedPackages)));
            }
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.manifest_invalid",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package manifest state could not be loaded.",
                "Fix framework.addons.json or platform SDK manifests before export preflight.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["message"] = Sanitize(ex.Message)
                }));
            return Check(CheckPackages, "Selected package manifest and lock readiness", BuildPreflightStatus.Blocked, "Manifest loading failed.", PackageContext(selectedPackages), issues);
        }

        LockFile lockFile;
        try
        {
            lockFile = _lockFileService.Load(lockFilePath);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.lock_invalid",
                BuildPreflightIssueSeverity.Blocking,
                "GF-MANIFEST lock file could not be loaded.",
                "Fix or regenerate framework.addons.lock.json before export preflight.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["lock_path"] = Sanitize(options.LockFilePath),
                    ["message"] = Sanitize(ex.Message)
                }));
            return Check(CheckPackages, "Selected package manifest and lock readiness", BuildPreflightStatus.Blocked, "Lock loading failed.", PackageContext(selectedPackages), issues);
        }

        var projectText = ReadProjectSettings(repositoryRoot);
        foreach (var packageId in selectedPackages)
        {
            ValidatePackage(repositoryRoot, manifest, lockFile, projectText, packageId, issues);
        }

        return Check(
            CheckPackages,
            "Selected package manifest and lock readiness",
            StatusFromIssues(issues),
            selectedPackages.Count == 0
                ? "No optional packages require local install proof."
                : "Selected package manifest, lock, and local files were checked.",
            PackageContext(selectedPackages),
            issues);
    }

    private static void ValidatePackage(
        string repositoryRoot,
        AddonManifest manifest,
        LockFile lockFile,
        string projectText,
        string packageId,
        List<BuildPreflightIssue> issues)
    {
        var addon = manifest.Addons.FirstOrDefault(entry => entry.Id.Equals(packageId, StringComparison.OrdinalIgnoreCase));
        if (addon is null)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_manifest_missing",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package is not present in any loaded manifest.",
                "Add the selected package to the approved manifest or remove it from the build profile.",
                PackageIdContext(packageId)));
            return;
        }

        if (addon.SourceKind.Equals("manual", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.manual_package_selected",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package is manual-only and is not reproducible build evidence.",
                "Replace the selected package with a pinned installable source or remove it from the export profile.",
                PackageIdContext(packageId)));
        }
        else if (!addon.IsInstallable)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_not_installable",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package lacks installable source metadata.",
                "Use a pinned zip source with a fixed version before selecting the package for export.",
                PackageIdContext(packageId)));
        }

        var lockEntry = lockFile.Installed.FirstOrDefault(entry => entry.Id.Equals(packageId, StringComparison.OrdinalIgnoreCase));
        if (lockEntry is null)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_lock_missing",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package has no matching lock entry.",
                "Install the selected package through GF-MANIFEST before export preflight.",
                PackageIdContext(packageId)));
            return;
        }

        if (!lockEntry.Version.Equals(addon.Version, StringComparison.Ordinal) ||
            !lockEntry.SourceUrl.Equals(addon.SourceUrl, StringComparison.Ordinal) ||
            !lockEntry.TargetPath.Equals(addon.TargetPath, StringComparison.Ordinal) ||
            lockEntry.Enabled != addon.EnablePlugin)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_lock_drift",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package lock entry does not match the manifest.",
                "Reinstall or refresh the lock file so manifest, lock, and local files agree.",
                PackageIdContext(packageId)));
        }

        string targetPath;
        try
        {
            targetPath = PathSafety.ResolveInside(repositoryRoot, addon.TargetPath);
        }
        catch (InvalidDataException)
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_target_path_unsafe",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package target path escapes the repository root.",
                "Use a repository-relative target_path inside the project before selecting the package for export.",
                PackageIdContext(packageId)));
            return;
        }

        if (!Directory.Exists(targetPath) && !File.Exists(targetPath))
        {
            issues.Add(Issue(
                CheckPackages,
                "gf.build.preflight.package_target_missing",
                BuildPreflightIssueSeverity.Blocking,
                "Selected package lock entry exists but the local target is missing.",
                "Reinstall the package or remove it from the selected build profile.",
                PackageIdContext(packageId)));
            return;
        }

        if (addon.EnablePlugin)
        {
            var pluginConfig = Path.Combine(targetPath, "plugin.cfg");
            if (!File.Exists(pluginConfig))
            {
                issues.Add(Issue(
                    CheckPackages,
                    "gf.build.preflight.package_plugin_cfg_missing",
                    BuildPreflightIssueSeverity.Blocking,
                    "Selected package target is missing plugin.cfg.",
                    "Restore the plugin descriptor or reinstall the selected Godot addon.",
                    PackageIdContext(packageId)));
                return;
            }

            var projectPluginPath = "res://" + addon.TargetPath.TrimEnd('/', '\\') + "/plugin.cfg";
            if (!string.IsNullOrWhiteSpace(projectText) &&
                !projectText.Contains(projectPluginPath, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(Issue(
                    CheckPackages,
                    "gf.build.preflight.package_plugin_not_enabled",
                    BuildPreflightIssueSeverity.Warning,
                    "Selected package plugin descriptor exists but project.godot does not show it as enabled.",
                    "Enable the selected Godot addon in the editor before treating runtime/export evidence as final.",
                    PackageIdContext(packageId)));
            }
        }
    }

    private BuildPreflightCheckResult ValidatePlatformSdkAdrGate(BuildProfile profile, BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        foreach (var packageId in profile.SelectedPlatformSdkPackages
                     .Where(packageId => !string.IsNullOrWhiteSpace(packageId))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!options.ApprovedPlatformSdkPackages.Contains(packageId))
            {
                issues.Add(Issue(
                    CheckPlatformSdk,
                    "gf.build.preflight.platform_sdk_adr_missing",
                    BuildPreflightIssueSeverity.Blocking,
                    "Selected Platform SDK package has no target-platform ADR approval.",
                    "Create and accept a target-platform ADR before validating SDK files or invoking export.",
                    PackageIdContext(packageId)));
            }
        }

        return Check(
            CheckPlatformSdk,
            "Platform SDK ADR gate",
            StatusFromIssues(issues),
            issues.Count == 0
                ? "No unapproved Platform SDK package was selected."
                : "Platform SDK package selection is blocked before local SDK checks.",
            PackageContext(profile.SelectedPlatformSdkPackages),
            issues);
    }

    private BuildPreflightCheckResult ValidateReleaseDiagnostics(
        string repositoryRoot,
        BuildProfile profile,
        BuildPreflightOptions options)
    {
        var issues = new List<BuildPreflightIssue>();
        var isRelease = profile.BuildMode.Equals("release", StringComparison.OrdinalIgnoreCase);
        if (isRelease && options.ReleaseDebugUiEnabled)
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_debug_ui_enabled",
                "Release build mode cannot expose debug UI.",
                "Disable runtime debug UI before release export."));
        }

        if (isRelease && options.ReleaseRemoteDebuggerEnabled)
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_remote_debugger_enabled",
                "Release build mode cannot expose remote debugger channels.",
                "Disable remote debugger channels before release export."));
        }

        if (isRelease && !ReleaseExportPresetExcludesMcpRuntime(repositoryRoot, profile.TargetPlatform))
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_mcp_export_filter_missing",
                "The selected platform has no fail-closed Release export preset for the local MCP runtime bridge.",
                $"Add a {profile.TargetPlatform} Release preset that excludes {McpRuntimeExportExcludeFilter}."));
        }

        if (isRelease &&
            TryReadAutoloadPath(ReadProjectSettings(repositoryRoot), "MCPRuntime", out var mcpRuntimePath))
        {
            if (!string.Equals(mcpRuntimePath, ApprovedMcpRuntimeReleaseGatePath, StringComparison.Ordinal))
            {
                issues.Add(Issue(
                    CheckReleaseDiagnostics,
                    "gf.build.preflight.release_remote_debugger_enabled",
                    BuildPreflightIssueSeverity.Blocking,
                    "Release project settings expose MCPRuntime through a non-approved remote debugger entry.",
                    "Route MCPRuntime through the approved release gate before release export.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["policy"] = "release_diagnostics",
                        ["autoload_name"] = "MCPRuntime",
                        ["expected_path"] = ApprovedMcpRuntimeReleaseGatePath,
                        ["actual_path"] = Sanitize(mcpRuntimePath)
                    }));
            }
            else
            {
                ValidateApprovedMcpRuntimeGate(repositoryRoot, issues);
            }
        }

        if (isRelease && options.ReleaseVerboseDiagnosticsEnabled)
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_verbose_diagnostics_enabled",
                "Release build mode cannot expose verbose diagnostics surfaces.",
                "Switch release diagnostics to the approved minimal redacted profile."));
        }

        foreach (var pair in options.DiagnosticContext.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!BuildProfileValidator.ContainsUnsafeFieldName(pair.Key) &&
                !BuildProfileValidator.ContainsUnsafeValue(pair.Value))
            {
                continue;
            }

            issues.Add(Issue(
                CheckReleaseDiagnostics,
                "gf.build.preflight.release_diagnostic_context_unsafe",
                BuildPreflightIssueSeverity.Blocking,
                "Release diagnostic context contains a secret-like or machine-local value.",
                "Remove credentials, tokens, signing material, and local absolute paths from release diagnostics.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["context_key"] = Sanitize(pair.Key),
                    ["actual_value"] = BuildProfileValidator.Redacted
                }));
        }

        return Check(
            CheckReleaseDiagnostics,
            "Release diagnostics safety policy",
            StatusFromIssues(issues),
            issues.Count == 0 ? "Release diagnostics policy is satisfied." : "Release diagnostics policy blocked the profile.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["build_mode"] = Sanitize(profile.BuildMode)
            },
            issues);
    }

    private static BuildPreflightIssue ReleasePolicyIssue(string code, string message, string action)
    {
        return Issue(
            CheckReleaseDiagnostics,
            code,
            BuildPreflightIssueSeverity.Blocking,
            message,
            action,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["policy"] = "release_diagnostics"
            });
    }

    private static void ValidateApprovedMcpRuntimeGate(
        string repositoryRoot,
        ICollection<BuildPreflightIssue> issues)
    {
        var gatePath = Path.Combine(
            repositoryRoot,
            ApprovedMcpRuntimeReleaseGatePath["res://".Length..].Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(gatePath))
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_mcp_gate_missing",
                "The approved MCP runtime Release gate file is missing.",
                "Restore the tracked Release gate before export."));
            return;
        }

        var source = File.ReadAllText(gatePath).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        if (!HasApprovedMcpRuntimeGateContract(source))
        {
            issues.Add(ReleasePolicyIssue(
                "gf.build.preflight.release_mcp_gate_invalid",
                "The MCP runtime Release gate does not match the approved fail-closed contract.",
                "Restore or review the tracked Release gate before export."));
        }

    }

    private static bool HasApprovedMcpRuntimeGateContract(string source)
    {
        var sourceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant();
        if (!string.Equals(sourceHash, ApprovedMcpRuntimeReleaseGateSha256, StringComparison.Ordinal))
        {
            return false;
        }

        var readyIndex = source.IndexOf("func _ready()", StringComparison.Ordinal);
        if (readyIndex < 0)
        {
            return false;
        }

        var releaseCheckIndex = source.IndexOf("if not OS.is_debug_build()", readyIndex, StringComparison.Ordinal);
        var vendorLoadIndex = source.IndexOf("load(MCP_RUNTIME_SCRIPT_PATH)", readyIndex, StringComparison.Ordinal);
        return source.Contains(ApprovedMcpRuntimeReleaseGateContract, StringComparison.Ordinal) &&
               source.Contains("func _enter_tree()", StringComparison.Ordinal) &&
               source.Contains("process_mode = Node.PROCESS_MODE_DISABLED", StringComparison.Ordinal) &&
               source.Contains("set_process(false)", StringComparison.Ordinal) &&
               readyIndex >= 0 && releaseCheckIndex > readyIndex && vendorLoadIndex > releaseCheckIndex &&
               !source.Contains("preload(MCP_RUNTIME_SCRIPT_PATH)", StringComparison.Ordinal) &&
               !source.Contains("func _process(", StringComparison.Ordinal) &&
               !source.Contains("func _physics_process(", StringComparison.Ordinal) &&
               !source.Contains("WebSocketPeer", StringComparison.Ordinal) &&
               !source.Contains("connect_to_url", StringComparison.Ordinal);
    }

    private static bool ReleaseExportPresetExcludesMcpRuntime(
        string repositoryRoot,
        string targetPlatform)
    {
        var path = Path.Combine(repositoryRoot, "export_presets.cfg");
        if (!File.Exists(path))
        {
            return false;
        }

        var releasePresets = ParseExportPresetPolicySections(path)
            .Where(section =>
                section.Name.Contains("Release", StringComparison.OrdinalIgnoreCase) &&
                PlatformMatches(section.Platform, targetPlatform))
            .ToArray();
        return releasePresets.Length == 1 &&
               releasePresets[0].ExcludeFilterCount == 1 &&
               HasExactExportFilter(releasePresets[0].ExcludeFilter, McpRuntimeExportExcludeFilter);
    }

    private static bool HasExactExportFilter(string filters, string expectedFilter)
    {
        return filters
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(expectedFilter, StringComparer.Ordinal);
    }

    private static IReadOnlyList<ExportPresetPolicySection> ParseExportPresetPolicySections(string path)
    {
        var sections = new List<ExportPresetPolicySection>();
        ExportPresetPolicySection? current = null;
        foreach (var rawLine in File.ReadAllLines(path))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                current = line.StartsWith("[preset.", StringComparison.Ordinal) &&
                          !line.EndsWith(".options]", StringComparison.Ordinal)
                    ? new ExportPresetPolicySection()
                    : null;
                if (current is not null)
                {
                    sections.Add(current);
                }

                continue;
            }

            if (current is null || !TryReadPresetAssignment(line, out var key, out var value))
            {
                continue;
            }

            switch (key)
            {
                case "name":
                    current.Name = value;
                    break;
                case "platform":
                    current.Platform = value;
                    break;
                case "exclude_filter":
                    current.ExcludeFilter = value;
                    current.ExcludeFilterCount++;
                    break;
            }
        }

        return sections;
    }

    private static bool TryReadPresetAssignment(string line, out string key, out string value)
    {
        key = string.Empty;
        value = string.Empty;
        var separator = line.IndexOf('=', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return false;
        }

        key = line[..separator].Trim();
        value = line[(separator + 1)..].Trim().Trim('"');
        return true;
    }

    private static bool PlatformMatches(string presetPlatform, string targetPlatform)
    {
        var expected = targetPlatform.Trim().ToLowerInvariant() switch
        {
            "windows" => "Windows Desktop",
            "macos" => "macOS",
            "ios" => "iOS",
            "android" => "Android",
            "linux" => "Linux",
            _ => targetPlatform.Trim()
        };
        return string.Equals(presetPlatform, expected, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ExportPresetPolicySection
    {
        public string Name { get; set; } = string.Empty;

        public string Platform { get; set; } = string.Empty;

        public string ExcludeFilter { get; set; } = string.Empty;

        public int ExcludeFilterCount { get; set; }
    }

    private static string ReadProjectSettings(string repositoryRoot)
    {
        var projectPath = Path.Combine(repositoryRoot, "project.godot");
        return File.Exists(projectPath) ? File.ReadAllText(projectPath) : string.Empty;
    }

    private static bool TryReadAutoloadPath(string projectSettings, string autoloadName, out string path)
    {
        path = string.Empty;
        var inAutoloadSection = false;
        foreach (var rawLine in projectSettings.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                inAutoloadSection = line.Equals("[autoload]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inAutoloadSection || line.Length == 0 || line.StartsWith(";", StringComparison.Ordinal))
            {
                continue;
            }

            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0 || !line[..separator].Trim().Equals(autoloadName, StringComparison.Ordinal))
            {
                continue;
            }

            var value = line[(separator + 1)..].Trim().Trim('"');
            path = value.StartsWith('*') ? value[1..] : value;
            return !string.IsNullOrWhiteSpace(path);
        }

        return false;
    }

    private static void ScanUnsafeJsonValues(
        string checkId,
        JsonElement element,
        string fieldPath,
        List<BuildPreflightIssue> issues)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject().OrderBy(property => property.Name, StringComparer.Ordinal))
                {
                    if (BuildProfileValidator.ContainsUnsafeFieldName(property.Name) &&
                        !SafeBuildInfoFieldNames.Contains(property.Name))
                    {
                        issues.Add(Issue(
                            checkId,
                            "gf.build.preflight.unsafe_metadata",
                            BuildPreflightIssueSeverity.Blocking,
                            "Generated metadata contains a secret-like field name.",
                            "Regenerate metadata without secrets, tokens, credentials, signing material, or local paths.",
                            new Dictionary<string, string>(StringComparer.Ordinal)
                            {
                                ["field_name"] = Sanitize(property.Name),
                                ["actual_value"] = BuildProfileValidator.Redacted
                            }));
                    }

                    ScanUnsafeJsonValues(checkId, property.Value, fieldPath + "." + property.Name, issues);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    ScanUnsafeJsonValues(checkId, item, fieldPath + "[" + index + "]", issues);
                    index++;
                }

                break;
            case JsonValueKind.String:
                var value = element.GetString();
                if (BuildProfileValidator.ContainsUnsafeValue(value))
                {
                    issues.Add(Issue(
                        checkId,
                        "gf.build.preflight.unsafe_metadata",
                        BuildPreflightIssueSeverity.Blocking,
                        "Generated metadata contains a secret-like or machine-local value.",
                        "Regenerate metadata without secrets, tokens, credentials, signing material, or local paths.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["field_name"] = Sanitize(fieldPath),
                            ["actual_value"] = BuildProfileValidator.Redacted
                        }));
                }

                break;
        }
    }

    private static bool TryResolveInside(
        string repositoryRoot,
        string relativePath,
        string checkId,
        List<BuildPreflightIssue> issues,
        out string fullPath,
        string issueCode = "gf.build.preflight.unsafe_path",
        string contextKey = "path")
    {
        fullPath = string.Empty;
        try
        {
            fullPath = PathSafety.ResolveInside(repositoryRoot, relativePath);
            return true;
        }
        catch (InvalidDataException)
        {
            issues.Add(Issue(
                checkId,
                issueCode,
                BuildPreflightIssueSeverity.Blocking,
                "Preflight path escapes the repository root.",
                "Use repository-relative paths inside the project root.",
                RelContext(contextKey, relativePath)));
            return false;
        }
    }

    private static BuildPreflightStatus StatusFromIssues(IReadOnlyList<BuildPreflightIssue> issues)
    {
        if (issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Blocking))
        {
            return BuildPreflightStatus.Blocked;
        }

        return issues.Any(issue => issue.Severity == BuildPreflightIssueSeverity.Warning)
            ? BuildPreflightStatus.Warning
            : BuildPreflightStatus.Passed;
    }

    private static BuildPreflightCheckResult Check(
        string checkId,
        string name,
        BuildPreflightStatus status,
        string summary,
        IReadOnlyDictionary<string, string> context,
        IReadOnlyList<BuildPreflightIssue> issues)
    {
        return new BuildPreflightCheckResult
        {
            CheckId = checkId,
            Name = name,
            Status = status,
            Summary = summary,
            Context = context,
            Issues = issues
        };
    }

    private static BuildPreflightIssue Issue(
        string checkId,
        string code,
        BuildPreflightIssueSeverity severity,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildPreflightIssue
        {
            CheckId = checkId,
            Code = code,
            Severity = severity,
            Message = message,
            Action = string.IsNullOrWhiteSpace(action) ? NoActionRequired : action,
            Context = context.ToDictionary(pair => pair.Key, pair => Sanitize(pair.Value), StringComparer.Ordinal)
        };
    }

    private static IReadOnlyDictionary<string, string> RelContext(string key, string value)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [key] = Sanitize(value)
        };
    }

    private static IReadOnlyDictionary<string, string> PackageIdContext(string packageId)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["package_id"] = Sanitize(packageId)
        };
    }

    private static IReadOnlyDictionary<string, string> PackageContext(IEnumerable<string> packageIds)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["selected_packages"] = string.Join(",", packageIds.Order(StringComparer.OrdinalIgnoreCase).Select(Sanitize))
        };
    }

    private static string Sanitize(string? value)
    {
        return BuildProfileValidator.SanitizeDiagnosticValue(value);
    }
}
