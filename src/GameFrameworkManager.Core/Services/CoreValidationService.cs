using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Builds sanitized Core validation reports from manifests, lock files, Autoload state, and local AI tooling state.
/// </summary>
public sealed class CoreValidationService
{
    private const string NoActionRequired = "No action required.";
    private readonly CoreAutoloadService _autoloadService;
    private readonly ManifestService _manifestService;
    private readonly AiFrameworkService _aiFrameworkService;

    /// <summary>Creates a Core validation service using the repository manager services.</summary>
    public CoreValidationService()
        : this(new CoreAutoloadService(), new ManifestService(), new AiFrameworkService(new ValidationProcessRunner()))
    {
    }

    /// <summary>Creates a Core validation service with explicit dependencies for tests.</summary>
    public CoreValidationService(
        CoreAutoloadService autoloadService,
        ManifestService manifestService,
        AiFrameworkService aiFrameworkService)
    {
        _autoloadService = autoloadService;
        _manifestService = manifestService;
        _aiFrameworkService = aiFrameworkService;
    }

    /// <summary>
    /// Builds a plain report for the current project without mutating files or requiring Godot editor APIs.
    /// </summary>
    public CoreValidationReport ValidateProject(
        string projectRoot,
        AddonManifest manifest,
        LockFile lockFile,
        AiFrameworkConfig? aiConfig = null,
        BuildToolAvailability? godotAvailability = null)
    {
        if (string.IsNullOrWhiteSpace(projectRoot))
        {
            throw new ArgumentException("Project root is required.", nameof(projectRoot));
        }

        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(lockFile);

        var normalizedRoot = Path.GetFullPath(projectRoot);
        var coreInstalled = BuildCoreInstalledState(normalizedRoot);
        var autoloadReadiness = BuildAutoloadReadiness(normalizedRoot);
        var bootablePreflight = BuildBootablePreflight(normalizedRoot, autoloadReadiness.Findings, godotAvailability);
        var diagnosticsSummary = BuildDiagnosticsSummary(autoloadReadiness.Findings, bootablePreflight.Findings);
        var manifestValidation = BuildManifestValidation(manifest);
        var installability = BuildInstallability(manifest);
        var localFilePresence = BuildLocalFilePresence(normalizedRoot, manifest, lockFile);
        var editorProjectReadiness = BuildEditorProjectReadiness(normalizedRoot, manifest, lockFile);
        var aiTooling = BuildAiTooling(normalizedRoot, aiConfig);

        var findings = new[]
            {
                coreInstalled,
                autoloadReadiness,
                bootablePreflight,
                diagnosticsSummary,
                manifestValidation,
                installability,
                localFilePresence,
                editorProjectReadiness,
                aiTooling
            }
            .SelectMany(section => section.Findings)
            .ToList();

        var coreBootable = !findings.Any(finding => finding.BlocksCoreBoot);
        var overallStatus = !coreBootable
            ? CoreValidationStatus.Failed
            : findings.Any(finding => finding.Severity is CoreValidationSeverity.Error or CoreValidationSeverity.Warning)
                ? CoreValidationStatus.Degraded
                : CoreValidationStatus.Healthy;

        return new CoreValidationReport
        {
            OverallStatus = overallStatus,
            CoreBootable = coreBootable,
            CoreInstalledState = coreInstalled,
            AutoloadReadiness = autoloadReadiness,
            BootablePreflight = bootablePreflight,
            DiagnosticsSummary = diagnosticsSummary,
            ManifestValidation = manifestValidation,
            Installability = installability,
            LocalFilePresence = localFilePresence,
            EditorProjectReadiness = editorProjectReadiness,
            AiToolingState = aiTooling,
            ManualActionItems = findings
                .Where(finding => !finding.Action.Equals(NoActionRequired, StringComparison.Ordinal))
                .ToList(),
            Findings = findings
        };
    }

