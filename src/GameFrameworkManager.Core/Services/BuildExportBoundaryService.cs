using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Validates the deterministic GF-BUILD export boundary before a later command is allowed to invoke Godot export.
/// </summary>
public sealed class BuildExportBoundaryService
{
    private const string CheckProfile = "gf.build.export.profile";
    private const string CheckPreset = "gf.build.export.preset";
    private const string CheckGeneratedArtifacts = "gf.build.export.generated_artifacts";
    private const string CheckPlatformSdk = "gf.build.export.platform_sdk";
    private const string CheckSigning = "gf.build.export.signing";
    private const string CheckInvocation = "gf.build.export.invocation";
    private const string NoActionRequired = "No action required.";

    private static readonly IReadOnlyDictionary<string, string[]> TargetPlatformAliases =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["linux"] = ["Linux"],
            ["macos"] = ["macOS", "Mac OSX"],
            ["windows"] = ["Windows Desktop", "Windows"],
            ["web"] = ["Web"],
            ["android"] = ["Android"],
            ["ios"] = ["iOS"]
        };

    private readonly BuildProfileValidator _profileValidator;
    private readonly ManifestService _manifestService;
    private readonly LockFileService _lockFileService;

    /// <summary>Creates the default export boundary validator.</summary>
    public BuildExportBoundaryService()
        : this(new BuildProfileValidator(), new ManifestService(), new LockFileService())
    {
    }

    /// <summary>Creates an export boundary validator with explicit dependencies for tests.</summary>
    public BuildExportBoundaryService(
        BuildProfileValidator profileValidator,
        ManifestService manifestService,
        LockFileService lockFileService)
    {
        _profileValidator = profileValidator;
        _manifestService = manifestService;
        _lockFileService = lockFileService;
    }

    /// <summary>Runs export boundary validation without invoking Godot export or platform SDK tooling.</summary>
    public BuildExportBoundaryReport Validate(BuildProfile profile, BuildExportBoundaryOptions options)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);

        var repositoryRoot = string.IsNullOrWhiteSpace(options.RepositoryRoot)
            ? Directory.GetCurrentDirectory()
            : Path.GetFullPath(options.RepositoryRoot);

        var presetCheck = ValidateExportPreset(repositoryRoot, profile, options);
        var selectedPreset = presetCheck.Context.TryGetValue("preset_name", out var presetName) &&
                             !string.IsNullOrWhiteSpace(presetName)
            ? ParseExportPresets(repositoryRoot, options).FirstOrDefault(preset =>
                preset.Name.Equals(presetName, StringComparison.Ordinal))
            : null;

        var checks = new List<BuildExportCheckResult>
        {
            ValidateProfile(profile),
            presetCheck,
            ValidateGeneratedArtifacts(repositoryRoot, selectedPreset, options),
            ValidatePlatformSdk(repositoryRoot, profile, options),
            ValidateSigning(profile, options),
            ValidateInvocation(repositoryRoot, options)
        };

        return BuildExportBoundaryReport.FromChecks(checks);
    }

    private BuildExportCheckResult ValidateProfile(BuildProfile profile)
    {
        var report = _profileValidator.Validate(profile);
        var issues = report.Issues
            .Select(issue => Issue(
                CheckProfile,
                issue.Code,
                issue.Severity == BuildProfileIssueSeverity.Blocking
                    ? BuildExportIssueSeverity.Blocking
                    : BuildExportIssueSeverity.Warning,
                issue.Message,
                issue.Action,
                issue.Context))
            .ToList();

        return Check(
            CheckProfile,
            "Build profile export metadata",
            StatusFromIssues(issues),
            issues.Count == 0 ? "Build profile metadata is export-boundary valid." : "Build profile metadata produced export-boundary diagnostics.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["profile_id"] = Sanitize(profile.ProfileId),
                ["target_platform"] = Sanitize(profile.TargetPlatform),
                ["build_mode"] = Sanitize(profile.BuildMode),
                ["signing_profile_id"] = Sanitize(profile.SigningProfileId)
            },
            issues);
    }

    private BuildExportCheckResult ValidateExportPreset(
        string repositoryRoot,
        BuildProfile profile,
        BuildExportBoundaryOptions options)
    {
        var issues = new List<BuildExportIssue>();
        if (!TryResolveInside(
                repositoryRoot,
                options.ExportPresetsPath,
                CheckPreset,
                issues,
                out var presetsPath,
                "gf.build.export.preset_path_unsafe",
                "export_presets_path"))
        {
            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "Export preset path is unsafe.",
                PresetContext(options.ExportPresetsPath, BuildExportPresetStatus.Malformed),
                issues);
        }

        if (!File.Exists(presetsPath))
        {
            issues.Add(Issue(
                CheckPreset,
                "gf.build.export.preset_missing",
                BuildExportIssueSeverity.Blocking,
                "Godot export_presets.cfg is missing.",
                "Create an export preset for the selected target platform before export.",
                RelContext("export_presets_path", options.ExportPresetsPath)));

            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "Export preset file is missing.",
                PresetContext(options.ExportPresetsPath, BuildExportPresetStatus.Missing),
                issues);
        }

        IReadOnlyList<BuildExportPresetDescriptor> presets;
        try
        {
            presets = ParseExportPresets(presetsPath);
        }
        catch (InvalidDataException ex)
        {
            issues.Add(Issue(
                CheckPreset,
                "gf.build.export.preset_malformed",
                BuildExportIssueSeverity.Blocking,
                "Godot export preset file is malformed.",
                "Repair export_presets.cfg in the Godot editor before export boundary validation.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["export_presets_path"] = Sanitize(options.ExportPresetsPath),
                    ["message"] = Sanitize(ex.Message)
                }));

            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "Export preset file is malformed.",
                PresetContext(options.ExportPresetsPath, BuildExportPresetStatus.Malformed),
                issues);
        }

        if (!TargetPlatformAliases.TryGetValue(profile.TargetPlatform, out var aliases))
        {
            issues.Add(Issue(
                CheckPreset,
                "gf.build.export.target_unsupported",
                BuildExportIssueSeverity.Blocking,
                "Build profile target platform is not supported by the current export boundary slice.",
                "Add a target-platform ADR and export boundary alias before selecting this target for export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["target_platform"] = Sanitize(profile.TargetPlatform)
                }));

            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "Target platform is unsupported for export boundary validation.",
                PresetContext(options.ExportPresetsPath, BuildExportPresetStatus.Unsupported),
                issues);
        }

        var selectedPreset = presets.FirstOrDefault(preset =>
            aliases.Any(alias => alias.Equals(preset.Platform, StringComparison.OrdinalIgnoreCase)));
        if (selectedPreset is null)
        {
            issues.Add(Issue(
                CheckPreset,
                "gf.build.export.preset_target_missing",
                BuildExportIssueSeverity.Blocking,
                "No Godot export preset matches the selected target platform.",
                "Create or select a Godot export preset for the target platform before export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["target_platform"] = Sanitize(profile.TargetPlatform),
                    ["available_platforms"] = string.Join(",", presets.Select(preset => preset.Platform).Order(StringComparer.OrdinalIgnoreCase))
                }));

            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "No export preset matches the selected target platform.",
                PresetContext(options.ExportPresetsPath, BuildExportPresetStatus.Missing),
                issues);
        }

        if (!string.IsNullOrWhiteSpace(selectedPreset.ExportPath) &&
            !TryResolveInside(
                repositoryRoot,
                selectedPreset.ExportPath,
                CheckPreset,
                issues,
                out _,
                "gf.build.export.preset_export_path_unsafe",
                "export_path"))
        {
            return Check(
                CheckPreset,
                "Godot export preset metadata",
                BuildExportBoundaryStatus.Blocked,
                "Export preset path escapes the repository root.",
                SelectedPresetContext(options.ExportPresetsPath, selectedPreset, BuildExportPresetStatus.Malformed),
                issues);
        }

        return Check(
            CheckPreset,
            "Godot export preset metadata",
            StatusFromIssues(issues),
            "Matching Godot export preset metadata is present.",
            SelectedPresetContext(options.ExportPresetsPath, selectedPreset, BuildExportPresetStatus.Present),
            issues);
    }

    private BuildExportCheckResult ValidateGeneratedArtifacts(
        string repositoryRoot,
        BuildExportPresetDescriptor? selectedPreset,
        BuildExportBoundaryOptions options)
    {
        var issues = new List<BuildExportIssue>();
        ValidateGeneratedArtifact(
            repositoryRoot,
            options.BuildInfoPath,
            "build_info_path",
            "gf.build.export.build_info_missing",
            "Generated GF-VERSION build-info.json is missing.",
            issues);
        ValidateGeneratedArtifact(
            repositoryRoot,
            options.ResourceManifestPath,
            "resource_manifest_path",
            "gf.build.export.resource_manifest_missing",
            "Generated baseline resource manifest is missing.",
            issues);

        if (selectedPreset is null)
        {
            issues.Add(Issue(
                CheckGeneratedArtifacts,
                "gf.build.export.generated_artifact_inclusion_unproven",
                BuildExportIssueSeverity.Blocking,
                "Generated build-info and resource manifest inclusion cannot be proven without a selected export preset.",
                "Fix export preset validation before proving generated artifact inclusion.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["build_info_path"] = Sanitize(options.BuildInfoPath),
                    ["resource_manifest_path"] = Sanitize(options.ResourceManifestPath)
                }));
        }
        else if (!PresetIncludesGeneratedArtifacts(selectedPreset, options))
        {
            issues.Add(Issue(
                CheckGeneratedArtifacts,
                "gf.build.export.generated_artifact_inclusion_unproven",
                BuildExportIssueSeverity.Blocking,
                "Generated build-info and resource manifest are not proven to be included by the export preset.",
                "Use all_resources export filtering or explicitly include GF generated artifact paths.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["export_filter"] = Sanitize(selectedPreset.ExportFilter),
                    ["include_filter"] = Sanitize(selectedPreset.IncludeFilter),
                    ["build_info_path"] = Sanitize(options.BuildInfoPath),
                    ["resource_manifest_path"] = Sanitize(options.ResourceManifestPath)
                }));
        }

        return Check(
            CheckGeneratedArtifacts,
            "Generated build-info and resource manifest export inclusion",
            StatusFromIssues(issues),
            issues.Count == 0
                ? "Generated GF-BUILD artifacts exist and are included by export metadata."
                : "Generated GF-BUILD artifacts are missing or not proven to be exported.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["build_info_path"] = Sanitize(options.BuildInfoPath),
                ["resource_manifest_path"] = Sanitize(options.ResourceManifestPath),
                ["preset_status"] = selectedPreset is null ? BuildExportPresetStatus.NotRun.ToString() : BuildExportPresetStatus.Present.ToString()
            },
            issues);
    }

    private BuildExportCheckResult ValidatePlatformSdk(
        string repositoryRoot,
        BuildProfile profile,
        BuildExportBoundaryOptions options)
    {
        var issues = new List<BuildExportIssue>();
        var selectedSdkPackages = profile.SelectedPlatformSdkPackages
            .Where(packageId => !string.IsNullOrWhiteSpace(packageId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var approvedSdkPackages = selectedSdkPackages
            .Where(packageId => options.ApprovedPlatformSdkPackages.Contains(packageId))
            .ToList();

        foreach (var packageId in selectedSdkPackages.Except(approvedSdkPackages, StringComparer.OrdinalIgnoreCase))
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_adr_missing",
                BuildExportIssueSeverity.Blocking,
                "Selected Platform SDK package has no target-platform ADR approval.",
                "Create and accept a target-platform ADR before validating SDK files or invoking export.",
                PackageIdContext(packageId)));
        }

        if (approvedSdkPackages.Count > 0)
        {
            ValidateApprovedPlatformSdkPackages(repositoryRoot, approvedSdkPackages, options, issues);
        }

        return Check(
            CheckPlatformSdk,
            "Platform SDK package export boundary",
            StatusFromIssues(issues),
            issues.Count == 0
                ? "No unapproved Platform SDK package blocks the generic export boundary."
                : "Platform SDK package selection produced export blockers.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["selected_platform_sdk_packages"] = string.Join(",", selectedSdkPackages.Select(Sanitize)),
                ["approved_platform_sdk_packages"] = string.Join(",", approvedSdkPackages.Select(Sanitize))
            },
            issues);
    }

    private void ValidateApprovedPlatformSdkPackages(
        string repositoryRoot,
        IReadOnlyList<string> approvedSdkPackages,
        BuildExportBoundaryOptions options,
        List<BuildExportIssue> issues)
    {
        var manifestPaths = new List<string>();
        foreach (var manifestPath in options.ManifestPaths)
        {
            if (TryResolveInside(
                    repositoryRoot,
                    manifestPath,
                    CheckPlatformSdk,
                    issues,
                    out var fullManifestPath,
                    "gf.build.export.platform_sdk_manifest_path_unsafe",
                    "manifest_path"))
            {
                manifestPaths.Add(fullManifestPath);
            }
        }

        if (!TryResolveInside(
                repositoryRoot,
                options.LockFilePath,
                CheckPlatformSdk,
                issues,
                out var lockFilePath,
                "gf.build.export.platform_sdk_lock_path_unsafe",
                "lock_path"))
        {
            return;
        }

        if (issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Blocking))
        {
            return;
        }

        AddonManifest manifest;
        try
        {
            manifest = _manifestService.LoadCombined(manifestPaths.ToArray());
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_manifest_invalid",
                BuildExportIssueSeverity.Blocking,
                "Platform SDK manifest state could not be loaded.",
                "Fix framework addon manifests before selecting Platform SDK packages for export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["message"] = Sanitize(ex.Message)
                }));
            return;
        }

        LockFile lockFile;
        try
        {
            lockFile = _lockFileService.Load(lockFilePath);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_lock_invalid",
                BuildExportIssueSeverity.Blocking,
                "Platform SDK lock file could not be loaded.",
                "Fix or regenerate framework.addons.lock.json before export boundary validation.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["lock_path"] = Sanitize(options.LockFilePath),
                    ["message"] = Sanitize(ex.Message)
                }));
            return;
        }

        foreach (var packageId in approvedSdkPackages)
        {
            ValidateApprovedPlatformSdkPackage(repositoryRoot, manifest, lockFile, packageId, issues);
        }
    }

    private static void ValidateApprovedPlatformSdkPackage(
        string repositoryRoot,
        AddonManifest manifest,
        LockFile lockFile,
        string packageId,
        List<BuildExportIssue> issues)
    {
        var addon = manifest.Addons.FirstOrDefault(entry => entry.Id.Equals(packageId, StringComparison.OrdinalIgnoreCase));
        if (addon is null)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_manifest_missing",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK package is not present in any loaded manifest.",
                "Add the approved SDK package to the manifest or remove it from the build profile.",
                PackageIdContext(packageId)));
            return;
        }

        if (addon.SourceKind.Equals("manual", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_manual_package_selected",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK package is manual-only and is not reproducible export evidence.",
                "Replace the package with a target-platform ADR-approved pinned installable source or remove it from the build profile.",
                PackageIdContext(packageId)));
        }
        else if (!addon.IsInstallable)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_package_not_installable",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK package lacks installable fixed-source metadata.",
                "Use a pinned zip source with a fixed version before selecting the SDK package for export.",
                PackageIdContext(packageId)));
        }

        var lockEntry = lockFile.Installed.FirstOrDefault(entry => entry.Id.Equals(packageId, StringComparison.OrdinalIgnoreCase));
        if (lockEntry is null)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_lock_missing",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK package has no matching lock entry.",
                "Install the approved SDK package through GF-MANIFEST before export.",
                PackageIdContext(packageId)));
            return;
        }

        if (!lockEntry.Version.Equals(addon.Version, StringComparison.Ordinal) ||
            !lockEntry.SourceUrl.Equals(addon.SourceUrl, StringComparison.Ordinal) ||
            !lockEntry.TargetPath.Equals(addon.TargetPath, StringComparison.Ordinal) ||
            lockEntry.Enabled != addon.EnablePlugin)
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_lock_drift",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK lock entry does not match the manifest.",
                "Refresh the lock file so manifest, lock, and local files agree.",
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
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_target_path_unsafe",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK target path escapes the repository root.",
                "Use a repository-relative target_path inside the project.",
                PackageIdContext(packageId)));
            return;
        }

        if (!Directory.Exists(targetPath) && !File.Exists(targetPath))
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_target_missing",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK lock entry exists but local target is missing.",
                "Reinstall the SDK package or remove it from the selected build profile.",
                PackageIdContext(packageId)));
            return;
        }

        if (addon.EnablePlugin && !File.Exists(Path.Combine(targetPath, "plugin.cfg")))
        {
            issues.Add(Issue(
                CheckPlatformSdk,
                "gf.build.export.platform_sdk_plugin_cfg_missing",
                BuildExportIssueSeverity.Blocking,
                "Approved Platform SDK plugin target is missing plugin.cfg.",
                "Restore the plugin descriptor or reinstall the SDK package.",
                PackageIdContext(packageId)));
        }
    }

    private BuildExportCheckResult ValidateSigning(BuildProfile profile, BuildExportBoundaryOptions options)
    {
        var issues = new List<BuildExportIssue>();
        foreach (var pair in options.SigningContext.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!BuildProfileValidator.ContainsUnsafeFieldName(pair.Key) &&
                !BuildProfileValidator.ContainsUnsafeValue(pair.Value))
            {
                continue;
            }

            issues.Add(Issue(
                CheckSigning,
                "gf.build.export.signing_context_unsafe",
                BuildExportIssueSeverity.Blocking,
                "Signing export context contains credentials, signing material, tokens, or machine-local paths.",
                "Commit only signing profile ids; keep credentials and provisioning files in local CI/secret stores.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["context_key"] = Sanitize(pair.Key),
                    ["actual_value"] = BuildProfileValidator.Redacted
                }));
        }

        return Check(
            CheckSigning,
            "Signing profile id safety",
            StatusFromIssues(issues),
            issues.Count == 0
                ? "Signing metadata is limited to profile ids and sanitized non-secret context."
                : "Signing context contains unsafe committed metadata.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["signing_profile_id"] = Sanitize(profile.SigningProfileId),
                ["signing_context_keys"] = string.Join(",", options.SigningContext.Keys.Order(StringComparer.Ordinal).Select(Sanitize))
            },
            issues);
    }

    private BuildExportCheckResult ValidateInvocation(
        string repositoryRoot,
        BuildExportBoundaryOptions options)
    {
        var issues = new List<BuildExportIssue>();
        AddGodotToolIssue(options.Godot, issues);
        AddInvocationIssue(options.ExportInvocation, issues);
        ValidateInvokedExportArtifact(repositoryRoot, options.ExportInvocation, issues);

        var status = issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Blocking)
            ? BuildExportBoundaryStatus.Blocked
            : options.ExportInvocation.Status == BuildExportInvocationStatus.NotRun ||
              options.Godot.Status == BuildToolAvailabilityStatus.NotRun
                ? BuildExportBoundaryStatus.NotRun
                : issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Warning)
                    ? BuildExportBoundaryStatus.Warning
                    : BuildExportBoundaryStatus.Passed;

        return Check(
            CheckInvocation,
            "Godot export invocation evidence",
            status,
            status == BuildExportBoundaryStatus.Passed
                ? "Godot export invocation evidence is available."
                : "Godot export invocation is missing, dry-run-only, skipped, or blocked.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["godot_status"] = options.Godot.Status.ToString(),
                ["invocation_status"] = options.ExportInvocation.Status.ToString(),
                ["invocation_message"] = Sanitize(options.ExportInvocation.Message),
                ["artifact_path"] = Sanitize(options.ExportInvocation.ExportedArtifactPath)
            },
            issues);
    }

    private static void ValidateInvokedExportArtifact(
        string repositoryRoot,
        BuildExportInvocationEvidence evidence,
        List<BuildExportIssue> issues)
    {
        if (evidence.Status != BuildExportInvocationStatus.Invoked)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(evidence.ExportedArtifactPath))
        {
            issues.Add(Issue(
                CheckInvocation,
                "gf.build.export.artifact_path_missing",
                BuildExportIssueSeverity.Blocking,
                "Godot export invocation was recorded but no exported artifact path was captured.",
                "Record the repository-relative exported artifact path before release evidence sign-off.",
                RelContext("artifact_path", evidence.ExportedArtifactPath)));
            return;
        }

        if (TryResolveInside(
                repositoryRoot,
                evidence.ExportedArtifactPath,
                CheckInvocation,
                issues,
                out var artifactPath,
                "gf.build.export.invocation_artifact_path_unsafe",
                "artifact_path") &&
            !File.Exists(artifactPath) &&
            !Directory.Exists(artifactPath))
        {
            issues.Add(Issue(
                CheckInvocation,
                "gf.build.export.artifact_missing",
                BuildExportIssueSeverity.Blocking,
                "Godot export invocation was recorded but the exported artifact was not found.",
                "Re-run export or correct the captured artifact path before recording release evidence.",
                RelContext("artifact_path", evidence.ExportedArtifactPath)));
        }
    }

    private static void ValidateGeneratedArtifact(
        string repositoryRoot,
        string relativePath,
        string contextKey,
        string missingCode,
        string missingMessage,
        List<BuildExportIssue> issues)
    {
        if (!TryResolveInside(
                repositoryRoot,
                relativePath,
                CheckGeneratedArtifacts,
                issues,
                out var fullPath,
                "gf.build.export.generated_artifact_path_unsafe",
                contextKey))
        {
            return;
        }

        if (!File.Exists(fullPath))
        {
            issues.Add(Issue(
                CheckGeneratedArtifacts,
                missingCode,
                BuildExportIssueSeverity.Blocking,
                missingMessage,
                "Run the corresponding GF-BUILD generation stage before export boundary validation.",
                RelContext(contextKey, relativePath)));
            return;
        }

        if (new FileInfo(fullPath).Length == 0)
        {
            issues.Add(Issue(
                CheckGeneratedArtifacts,
                "gf.build.export.generated_artifact_empty",
                BuildExportIssueSeverity.Blocking,
                "Generated GF-BUILD artifact is empty.",
                "Regenerate the artifact before export boundary validation.",
                RelContext(contextKey, relativePath)));
        }
    }

    private static bool PresetIncludesGeneratedArtifacts(
        BuildExportPresetDescriptor preset,
        BuildExportBoundaryOptions options)
    {
        if (preset.ExportFilter.Equals("all_resources", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var includeTokens = preset.IncludeFilter
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();
        return IncludeFilterMatches(includeTokens, options.BuildInfoPath) &&
               IncludeFilterMatches(includeTokens, options.ResourceManifestPath);
    }

    private static bool IncludeFilterMatches(IReadOnlyList<string> includeTokens, string relativePath)
    {
        var normalizedPath = NormalizePath(relativePath);
        foreach (var token in includeTokens.Select(NormalizePath))
        {
            if (token.Equals(normalizedPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (token.EndsWith("/*", StringComparison.Ordinal) &&
                normalizedPath.StartsWith(token[..^1], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (token.EndsWith("/**", StringComparison.Ordinal) &&
                normalizedPath.StartsWith(token[..^2], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static IReadOnlyList<BuildExportPresetDescriptor> ParseExportPresets(string presetsPath)
    {
        if (!File.Exists(presetsPath))
        {
            return [];
        }

        var current = new Dictionary<string, string>(StringComparer.Ordinal);
        var currentIndex = -1;
        var presets = new List<BuildExportPresetDescriptor>();

        foreach (var rawLine in File.ReadLines(presetsPath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith(';') || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                FlushPreset(currentIndex, current, presets);
                current.Clear();
                currentIndex = ParsePresetIndex(line);
                continue;
            }

            if (currentIndex < 0)
            {
                continue;
            }

            var separatorIndex = line.IndexOf('=', StringComparison.Ordinal);
            if (separatorIndex <= 0)
            {
                throw new InvalidDataException("Export preset contains a malformed key/value line.");
            }

            current[line[..separatorIndex].Trim()] = Unquote(line[(separatorIndex + 1)..].Trim());
        }

        FlushPreset(currentIndex, current, presets);
        if (presets.Count == 0)
        {
            throw new InvalidDataException("No export preset entries were found.");
        }

        return presets.OrderBy(preset => preset.Index).ToList();
    }

    private static IReadOnlyList<BuildExportPresetDescriptor> ParseExportPresets(
        string repositoryRoot,
        BuildExportBoundaryOptions options)
    {
        try
        {
            var presetsPath = PathSafety.ResolveInside(repositoryRoot, options.ExportPresetsPath);
            return ParseExportPresets(presetsPath);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            return [];
        }
    }

    private static int ParsePresetIndex(string sectionLine)
    {
        var section = sectionLine[1..^1];
        if (!section.StartsWith("preset.", StringComparison.OrdinalIgnoreCase))
        {
            return -1;
        }

        var suffix = section["preset.".Length..];
        if (suffix.Contains('.', StringComparison.Ordinal))
        {
            return -1;
        }

        return int.TryParse(suffix, out var index) ? index : -1;
    }

    private static void FlushPreset(
        int currentIndex,
        Dictionary<string, string> current,
        List<BuildExportPresetDescriptor> presets)
    {
        if (currentIndex < 0 || current.Count == 0)
        {
            return;
        }

        var name = Value(current, "name");
        var platform = Value(current, "platform");
        var exportPath = Value(current, "export_path");
        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(platform) ||
            string.IsNullOrWhiteSpace(exportPath))
        {
            throw new InvalidDataException("Export preset is missing name, platform, or export_path.");
        }

        presets.Add(new BuildExportPresetDescriptor
        {
            Index = currentIndex,
            Name = name,
            Platform = platform,
            ExportPath = exportPath,
            ExportFilter = Value(current, "export_filter"),
            IncludeFilter = Value(current, "include_filter"),
            ExcludeFilter = Value(current, "exclude_filter")
        });
    }

    private static string Value(IReadOnlyDictionary<string, string> values, string key)
    {
        return values.TryGetValue(key, out var value) ? value : string.Empty;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1].Replace("\\\"", "\"", StringComparison.Ordinal);
        }

        return value;
    }

    private static void AddGodotToolIssue(BuildToolAvailability tool, List<BuildExportIssue> issues)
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
                    CheckInvocation,
                    "gf.build.export.godot_probe_not_run",
                    BuildExportIssueSeverity.Warning,
                    "Godot executable probe did not run.",
                    "Run the documented Godot export probe before treating export readiness as final.",
                    context));
                break;
            case BuildToolAvailabilityStatus.Missing:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.godot_missing",
                    BuildExportIssueSeverity.Blocking,
                    "Godot executable is missing.",
                    "Install or configure the pinned Godot 4.7 executable before export.",
                    context));
                break;
            case BuildToolAvailabilityStatus.VersionMismatch:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.godot_version_mismatch",
                    BuildExportIssueSeverity.Blocking,
                    "Godot executable version does not match the pinned baseline.",
                    "Use the pinned Godot 4.7 executable before export.",
                    context));
                break;
        }
    }

    private static void AddInvocationIssue(BuildExportInvocationEvidence evidence, List<BuildExportIssue> issues)
    {
        var context = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["invocation_status"] = evidence.Status.ToString(),
            ["artifact_path"] = Sanitize(evidence.ExportedArtifactPath),
            ["message"] = Sanitize(evidence.Message)
        };

        switch (evidence.Status)
        {
            case BuildExportInvocationStatus.NotRun:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.invocation_not_run",
                    BuildExportIssueSeverity.Warning,
                    "Godot export command did not run.",
                    "Run a Godot export dry-run or real export before treating release evidence as final.",
                    context));
                break;
            case BuildExportInvocationStatus.DryRun:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.invocation_dry_run_only",
                    BuildExportIssueSeverity.Warning,
                    "Only export dry-run evidence was recorded.",
                    "Record real export invocation evidence before release sign-off.",
                    context));
                break;
            case BuildExportInvocationStatus.Skipped:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.invocation_skipped",
                    BuildExportIssueSeverity.Warning,
                    "Godot export invocation was intentionally skipped.",
                    "Record the local tooling blocker or run export before release sign-off.",
                    context));
                break;
            case BuildExportInvocationStatus.Blocked:
                issues.Add(Issue(
                    CheckInvocation,
                    "gf.build.export.invocation_blocked",
                    BuildExportIssueSeverity.Blocking,
                    "Godot export invocation was blocked by local tooling or preset state.",
                    "Resolve the recorded blocker before export.",
                    context));
                break;
            case BuildExportInvocationStatus.Invoked:
                break;
        }
    }

    private static bool TryResolveInside(
        string repositoryRoot,
        string relativePath,
        string checkId,
        List<BuildExportIssue> issues,
        out string fullPath,
        string issueCode = "gf.build.export.unsafe_path",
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
                BuildExportIssueSeverity.Blocking,
                "Export boundary path escapes the repository root.",
                "Use repository-relative paths inside the project root.",
                RelContext(contextKey, relativePath)));
            return false;
        }
    }

    private static BuildExportBoundaryStatus StatusFromIssues(IReadOnlyList<BuildExportIssue> issues)
    {
        if (issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Blocking))
        {
            return BuildExportBoundaryStatus.Blocked;
        }

        return issues.Any(issue => issue.Severity == BuildExportIssueSeverity.Warning)
            ? BuildExportBoundaryStatus.Warning
            : BuildExportBoundaryStatus.Passed;
    }

    private static BuildExportCheckResult Check(
        string checkId,
        string name,
        BuildExportBoundaryStatus status,
        string summary,
        IReadOnlyDictionary<string, string> context,
        IReadOnlyList<BuildExportIssue> issues)
    {
        return new BuildExportCheckResult
        {
            CheckId = checkId,
            Name = name,
            Status = status,
            Summary = summary,
            Context = context,
            Issues = issues
        };
    }

    private static BuildExportIssue Issue(
        string checkId,
        string code,
        BuildExportIssueSeverity severity,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildExportIssue
        {
            CheckId = checkId,
            Code = code,
            Severity = severity,
            Message = message,
            Action = string.IsNullOrWhiteSpace(action) ? NoActionRequired : action,
            Context = context.ToDictionary(pair => pair.Key, pair => Sanitize(pair.Value), StringComparer.Ordinal)
        };
    }

    private static IReadOnlyDictionary<string, string> PresetContext(string path, BuildExportPresetStatus status)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["export_presets_path"] = Sanitize(path),
            ["preset_status"] = status.ToString()
        };
    }

    private static IReadOnlyDictionary<string, string> SelectedPresetContext(
        string path,
        BuildExportPresetDescriptor preset,
        BuildExportPresetStatus status)
    {
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["export_presets_path"] = Sanitize(path),
            ["preset_status"] = status.ToString(),
            ["preset_name"] = Sanitize(preset.Name),
            ["preset_platform"] = Sanitize(preset.Platform),
            ["export_filter"] = Sanitize(preset.ExportFilter),
            ["include_filter"] = Sanitize(preset.IncludeFilter),
            ["export_path"] = Sanitize(preset.ExportPath)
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

    private static string NormalizePath(string value)
    {
        return value.Trim().Replace('\\', '/');
    }

    private static string Sanitize(string? value)
    {
        return BuildProfileValidator.SanitizeDiagnosticValue(value);
    }
}