    private CoreValidationSectionReport BuildCoreInstalledState(string projectRoot)
    {
        var findings = new List<CoreValidationFinding>();
        var scriptPath = ResolveAutoloadScriptPath(projectRoot);
        if (File.Exists(scriptPath))
        {
            findings.Add(Finding(
                "gf.core.runtime_script_present",
                "GF-CORE",
                CoreValidationSeverity.Info,
                CoreValidationSection.CoreInstalledState,
                "Runtime Core script is present at the approved project path.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["script_path"] = CoreAutoloadService.AutoloadPath
                }));
        }
        else
        {
            findings.Add(Finding(
                "gf.core.runtime_script_missing",
                "GF-CORE",
                CoreValidationSeverity.Error,
                CoreValidationSection.CoreInstalledState,
                $"Runtime Core script is missing at {CoreAutoloadService.AutoloadPath}.",
                "Restore the Runtime Core script before validating or registering the GameFrameworkRoot Autoload.",
                blocksCoreBoot: true,
                new Dictionary<string, string>
                {
                    ["script_path"] = CoreAutoloadService.AutoloadPath
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.CoreInstalledState,
            "Runtime Core script presence was evaluated.",
            findings);
    }

    private CoreValidationSectionReport BuildAutoloadReadiness(string projectRoot)
    {
        var projectSettingsPath = Path.Combine(projectRoot, "project.godot");
        var messages = File.Exists(projectSettingsPath)
            ? _autoloadService.ValidateProjectText(File.ReadAllText(projectSettingsPath))
            : new[]
            {
                new ValidationMessage(
                    "Error",
                    "gf.boot.project_settings_missing",
                    "GF-BOOT: project.godot was not found. Action: open a Godot project root or create project settings before validating Core Autoload.")
            };

        var findings = messages
            .Select(message => FromValidationMessage(
                message,
                CoreValidationSection.AutoloadReadiness,
                "GF-BOOT",
                blocksCoreBoot: IsError(message.Severity)))
            .ToList();

        if (findings.Count == 0)
        {
            findings.Add(Finding(
                "gf.boot.autoload_ready",
                "GF-BOOT",
                CoreValidationSeverity.Info,
                CoreValidationSection.AutoloadReadiness,
                "GameFrameworkRoot Autoload is present, enabled, and points to the approved script path.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["autoload_name"] = CoreAutoloadService.AutoloadName,
                    ["autoload_path"] = CoreAutoloadService.AutoloadPath
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.AutoloadReadiness,
            "Mandatory GameFrameworkRoot Autoload readiness was evaluated.",
            findings);
    }

    private CoreValidationSectionReport BuildBootablePreflight(
        string projectRoot,
        IReadOnlyList<CoreValidationFinding> autoloadFindings,
        BuildToolAvailability? godotAvailability)
    {
        var findings = _autoloadService
            .ValidateAutoloadScript(projectRoot)
            .Select(message => FromValidationMessage(
                message,
                CoreValidationSection.BootablePreflight,
                "GF-BOOT",
                blocksCoreBoot: IsError(message.Severity)))
            .ToList();

        if (godotAvailability is not null)
        {
            findings.Add(BuildGodotRuntimeFinding(godotAvailability));
        }

        if (autoloadFindings.Any(finding => finding.BlocksCoreBoot))
        {
            findings.Add(Finding(
                "gf.boot.preflight_blocked_by_autoload",
                "GF-BOOT",
                CoreValidationSeverity.Error,
                CoreValidationSection.BootablePreflight,
                "Core boot preflight is blocked by the mandatory GameFrameworkRoot Autoload state.",
                "Fix the Autoload readiness findings before booting Runtime Core.",
                blocksCoreBoot: true,
                new Dictionary<string, string>
                {
                    ["autoload_name"] = CoreAutoloadService.AutoloadName
                }));
        }

        if (findings.Count == 0)
        {
            findings.Add(Finding(
                "gf.boot.preflight_passed",
                "GF-BOOT",
                CoreValidationSeverity.Info,
                CoreValidationSection.BootablePreflight,
                "Core boot preflight passed for the mandatory Autoload and Runtime Core script.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["autoload_name"] = CoreAutoloadService.AutoloadName,
                    ["script_path"] = CoreAutoloadService.AutoloadPath
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.BootablePreflight,
            "Core bootability preflight was evaluated.",
            findings);
    }

    /// <summary>把 Godot 可执行文件探针转换为 Core 启动阻断或可追踪提示。</summary>
    private static CoreValidationFinding BuildGodotRuntimeFinding(BuildToolAvailability godotAvailability)
    {
        return godotAvailability.Status switch
        {
            BuildToolAvailabilityStatus.Available => Finding(
                "gf.boot.godot_dotnet_available",
                "GF-BOOT",
                CoreValidationSeverity.Info,
                CoreValidationSection.BootablePreflight,
                "Godot 4.7 .NET editor capability was verified.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["godot_version"] = Plain(godotAvailability.ActualVersion)
                }),
            BuildToolAvailabilityStatus.NotRun => Finding(
                "gf.boot.godot_dotnet_not_probed",
                "GF-BOOT",
                CoreValidationSeverity.Warning,
                CoreValidationSection.BootablePreflight,
                "Godot .NET editor capability was not probed.",
                "Run core-validate with --godot-bin pointing to the Godot 4.7 .NET executable.",
                blocksCoreBoot: false),
            _ => Finding(
                "gf.boot.godot_dotnet_required",
                "GF-BOOT",
                CoreValidationSeverity.Error,
                CoreValidationSection.BootablePreflight,
                "The selected Godot executable cannot load this C# framework.",
                "Install Godot 4.7 .NET and rerun validation with --godot-bin pointing to that executable.",
                blocksCoreBoot: true,
                new Dictionary<string, string>
                {
                    ["probe_status"] = godotAvailability.Status.ToString(),
                    ["godot_version"] = Plain(godotAvailability.ActualVersion)
                })
        };
    }

    private static CoreValidationSectionReport BuildDiagnosticsSummary(
        IReadOnlyList<CoreValidationFinding> autoloadFindings,
        IReadOnlyList<CoreValidationFinding> bootableFindings)
    {
        var blockingCount = autoloadFindings.Concat(bootableFindings).Count(finding => finding.BlocksCoreBoot);
        var findings = new List<CoreValidationFinding>();
        if (blockingCount == 0)
        {
            findings.Add(Finding(
                "gf.diagnostics.preflight_ready",
                "GF-LOG",
                CoreValidationSeverity.Info,
                CoreValidationSection.DiagnosticsSummary,
                "Core diagnostics can be reached after Runtime Core boot succeeds.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["blocking_preflight_findings"] = "0"
                }));
        }
        else
        {
            findings.Add(Finding(
                "gf.diagnostics.preflight_blocked",
                "GF-LOG",
                CoreValidationSeverity.Warning,
                CoreValidationSection.DiagnosticsSummary,
                "Runtime diagnostics health cannot be proven until blocking Core preflight findings are fixed.",
                "Fix the blocking Core preflight findings, then rerun validation.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["blocking_preflight_findings"] = blockingCount.ToString()
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.DiagnosticsSummary,
            "Diagnostics readiness was summarized from Core preflight state.",
            findings);
    }

    private CoreValidationSectionReport BuildManifestValidation(AddonManifest manifest)
    {
        var findings = new List<CoreValidationFinding>();
        try
        {
            _manifestService.Validate(manifest, "core validation manifest");
            findings.Add(Finding(
                "gf.manifest.valid",
                "GF-MANIFEST",
                CoreValidationSeverity.Info,
                CoreValidationSection.ManifestValidation,
                "Addon manifests are structurally valid for Core validation.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["manifest_version"] = Plain(manifest.ManifestVersion),
                    ["godot_version"] = Plain(manifest.GodotVersion),
                    ["addon_count"] = manifest.Addons.Count.ToString()
                }));
        }
        catch (InvalidDataException ex)
        {
            findings.Add(Finding(
                "gf.manifest.invalid",
                "GF-MANIFEST",
                CoreValidationSeverity.Error,
                CoreValidationSection.ManifestValidation,
                "Addon manifest validation failed: " + Plain(ex.Message),
                "Fix the manifest schema fields before using install or update commands.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["addon_count"] = manifest.Addons.Count.ToString()
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.ManifestValidation,
            "Addon manifest structure was evaluated independently from local installation state.",
            findings);
    }

    private static CoreValidationSectionReport BuildInstallability(AddonManifest manifest)
    {
        var findings = new List<CoreValidationFinding>();
        var installableCount = 0;
        var builtinCount = 0;
        var manualCount = 0;

        foreach (var addon in manifest.Addons)
        {
            if (addon.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase))
            {
                builtinCount++;
                continue;
            }

            if (addon.IsInstallable)
            {
                installableCount++;
                continue;
            }

            manualCount++;
            findings.Add(Finding(
                "gf.manifest.manual_source",
                "GF-MANIFEST",
                CoreValidationSeverity.Info,
                CoreValidationSection.Installability,
                $"Package {DisplayAddonId(addon)} requires manual installation or documentation-guided setup.",
                "Open the package documentation and install it manually if the current project needs this package.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["addon_id"] = DisplayAddonId(addon),
                    ["category"] = Plain(addon.Category),
                    ["source_kind"] = Plain(addon.SourceKind)
                }));

            foreach (var requirement in addon.ManualRequirements.Where(requirement => !string.IsNullOrWhiteSpace(requirement)))
            {
                findings.Add(Finding(
                    "gf.manifest.manual_requirement",
                    "GF-MANIFEST",
                    CoreValidationSeverity.Info,
                    CoreValidationSection.Installability,
                    $"Package {DisplayAddonId(addon)} has a manual requirement: {Plain(requirement)}",
                    "Complete the manual requirement only when this package is selected for the current project.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["addon_id"] = DisplayAddonId(addon),
                        ["category"] = Plain(addon.Category)
                    }));
            }
        }

        findings.Insert(0, Finding(
            "gf.manifest.installability_summary",
            "GF-MANIFEST",
            CoreValidationSeverity.Info,
            CoreValidationSection.Installability,
            "Manifest installability was classified into automatic and manual packages.",
            NoActionRequired,
            blocksCoreBoot: false,
            new Dictionary<string, string>
            {
                ["installable_count"] = installableCount.ToString(),
                ["builtin_count"] = builtinCount.ToString(),
                ["manual_count"] = manualCount.ToString()
            }));

        return CoreValidationSectionReport.Create(
            CoreValidationSection.Installability,
            "Package installability and manual guidance were evaluated separately from local file presence.",
            findings);
    }

    private static CoreValidationSectionReport BuildLocalFilePresence(
        string projectRoot,
        AddonManifest manifest,
        LockFile lockFile)
    {
        var findings = new List<CoreValidationFinding>();
        var addonsById = manifest.Addons
            .Where(addon => !string.IsNullOrWhiteSpace(addon.Id))
            .GroupBy(addon => addon.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var lockEntry in lockFile.Installed)
        {
            if (!addonsById.TryGetValue(lockEntry.Id, out var addon))
            {
                findings.Add(Finding(
                    "gf.lock.entry_without_manifest",
                    "GF-MANIFEST",
                    CoreValidationSeverity.Warning,
                    CoreValidationSection.LocalFilePresence,
                    $"Lock file contains {Plain(lockEntry.Id)} but the package is not present in the active manifest.",
                    "Remove the stale lock entry or restore the package manifest entry.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["addon_id"] = Plain(lockEntry.Id),
                        ["category"] = Plain(lockEntry.Category)
                    }));
                continue;
            }

            if (!lockEntry.Version.Equals(addon.Version, StringComparison.Ordinal))
            {
                findings.Add(Finding(
                    "gf.lock.version_drift",
                    "GF-MANIFEST",
                    CoreValidationSeverity.Warning,
                    CoreValidationSection.LocalFilePresence,
                    $"Package {DisplayAddonId(addon)} lock version differs from the active manifest version.",
                    "Reinstall or update the package lock when the project intentionally moves to the manifest version.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["addon_id"] = DisplayAddonId(addon),
                        ["manifest_version"] = Plain(addon.Version),
                        ["lock_version"] = Plain(lockEntry.Version)
                    }));
            }

            if (!lockEntry.TargetPath.Equals(addon.TargetPath, StringComparison.Ordinal))
            {
                findings.Add(Finding(
                    "gf.lock.target_drift",
                    "GF-MANIFEST",
                    CoreValidationSeverity.Warning,
                    CoreValidationSection.LocalFilePresence,
                    $"Package {DisplayAddonId(addon)} lock target differs from the active manifest target.",
                    "Reinstall the package or update the lock file after confirming the new target path.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["addon_id"] = DisplayAddonId(addon),
                        ["manifest_target_path"] = SafeRelativePath(addon.TargetPath),
                        ["lock_target_path"] = SafeRelativePath(lockEntry.TargetPath)
                    }));
            }

            AddTargetPresenceFinding(projectRoot, addon, findings);
        }

        if (findings.Count == 0)
        {
            findings.Add(Finding(
                "gf.local.files_present_or_unselected",
                "GF-MANIFEST",
                CoreValidationSeverity.Info,
                CoreValidationSection.LocalFilePresence,
                "Installed lock entries point to existing local targets; unselected packages were not required.",
                NoActionRequired,
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["installed_count"] = lockFile.Installed.Count.ToString()
                }));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.LocalFilePresence,
            "Local file presence and lock drift were evaluated independently from manifest installability.",
            findings);
    }

    private static CoreValidationSectionReport BuildEditorProjectReadiness(
        string projectRoot,
        AddonManifest manifest,
        LockFile lockFile)
    {
        var findings = new List<CoreValidationFinding>();
        if (File.Exists(Path.Combine(projectRoot, "project.godot")))
        {
            findings.Add(Finding(
                "gf.editor.project_settings_present",
                "GF-EDITOR",
                CoreValidationSeverity.Info,
                CoreValidationSection.EditorProjectReadiness,
                "project.godot is present for editor-facing validation.",
                NoActionRequired,
                blocksCoreBoot: false));
        }
        else
        {
            findings.Add(Finding(
                "gf.editor.project_settings_missing",
                "GF-EDITOR",
                CoreValidationSeverity.Error,
                CoreValidationSection.EditorProjectReadiness,
                "project.godot is missing from the project root.",
                "Open or create a Godot project root before running editor validation.",
                blocksCoreBoot: true));
        }

        var installedIds = new HashSet<string>(lockFile.Installed.Select(entry => entry.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var addon in manifest.Addons.Where(addon => addon.EnablePlugin && installedIds.Contains(addon.Id)))
        {
            if (!TryResolveRelative(projectRoot, addon.TargetPath, out var target))
            {
                continue;
            }

            if (Directory.Exists(target) && !File.Exists(Path.Combine(target, "plugin.cfg")))
            {
                findings.Add(Finding(
                    "gf.editor.plugin_cfg_missing",
                    "GF-EDITOR",
                    CoreValidationSeverity.Warning,
                    CoreValidationSection.EditorProjectReadiness,
                    $"Installed plugin package {DisplayAddonId(addon)} is missing plugin.cfg under its target path.",
                    "Restore plugin.cfg or reinstall this package before enabling the plugin in Godot.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["addon_id"] = DisplayAddonId(addon),
                        ["target_path"] = SafeRelativePath(addon.TargetPath)
                    }));
            }
        }

        AddOptionalProjectDefaultReadiness(projectRoot, manifest, lockFile, findings);

        return CoreValidationSectionReport.Create(
            CoreValidationSection.EditorProjectReadiness,
            "Editor/project readiness was evaluated without Godot editor API calls.",
            findings);
    }

    private CoreValidationSectionReport BuildAiTooling(string projectRoot, AiFrameworkConfig? explicitConfig)
    {
        var findings = new List<CoreValidationFinding>();
        AiFrameworkConfig config;
        try
        {
            config = explicitConfig ?? _aiFrameworkService.LoadConfig(projectRoot);
            _aiFrameworkService.ValidateConfig(config, "framework.ai.json");
        }
        catch (InvalidDataException ex)
        {
            findings.Add(Finding(
                "gf.ai.config_invalid",
                "GF-AI",
                CoreValidationSeverity.Warning,
                CoreValidationSection.AiTooling,
                "AI tooling config is invalid: " + Plain(ex.Message),
                "Fix framework.ai.json before using local AI initialization commands.",
                blocksCoreBoot: false));
            return CoreValidationSectionReport.Create(
                CoreValidationSection.AiTooling,
                "AI tooling state was evaluated as local non-runtime state.",
                findings);
        }

        if (HasUnsafeConfigPath(config))
        {
            findings.Add(Finding(
                "gf.ai.config_path_not_relative",
                "GF-AI",
                CoreValidationSeverity.Warning,
                CoreValidationSection.AiTooling,
                "AI tooling config contains a generated path that is not project-relative.",
                "Use project-relative AI generated paths so validation reports never expose user-specific absolute paths.",
                blocksCoreBoot: false));
            return CoreValidationSectionReport.Create(
                CoreValidationSection.AiTooling,
                "AI tooling state was evaluated as local non-runtime state.",
                findings);
        }

        var status = _aiFrameworkService.GetStatus(projectRoot, config);
        if (!status.IgnoreRulesComplete)
        {
            findings.Add(Finding(
                "gf.ai.ignore_rules_missing",
                "GF-AI",
                CoreValidationSeverity.Warning,
                CoreValidationSection.AiTooling,
                "AI generated output paths are not fully ignored by .gitignore.",
                "Run the AI framework ignore-rule setup or add the generated paths to .gitignore.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["missing_patterns"] = string.Join(",", status.MissingIgnorePatterns.Select(SafeRelativePath))
                }));
        }

        if (!status.CoreExists)
        {
            findings.Add(Finding(
                "gf.ai.core_missing",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Local AI framework core is not installed; this does not affect Runtime Core boot.",
                "Install local AI tooling only when the project needs CCGS workflow generation.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["core_path"] = SafeRelativePath(config.CorePath)
                }));
        }
        else if (!status.InitScriptExists)
        {
            findings.Add(Finding(
                "gf.ai.init_script_missing",
                "GF-AI",
                CoreValidationSeverity.Warning,
                CoreValidationSection.AiTooling,
                "Local AI framework core exists but init.sh is missing.",
                "Reinstall or repair the local AI framework core before running AI tooling commands.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["core_path"] = SafeRelativePath(config.CorePath)
                }));
        }

        if (status.CoreExists && !status.DataExists)
        {
            findings.Add(Finding(
                "gf.ai.data_missing",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Local AI data directory is not initialized; this does not affect Runtime Core boot.",
                "Verify local AI data only when the project needs CCGS production documents.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["data_path"] = SafeRelativePath(config.DataPath)
                }));
        }

        if (!status.UpstreamExists)
        {
            findings.Add(Finding(
                "gf.ai.upstream_missing",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Local AI upstream checkout is absent; this does not affect Runtime Core boot.",
                "Fetch local AI upstream only when updating local workflow scaffolding.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["upstream_path"] = SafeRelativePath(config.UpstreamPath)
                }));
        }

        if (!status.CodexEntryExists)
        {
            findings.Add(Finding(
                "gf.ai.codex_entry_missing",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Codex entry file is absent; this does not affect Runtime Core boot.",
                "Generate AI entry files only when this project needs local Codex workflow instructions.",
                blocksCoreBoot: false));
        }

        if (!status.AgentsBridgeExists)
        {
            findings.Add(Finding(
                "gf.ai.agents_bridge_missing",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Agents bridge directory is absent; this does not affect Runtime Core boot.",
                "Generate AI bridge files only when this project needs local agent workflow compatibility.",
                blocksCoreBoot: false));
        }

        if (findings.Count == 0)
        {
            findings.Add(Finding(
                "gf.ai.tooling_ready",
                "GF-AI",
                CoreValidationSeverity.Info,
                CoreValidationSection.AiTooling,
                "Local AI tooling state is ready and ignored generated paths are complete.",
                NoActionRequired,
                blocksCoreBoot: false));
        }

        return CoreValidationSectionReport.Create(
            CoreValidationSection.AiTooling,
            "AI tooling state was evaluated as local non-runtime state.",
            findings);
    }

    private static void AddTargetPresenceFinding(
        string projectRoot,
        AddonEntry addon,
        List<CoreValidationFinding> findings)
    {
        if (!TryResolveRelative(projectRoot, addon.TargetPath, out var target))
        {
            findings.Add(Finding(
                "gf.local.target_path_invalid",
                "GF-MANIFEST",
                CoreValidationSeverity.Error,
                CoreValidationSection.LocalFilePresence,
                $"Package {DisplayAddonId(addon)} has a target path that cannot be resolved inside the project.",
            "Fix the manifest target_path so it is a project-relative path.",
                blocksCoreBoot: false,
                new Dictionary<string, string>
                {
                    ["addon_id"] = DisplayAddonId(addon),
                    ["category"] = Plain(addon.Category)
                }));
            return;
        }

        if (Directory.Exists(target))
        {
            foreach (var requiredFile in addon.RequiredFiles)
            {
                string requiredPath;
                try
                {
                    requiredPath = PathSafety.ResolveInside(target, requiredFile);
                }
                catch (InvalidDataException)
                {
                    findings.Add(Finding(
                        "gf.local.required_file_path_invalid",
                        "GF-MANIFEST",
                        CoreValidationSeverity.Error,
                        CoreValidationSection.LocalFilePresence,
                        $"Package {DisplayAddonId(addon)} declares an unsafe required file path.",
                        "Fix required_files in the package manifest.",
                        blocksCoreBoot: false,
                        new Dictionary<string, string>
                        {
                            ["addon_id"] = DisplayAddonId(addon),
                            ["required_file"] = SafeRelativePath(requiredFile)
                        }));
                    continue;
                }

                if (!File.Exists(requiredPath))
                {
                    findings.Add(Finding(
                        "gf.local.required_file_missing",
                        "GF-MANIFEST",
                        CoreValidationSeverity.Error,
                        CoreValidationSection.LocalFilePresence,
                        $"Installed package {DisplayAddonId(addon)} is missing a required file.",
                        "Reinstall the package from the pinned manifest source.",
                        blocksCoreBoot: false,
                        new Dictionary<string, string>
                        {
                            ["addon_id"] = DisplayAddonId(addon),
                            ["required_file"] = SafeRelativePath(requiredFile)
                        }));
                }
            }
            return;
        }

        if (File.Exists(target))
        {
            return;
        }

        findings.Add(Finding(
            "gf.local.target_missing",
            "GF-MANIFEST",
            CoreValidationSeverity.Error,
            CoreValidationSection.LocalFilePresence,
            $"Lock marks package {DisplayAddonId(addon)} installed, but its local target is missing.",
            "Reinstall the package or remove the stale lock entry after confirming the package is not needed.",
            blocksCoreBoot: false,
            new Dictionary<string, string>
            {
                ["addon_id"] = DisplayAddonId(addon),
                ["category"] = Plain(addon.Category),
                ["target_path"] = SafeRelativePath(addon.TargetPath)
            }));
    }

    private static void AddOptionalProjectDefaultReadiness(
        string projectRoot,
        AddonManifest manifest,
        LockFile lockFile,
        List<CoreValidationFinding> findings)
    {
        var package = manifest.Addons.FirstOrDefault(addon =>
            addon.Id.Equals("project_default", StringComparison.OrdinalIgnoreCase));
        if (package is null)
        {
            return;
        }

        var installedIds = new HashSet<string>(
            lockFile.Installed.Select(entry => entry.Id),
            StringComparer.OrdinalIgnoreCase);
        var packageInstalled = installedIds.Contains(package.Id) &&
                               TryResolveRelative(projectRoot, package.TargetPath, out var packageTarget) &&
                               Directory.Exists(packageTarget);
        var settingPresent = ProjectGodotSettingsService.TryReadBool(
            projectRoot,
            "game_framework/project_default_enabled",
            out var enabled);

        if (enabled && !packageInstalled)
        {
            findings.Add(Finding(
                "gf.project_default.enabled_without_package",
                "GF-EDITOR",
                CoreValidationSeverity.Error,
                CoreValidationSection.EditorProjectReadiness,
                "ProjectDefault startup is enabled, but the optional example package is not installed.",
                "Install project_default or set game_framework/project_default_enabled=false.",
                blocksCoreBoot: false));
        }
        else if (packageInstalled && (!settingPresent || !enabled))
        {
            findings.Add(Finding(
                "gf.project_default.installed_but_disabled",
                "GF-EDITOR",
                CoreValidationSeverity.Warning,
                CoreValidationSection.EditorProjectReadiness,
                "The ProjectDefault example package is installed but its startup extension is disabled.",
                "Enable game_framework/project_default_enabled only when the example flow should run.",
                blocksCoreBoot: false));
        }
        else if (!packageInstalled && (!settingPresent || !enabled))
        {
            findings.Add(Finding(
                "gf.project_default.optional_absent",
                "GF-EDITOR",
                CoreValidationSeverity.Info,
                CoreValidationSection.EditorProjectReadiness,
                "ProjectDefault is not installed and the project is in the supported Core-only mode.",
                NoActionRequired,
                blocksCoreBoot: false));
        }

        if (!packageInstalled)
        {
            return;
        }

        var addonsById = manifest.Addons.ToDictionary(addon => addon.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var dependencyId in package.Dependencies)
        {
            if (!addonsById.TryGetValue(dependencyId, out var dependency))
            {
                continue;
            }

            var available = installedIds.Contains(dependencyId) ||
                            dependency.SourceKind.Equals("builtin", StringComparison.OrdinalIgnoreCase) &&
                            TryResolveRelative(projectRoot, dependency.TargetPath, out var dependencyTarget) &&
                            Directory.Exists(dependencyTarget);
            if (!available)
            {
                findings.Add(Finding(
                    "gf.project_default.dependency_missing",
                    "GF-MANIFEST",
                    CoreValidationSeverity.Error,
                    CoreValidationSection.EditorProjectReadiness,
                    $"ProjectDefault dependency {DisplayAddonId(dependency)} is unavailable.",
                    "Restore the dependency before running the ProjectDefault example flow.",
                    blocksCoreBoot: false,
                    new Dictionary<string, string>
                    {
                        ["dependency_id"] = DisplayAddonId(dependency)
                    }));
            }
        }
    }

    private static CoreValidationFinding FromValidationMessage(
        ValidationMessage message,
        CoreValidationSection section,
        string systemId,
        bool blocksCoreBoot)
    {
        var (text, action) = SplitAction(message.Message);
        return Finding(
            message.Id,
            systemId,
            SeverityFromString(message.Severity),
            section,
            text,
            string.IsNullOrWhiteSpace(action) ? "Run the relevant GameFramework validation command and fix this finding." : action,
            blocksCoreBoot);
    }

    private static CoreValidationFinding Finding(
        string id,
        string systemId,
        CoreValidationSeverity severity,
        CoreValidationSection section,
        string message,
        string action,
        bool blocksCoreBoot,
        IReadOnlyDictionary<string, string>? context = null)
    {
        return new CoreValidationFinding
        {
            Id = Plain(id),
            SystemId = Plain(systemId),
            Severity = severity,
            Section = section,
            Message = Plain(message),
            Action = Plain(action),
            BlocksCoreBoot = blocksCoreBoot,
            Context = SanitizeContext(context)
        };
    }

    private static (string Message, string Action) SplitAction(string message)
    {
        const string marker = " Action: ";
        var index = message.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return (message, "");
        }

        return (message[..index], message[(index + marker.Length)..]);
    }

    private static string ResolveAutoloadScriptPath(string projectRoot)
    {
        var relativePath = CoreAutoloadService.AutoloadPath["res://".Length..].Replace('/', Path.DirectorySeparatorChar);
        return PathSafety.ResolveInside(projectRoot, relativePath);
    }

    private static bool TryResolveRelative(string projectRoot, string relativePath, out string resolvedPath)
    {
        resolvedPath = "";
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            return false;
        }

        try
        {
            resolvedPath = PathSafety.ResolveInside(projectRoot, relativePath);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static IReadOnlyDictionary<string, string> SanitizeContext(IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        return context
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => Plain(pair.Key), pair => Plain(pair.Value), StringComparer.Ordinal);
    }

    private static string Plain(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var text = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return text.Length <= 240 ? text : text[..240];
    }

    private static string SafeRelativePath(string value)
    {
        var plain = Plain(value).Replace('\\', '/');
        if (plain.Length == 0 || Path.IsPathRooted(plain))
        {
            return "invalid_relative_path";
        }

        var segments = plain.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(segment => segment.Equals("..", StringComparison.Ordinal))
            ? "invalid_relative_path"
            : plain;
    }

    private static string DisplayAddonId(AddonEntry addon)
    {
        return string.IsNullOrWhiteSpace(addon.Id) ? "missing_addon_id" : Plain(addon.Id);
    }

    private static bool IsError(string severity)
    {
        return severity.Equals("Error", StringComparison.OrdinalIgnoreCase);
    }

    private static CoreValidationSeverity SeverityFromString(string severity)
    {
        if (severity.Equals("Error", StringComparison.OrdinalIgnoreCase))
        {
            return CoreValidationSeverity.Error;
        }

        if (severity.Equals("Warning", StringComparison.OrdinalIgnoreCase))
        {
            return CoreValidationSeverity.Warning;
        }

        return CoreValidationSeverity.Info;
    }

    private static bool HasUnsafeConfigPath(AiFrameworkConfig config)
    {
        return IsUnsafeGeneratedPath(config.UpstreamPath) ||
               IsUnsafeGeneratedPath(config.CorePath) ||
               IsUnsafeGeneratedPath(config.DataPath) ||
               config.GeneratedPaths.Any(IsUnsafeGeneratedPath);
    }

    private static bool IsUnsafeGeneratedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path))
        {
            return true;
        }

        var segments = path
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(segment => segment.Equals("..", StringComparison.Ordinal));
    }

    private sealed class ValidationProcessRunner : IProcessRunner
    {
        public Task<ProcessRunResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken = default,
            bool redirectOutput = true)
        {
            throw new NotSupportedException("Core validation only reads local AI tooling status and must not run processes.");
        }
    }
}
