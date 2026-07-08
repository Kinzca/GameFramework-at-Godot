using System.Text;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Orchestrates minimal GF-BUILD commands by reusing the existing profile, metadata, manifest, preflight, and export boundary services.
/// </summary>
public sealed class BuildCliCommandService
{
    /// <summary>Exit code for successful commands.</summary>
    public const int ExitSuccess = 0;

    /// <summary>Exit code for blocking validation or IO failures.</summary>
    public const int ExitBlocked = 1;

    /// <summary>Exit code for invalid command or argument usage.</summary>
    public const int ExitInvalid = 2;

    /// <summary>Exit code for warning/degraded command results.</summary>
    public const int ExitWarning = 3;

    /// <summary>Exit code for not-run/manual-required command results.</summary>
    public const int ExitManualRequired = 4;

    private const string DefaultEvidencePath = "ccgs-data/production/qa/evidence/gf-build-cli-commands.md";
    private const string EvidencePrefix = "ccgs-data/production/qa/evidence/";

    private static readonly IReadOnlyDictionary<string, string> StageNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["gf-build-help"] = "Help",
            ["gf-build-validate-profile"] = "Profile Validation",
            ["gf-build-metadata"] = "Metadata",
            ["gf-build-manifest"] = "Resource Assembly",
            ["gf-build-preflight"] = "Preflight",
            ["gf-build-export-dry-run"] = "Export",
            ["gf-build-evidence"] = "Evidence"
        };

    /// <summary>Runs a minimal GF-BUILD command and returns deterministic output plus optional evidence.</summary>
    public BuildCliCommandResult Execute(BuildCliCommandRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = NormalizeCommand(request.CommandName);
        if (!StageNames.ContainsKey(command))
        {
            return Result(
                request,
                command,
                "Unknown",
                BuildCliCommandStatus.Invalid,
                "Unknown GF-BUILD command.",
                [
                    Issue(
                        "gf.build.cli.unknown_command",
                        "Error",
                        "Unknown GF-BUILD command.",
                        "Run gf-build-help to list supported commands.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["command"] = Sanitize(command)
                        })
                ]);
        }

        if (command.Equals("gf-build-help", StringComparison.OrdinalIgnoreCase))
        {
            return HelpResult(request);
        }

        if (request.WriteEvidence &&
            !TryResolveEvidencePath(ResolveRepositoryRoot(request.RepositoryRoot), NormalizeEvidencePath(request.EvidencePath), out _, out _))
        {
            return Result(
                request,
                command,
                StageNames[command],
                BuildCliCommandStatus.Invalid,
                "Evidence output path is unsafe or outside ccgs-data/production/qa/evidence/.",
                [
                    Issue(
                        "gf.build.cli.evidence_path_unsafe",
                        "Error",
                        "GF-BUILD evidence path must be a repository-relative Markdown path under ccgs-data/production/qa/evidence/.",
                        "Pass --evidence ccgs-data/production/qa/evidence/<name>.md.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["evidence_path"] = Sanitize(request.EvidencePath)
                        })
                ]);
        }

        var profileLoad = LoadProfile(request);
        if (profileLoad.Profile is null)
        {
            return WriteEvidenceIfRequested(Result(
                request,
                command,
                StageNames[command],
                profileLoad.Status,
                profileLoad.Summary,
                profileLoad.Issues), request);
        }

        var profile = profileLoad.Profile;
        var result = command.ToLowerInvariant() switch
        {
            "gf-build-validate-profile" => ValidateProfile(request, profile, profileLoad.Issues),
            "gf-build-metadata" => GenerateMetadata(request, profile),
            "gf-build-manifest" => GenerateManifest(request, profile),
            "gf-build-preflight" => RunPreflight(request, profile),
            "gf-build-export-dry-run" => RunExportBoundary(request, profile),
            "gf-build-evidence" => GenerateEvidence(request, profile, profileLoad.Issues),
            _ => Result(request, command, "Unknown", BuildCliCommandStatus.Invalid, "Unknown GF-BUILD command.", [])
        };

        return WriteEvidenceIfRequested(result, request);
    }

    private static BuildCliCommandResult HelpResult(BuildCliCommandRequest request)
    {
        var lines = new List<string>
        {
            "GF-BUILD Minimal Commands",
            "Usage: GameFrameworkManager.Cli <projectRoot> gf-build-<command> --profile <profile.json> [options]",
            "Commands:",
            "- gf-build-validate-profile: parse and validate the selected release profile.",
            "- gf-build-metadata: generate GF-VERSION build-info metadata.",
            "- gf-build-manifest: generate GF-RESOURCE baseline resource manifest.",
            "- gf-build-preflight: validate toolchain, generated config, package, SDK, and diagnostics boundaries.",
            "- gf-build-export-dry-run: validate export preset/platform boundary without invoking Godot export by default.",
            "- gf-build-evidence: write the GF-BUILD command matrix and current profile summary.",
            "Required profile fields: profileId, targetPlatform, channel, environment, buildMode, appVersion, buildNumber, resourceManifestVersion.",
            "Common options: --profile, --evidence, --build-info-output, --resource-manifest-output, --export-presets, --dry-run, --export-artifact, --godot-bin, --approved-platform-sdk.",
            "Manual blockers: missing Godot export templates, missing export preset, missing generated artifacts, unapproved Platform SDK, signing/notarization/store/CDN handoff."
        };

        return new BuildCliCommandResult
        {
            CommandName = "gf-build-help",
            Stage = "Help",
            Status = BuildCliCommandStatus.Success,
            ExitCode = ExitSuccess,
            Summary = "GF-BUILD help generated.",
            EvidencePath = NormalizeEvidencePath(request.EvidencePath),
            OutputLines = lines
        };
    }

    private static BuildCliCommandResult ValidateProfile(
        BuildCliCommandRequest request,
        BuildProfile profile,
        IReadOnlyList<BuildCliCommandIssue> profileIssues)
    {
        var status = profileIssues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase))
            ? BuildCliCommandStatus.Blocked
            : profileIssues.Count > 0
                ? BuildCliCommandStatus.Warning
                : BuildCliCommandStatus.Success;

        return Result(
            request,
            "gf-build-validate-profile",
            "Profile Validation",
            status,
            status == BuildCliCommandStatus.Success ? "Build profile is valid." : "Build profile produced diagnostics.",
            profileIssues,
            profile);
    }

    private static BuildCliCommandResult GenerateMetadata(BuildCliCommandRequest request, BuildProfile profile)
    {
        var result = new BuildInfoGenerator().Generate(profile, BuildInfoOptions(request));
        var status = result.Succeeded
            ? BuildCliCommandStatus.Success
            : BuildCliCommandStatus.Blocked;

        return Result(
            request,
            "gf-build-metadata",
            "Metadata",
            status,
            result.Succeeded
                ? $"Build-info metadata {result.Status.ToString().ToLowerInvariant()} at {result.OutputPath}."
                : "Build-info metadata generation failed.",
            result.Issues.Select(ToIssue).ToArray(),
            profile,
            buildInfoPath: result.OutputPath);
    }

    private static BuildCliCommandResult GenerateManifest(BuildCliCommandRequest request, BuildProfile profile)
    {
        var entries = request.ResourceCatalogEntries.Count > 0
            ? request.ResourceCatalogEntries
            : DefaultResourceCatalogEntries();
        var result = new ResourceManifestGenerator().Generate(profile, ResourceManifestOptions(request), entries);
        var status = result.Succeeded
            ? BuildCliCommandStatus.Success
            : BuildCliCommandStatus.Blocked;

        return Result(
            request,
            "gf-build-manifest",
            "Resource Assembly",
            status,
            result.Succeeded
                ? $"Baseline resource manifest {result.Status.ToString().ToLowerInvariant()} at {result.OutputPath}."
                : "Baseline resource manifest generation failed.",
            result.Issues.Select(ToIssue).ToArray(),
            profile,
            resourceManifestPath: result.OutputPath);
    }

    private static BuildCliCommandResult RunPreflight(BuildCliCommandRequest request, BuildProfile profile)
    {
        var report = new BuildPreflightService().Validate(profile, PreflightOptions(request));
        var status = report.Status switch
        {
            BuildPreflightStatus.Passed => BuildCliCommandStatus.Success,
            BuildPreflightStatus.Warning => BuildCliCommandStatus.Warning,
            BuildPreflightStatus.NotRun => BuildCliCommandStatus.ManualRequired,
            _ => BuildCliCommandStatus.Blocked
        };

        var issues = report.Issues.Select(ToIssue).ToList();
        foreach (var check in report.Checks)
        {
            issues.Add(Issue(
                "gf.build.cli.preflight_check",
                check.Status.ToString(),
                check.Summary,
                "Review the preflight check before export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["check_id"] = check.CheckId,
                    ["check_name"] = Sanitize(check.Name),
                    ["status"] = check.Status.ToString()
                }));
        }

        return Result(
            request,
            "gf-build-preflight",
            "Preflight",
            status,
            $"Preflight completed with status {report.Status}.",
            issues,
            profile);
    }

    private static BuildCliCommandResult RunExportBoundary(BuildCliCommandRequest request, BuildProfile profile)
    {
        var report = new BuildExportBoundaryService().Validate(profile, ExportOptions(request));
        var status = report.Status switch
        {
            BuildExportBoundaryStatus.Passed => BuildCliCommandStatus.Success,
            BuildExportBoundaryStatus.Warning => BuildCliCommandStatus.Warning,
            BuildExportBoundaryStatus.NotRun => BuildCliCommandStatus.ManualRequired,
            _ => BuildCliCommandStatus.Blocked
        };

        var issues = report.Issues.Select(ToIssue).ToList();
        foreach (var check in report.Checks)
        {
            issues.Add(Issue(
                "gf.build.cli.export_check",
                check.Status.ToString(),
                check.Summary,
                "Review the export boundary check before real export.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["check_id"] = check.CheckId,
                    ["check_name"] = Sanitize(check.Name),
                    ["status"] = check.Status.ToString()
                }));
        }

        return Result(
            request,
            "gf-build-export-dry-run",
            "Export",
            status,
            $"Export boundary completed with status {report.Status}.",
            issues,
            profile);
    }

    private static BuildCliCommandResult GenerateEvidence(
        BuildCliCommandRequest request,
        BuildProfile profile,
        IReadOnlyList<BuildCliCommandIssue> profileIssues)
    {
        var status = profileIssues.Any(issue => issue.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase))
            ? BuildCliCommandStatus.Blocked
            : profileIssues.Count > 0
                ? BuildCliCommandStatus.Warning
                : BuildCliCommandStatus.Success;

        return Result(
            request,
            "gf-build-evidence",
            "Evidence",
            status,
            "GF-BUILD command matrix evidence generated.",
            profileIssues,
            profile);
    }

    private static ProfileLoadResult LoadProfile(BuildCliCommandRequest request)
    {
        var repositoryRoot = ResolveRepositoryRoot(request.RepositoryRoot);
        if (string.IsNullOrWhiteSpace(request.ProfilePath))
        {
            return new ProfileLoadResult(
                null,
                BuildCliCommandStatus.Invalid,
                "Missing required --profile argument.",
                [
                    Issue(
                        "gf.build.cli.profile_missing_argument",
                        "Error",
                        "GF-BUILD command requires --profile.",
                        "Pass a repository-relative release profile JSON path.",
                        new Dictionary<string, string>(StringComparer.Ordinal))
                ]);
        }

        if (!TryResolveInside(repositoryRoot, request.ProfilePath, out var profilePath, out var profileRelativePath))
        {
            return new ProfileLoadResult(
                null,
                BuildCliCommandStatus.Invalid,
                "Profile path is unsafe.",
                [
                    Issue(
                        "gf.build.cli.profile_path_unsafe",
                        "Error",
                        "Profile path is blank, secret-like, absolute, or outside the repository.",
                        "Use a repository-relative profile path.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["profile_path"] = Sanitize(request.ProfilePath)
                        })
                ]);
        }

        if (!File.Exists(profilePath))
        {
            return new ProfileLoadResult(
                null,
                BuildCliCommandStatus.Blocked,
                "Profile file is missing.",
                [
                    Issue(
                        "gf.build.cli.profile_missing",
                        "Error",
                        "Release profile JSON was not found.",
                        "Create or pass a valid GF-BUILD release profile before running the command.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["profile_path"] = profileRelativePath
                        })
                ]);
        }

        var parseResult = new BuildProfileSchemaParser().ParseJson(File.ReadAllText(profilePath));
        var issues = parseResult.Report.Issues.Select(ToIssue).ToList();
        if (parseResult.Profile is null)
        {
            return new ProfileLoadResult(null, BuildCliCommandStatus.Blocked, "Profile JSON could not be parsed.", issues);
        }

        return new ProfileLoadResult(
            parseResult.Profile,
            parseResult.Report.Status == BuildProfileValidationStatus.Blocking
                ? BuildCliCommandStatus.Blocked
                : parseResult.Report.Status == BuildProfileValidationStatus.Warning
                    ? BuildCliCommandStatus.Warning
                    : BuildCliCommandStatus.Success,
            parseResult.Report.Status == BuildProfileValidationStatus.Valid
                ? "Profile loaded."
                : "Profile loaded with diagnostics.",
            issues);
    }

    private static BuildCliCommandResult WriteEvidenceIfRequested(BuildCliCommandResult result, BuildCliCommandRequest request)
    {
        if (result.CommandName.Equals("gf-build-help", StringComparison.OrdinalIgnoreCase))
        {
            return result;
        }

        if (string.IsNullOrWhiteSpace(result.EvidencePath))
        {
            return result;
        }

        try
        {
            var repositoryRoot = ResolveRepositoryRoot(request.RepositoryRoot);
            if (!Directory.Exists(repositoryRoot))
            {
                return result;
            }

            if (!TryResolveEvidencePath(repositoryRoot, result.EvidencePath, out var evidencePath, out _))
            {
                return result;
            }

            var directory = Path.GetDirectoryName(evidencePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(evidencePath, CreateEvidenceMarkdown(result), Encoding.UTF8);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return WithEvidenceWriteFailure(result, request, ex);
        }

        return result;
    }

    private static BuildCliCommandResult WithEvidenceWriteFailure(
        BuildCliCommandResult result,
        BuildCliCommandRequest request,
        Exception exception)
    {
        var issues = result.Issues.Concat(
            [
                Issue(
                    "gf.build.cli.evidence_write_failed",
                    "Error",
                    "GF-BUILD evidence could not be written.",
                    "Fix the evidence output path or filesystem permissions, then rerun the command.",
                    new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["evidence_path"] = result.EvidencePath,
                        ["exception_type"] = exception.GetType().Name
                    })
            ]).ToArray();

        var profile = new BuildProfile
        {
            ProfileId = result.ProfileId,
            TargetPlatform = result.TargetPlatform
        };
        var outputLines = CreateOutputLines(
            request,
            result.CommandName,
            result.Stage,
            BuildCliCommandStatus.Blocked,
            "GF-BUILD evidence write failed.",
            issues,
            profile,
            result.BuildInfoPath,
            result.ResourceManifestPath,
            result.EvidencePath);

        return new BuildCliCommandResult
        {
            CommandName = result.CommandName,
            Stage = result.Stage,
            Status = BuildCliCommandStatus.Blocked,
            ExitCode = ExitBlocked,
            Summary = "GF-BUILD evidence write failed.",
            ProfileId = result.ProfileId,
            TargetPlatform = result.TargetPlatform,
            BuildInfoPath = result.BuildInfoPath,
            ResourceManifestPath = result.ResourceManifestPath,
            EvidencePath = result.EvidencePath,
            OutputLines = outputLines,
            Issues = issues
        };
    }

    private static BuildCliCommandResult Result(
        BuildCliCommandRequest request,
        string command,
        string stage,
        BuildCliCommandStatus status,
        string summary,
        IReadOnlyList<BuildCliCommandIssue> issues,
        BuildProfile? profile = null,
        string buildInfoPath = "",
        string resourceManifestPath = "")
    {
        var evidencePath = NormalizeEvidencePath(request.EvidencePath);
        var outputLines = CreateOutputLines(request, command, stage, status, summary, issues, profile, buildInfoPath, resourceManifestPath, evidencePath);
        return new BuildCliCommandResult
        {
            CommandName = command,
            Stage = stage,
            Status = status,
            ExitCode = ExitCodeFor(status),
            Summary = Sanitize(summary),
            ProfileId = Sanitize(profile?.ProfileId),
            TargetPlatform = Sanitize(profile?.TargetPlatform),
            BuildInfoPath = Sanitize(string.IsNullOrWhiteSpace(buildInfoPath) ? request.BuildInfoOutputPath : buildInfoPath),
            ResourceManifestPath = Sanitize(string.IsNullOrWhiteSpace(resourceManifestPath) ? request.ResourceManifestOutputPath : resourceManifestPath),
            EvidencePath = evidencePath,
            OutputLines = outputLines,
            Issues = issues.ToList()
        };
    }

    private static IReadOnlyList<string> CreateOutputLines(
        BuildCliCommandRequest request,
        string command,
        string stage,
        BuildCliCommandStatus status,
        string summary,
        IReadOnlyList<BuildCliCommandIssue> issues,
        BuildProfile? profile,
        string buildInfoPath,
        string resourceManifestPath,
        string evidencePath)
    {
        var lines = new List<string>
        {
            "GF-BUILD Command Result",
            $"Command: {command}",
            $"Stage: {stage}",
            $"Status: {status}",
            $"Exit Code: {ExitCodeFor(status)}",
            $"Summary: {Sanitize(summary)}",
            $"Profile Id: {Sanitize(profile?.ProfileId)}",
            $"Target Platform: {Sanitize(profile?.TargetPlatform)}",
            $"Profile Path: {Sanitize(request.ProfilePath)}",
            $"Build Info Output: {Sanitize(string.IsNullOrWhiteSpace(buildInfoPath) ? request.BuildInfoOutputPath : buildInfoPath)}",
            $"Resource Manifest Output: {Sanitize(string.IsNullOrWhiteSpace(resourceManifestPath) ? request.ResourceManifestOutputPath : resourceManifestPath)}",
            $"Export Presets: {Sanitize(request.ExportPresetsPath)}",
            $"Evidence Output: {evidencePath}",
            $"Dry Run: {(request.DryRun ? "yes" : "no")}",
            "Manual Blockers: export templates, signing/notarization, store upload, CDN upload, unapproved Platform SDKs"
        };

        if (request.ArgumentLabels.Count > 0)
        {
            lines.Add("Arguments: " + string.Join(" ", request.ArgumentLabels.Select(Sanitize)));
        }

        if (issues.Count == 0)
        {
            lines.Add("Issues: none");
            return lines;
        }

        lines.Add("Issues:");
        foreach (var issue in issues)
        {
            lines.Add($"- {issue.Severity}: {issue.Code} - {issue.Message}");
        }

        return lines;
    }

    private static string CreateEvidenceMarkdown(BuildCliCommandResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# GF-BUILD BuildCLI Minimal Commands Evidence");
        builder.AppendLine();
        builder.AppendLine("## Verdict");
        builder.AppendLine();
        builder.AppendLine($"- Command: `{result.CommandName}`");
        builder.AppendLine($"- Stage: `{result.Stage}`");
        builder.AppendLine($"- Status: `{result.Status}`");
        builder.AppendLine($"- Exit Code: `{result.ExitCode}`");
        builder.AppendLine($"- Profile Id: `{result.ProfileId}`");
        builder.AppendLine($"- Target Platform: `{result.TargetPlatform}`");
        builder.AppendLine($"- Build Info Output: `{result.BuildInfoPath}`");
        builder.AppendLine($"- Resource Manifest Output: `{result.ResourceManifestPath}`");
        builder.AppendLine();
        builder.AppendLine("## Command Matrix");
        builder.AppendLine();
        builder.AppendLine("Deterministic exit policy: 0 success, 3 warning, 4 not-run/manual, 1 blocker, 2 invalid command or argument usage.");
        builder.AppendLine();
        builder.AppendLine("| Command | Stage | Shared service boundary | Exit policy |");
        builder.AppendLine("|---|---|---|---|");
        builder.AppendLine("| `gf-build-validate-profile` | Profile Validation | `BuildProfileSchemaParser` / `BuildProfileValidator` | 0 success, 3 warning, 1 blocker |");
        builder.AppendLine("| `gf-build-metadata` | Metadata | `BuildInfoGenerator` | 0 generated/unchanged, 1 blocker |");
        builder.AppendLine("| `gf-build-manifest` | Resource Assembly | `ResourceManifestGenerator` | 0 generated/unchanged, 1 blocker |");
        builder.AppendLine("| `gf-build-preflight` | Preflight | `BuildPreflightService` | 0 passed, 3 warning, 4 not-run/manual, 1 blocker |");
        builder.AppendLine("| `gf-build-export-dry-run` | Export | `BuildExportBoundaryService` | 0 passed, 3 warning, 4 not-run/manual, 1 blocker |");
        builder.AppendLine("| `gf-build-evidence` | Evidence | `BuildCliCommandService` evidence writer | 0 written, 1 blocker |");
        builder.AppendLine();
        builder.AppendLine("## Output Boundaries");
        builder.AppendLine();
        builder.AppendLine("- Evidence is written under `ccgs-data/production/qa/evidence/`.");
        builder.AppendLine("- CLI output uses profile id, target platform, repository-relative output paths, dry-run/export evidence, and manual blockers.");
        builder.AppendLine("- Signing secrets, account tokens, machine-local absolute paths, runtime `GameFrameworkRoot`, Project Default adapters, Optional packages, and Platform SDK runtime APIs are not required by these commands.");
        builder.AppendLine("- Real Godot export, signing/notarization, store upload, CDN upload, and concrete Platform SDK runtime adapters remain deferred.");
        builder.AppendLine();
        builder.AppendLine("## Issues");
        builder.AppendLine();
        if (result.Issues.Count == 0)
        {
            builder.AppendLine("- None.");
        }
        else
        {
            foreach (var issue in result.Issues)
            {
                builder.AppendLine($"- `{issue.Severity}` `{issue.Code}`: {issue.Message}");
            }
        }

        return builder.ToString();
    }

    private static BuildInfoGenerationOptions BuildInfoOptions(BuildCliCommandRequest request)
    {
        return new BuildInfoGenerationOptions
        {
            RepositoryRoot = request.RepositoryRoot,
            OutputPath = request.BuildInfoOutputPath,
            FrameworkVersion = request.FrameworkVersion,
            ConfigBuildId = request.ConfigBuildId,
            BuildId = request.BuildId,
            AllowReleaseAuthoritative = request.AllowReleaseAuthoritative
        };
    }

    private static ResourceManifestGenerationOptions ResourceManifestOptions(BuildCliCommandRequest request)
    {
        return new ResourceManifestGenerationOptions
        {
            RepositoryRoot = request.RepositoryRoot,
            OutputPath = request.ResourceManifestOutputPath,
            ConfigBuildId = request.ConfigBuildId,
            BuildId = request.BuildId
        };
    }

    private static BuildPreflightOptions PreflightOptions(BuildCliCommandRequest request)
    {
        return new BuildPreflightOptions
        {
            RepositoryRoot = request.RepositoryRoot,
            BuildInfoPath = request.BuildInfoOutputPath,
            Godot = request.Godot,
            DotNet = request.DotNet,
            ApprovedPlatformSdkPackages = request.ApprovedPlatformSdkPackages,
            DiagnosticContext = request.DiagnosticContext
        };
    }

    private static BuildExportBoundaryOptions ExportOptions(BuildCliCommandRequest request)
    {
        return new BuildExportBoundaryOptions
        {
            RepositoryRoot = request.RepositoryRoot,
            ExportPresetsPath = request.ExportPresetsPath,
            BuildInfoPath = request.BuildInfoOutputPath,
            ResourceManifestPath = request.ResourceManifestOutputPath,
            Godot = request.Godot,
            ExportInvocation = ResolveExportInvocation(request),
            ApprovedPlatformSdkPackages = request.ApprovedPlatformSdkPackages,
            SigningContext = request.SigningContext
        };
    }

    private static BuildExportInvocationEvidence ResolveExportInvocation(BuildCliCommandRequest request)
    {
        if (request.DryRun)
        {
            return BuildExportInvocationEvidence.DryRun("GF-BUILD minimal command ran export boundary as dry-run evidence.");
        }

        return string.IsNullOrWhiteSpace(request.ExportedArtifactPath)
            ? BuildExportInvocationEvidence.NotRun("Real Godot export invocation was not supplied to the minimal GF-BUILD command.")
            : BuildExportInvocationEvidence.Invoked(request.ExportedArtifactPath, "GF-BUILD minimal command received external export artifact evidence.");
    }

    private static IReadOnlyList<ResourceManifestCatalogEntryDefinition> DefaultResourceCatalogEntries()
    {
        return
        [
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "scene.default.loading",
                LogicalType = "scene",
                BaselinePath = "res://scenes/default/Loading.tscn",
                ExpectedType = "PackedScene",
                LoadMode = "deferred_synchronous",
                CachePolicy = "scene_transition",
                Source = "built_in",
                PackageId = "project_default",
                RequiredForBoot = true
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "scene.default.main_menu",
                LogicalType = "scene",
                BaselinePath = "res://scenes/default/MainMenu.tscn",
                ExpectedType = "PackedScene",
                LoadMode = "deferred_synchronous",
                CachePolicy = "scene_transition",
                Source = "built_in",
                PackageId = "project_default",
                Dependencies = ["ui.default.home"],
                RequiredForBoot = true
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "ui.default.home",
                LogicalType = "ui",
                BaselinePath = "res://addons/game_framework/fairygui/FrameworkHome/FrameworkHome_fui.bytes",
                ExpectedType = "Bytes",
                LoadMode = "deferred_synchronous",
                CachePolicy = "session",
                Source = "editor_authored",
                PackageId = "fairygui_template"
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "config.project_default.startup",
                LogicalType = "config",
                BaselinePath = "res://addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes",
                ExpectedType = "Bytes",
                LoadMode = "synchronous",
                CachePolicy = "permanent",
                Source = "generated_config",
                PackageId = "project_default",
                RequiredForBoot = true
            }
        ];
    }

    private static int ExitCodeFor(BuildCliCommandStatus status)
    {
        return status switch
        {
            BuildCliCommandStatus.Success => ExitSuccess,
            BuildCliCommandStatus.Warning => ExitWarning,
            BuildCliCommandStatus.ManualRequired => ExitManualRequired,
            BuildCliCommandStatus.Blocked => ExitBlocked,
            _ => ExitInvalid
        };
    }

    private static string NormalizeCommand(string command)
    {
        return string.IsNullOrWhiteSpace(command)
            ? string.Empty
            : command.Trim().ToLowerInvariant();
    }

    private static string ResolveRepositoryRoot(string repositoryRoot)
    {
        return string.IsNullOrWhiteSpace(repositoryRoot)
            ? Path.GetFullPath(Directory.GetCurrentDirectory())
            : Path.GetFullPath(repositoryRoot);
    }

    private static bool TryResolveInside(
        string repositoryRoot,
        string relativePath,
        out string fullPath,
        out string normalizedRelativePath)
    {
        fullPath = string.Empty;
        normalizedRelativePath = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath) ||
            Path.IsPathRooted(relativePath) ||
            BuildProfileValidator.ContainsUnsafeValue(relativePath))
        {
            return false;
        }

        var root = Path.GetFullPath(repositoryRoot);
        var candidate = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!candidate.Equals(root, StringComparison.Ordinal) &&
            !candidate.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            return false;
        }

        fullPath = candidate;
        normalizedRelativePath = Path.GetRelativePath(root, candidate).Replace(Path.DirectorySeparatorChar, '/');
        return true;
    }

    private static bool TryResolveEvidencePath(
        string repositoryRoot,
        string evidencePath,
        out string fullPath,
        out string normalizedRelativePath)
    {
        if (!TryResolveInside(repositoryRoot, string.IsNullOrWhiteSpace(evidencePath) ? DefaultEvidencePath : evidencePath, out fullPath, out normalizedRelativePath))
        {
            return false;
        }

        return normalizedRelativePath.StartsWith(EvidencePrefix, StringComparison.Ordinal) &&
               normalizedRelativePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeEvidencePath(string evidencePath)
    {
        return string.IsNullOrWhiteSpace(evidencePath)
            ? DefaultEvidencePath
            : Sanitize(evidencePath);
    }

    private static string Sanitize(string? value)
    {
        return BuildProfileValidator.SanitizeDiagnosticValue(value);
    }

    private static BuildCliCommandIssue ToIssue(BuildProfileIssue issue)
    {
        return Issue(issue.Code, issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning", issue.Message, issue.Action, issue.Context);
    }

    private static BuildCliCommandIssue ToIssue(BuildInfoGenerationIssue issue)
    {
        return Issue(issue.Code, issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning", issue.Message, issue.Action, issue.Context);
    }

    private static BuildCliCommandIssue ToIssue(ResourceManifestGenerationIssue issue)
    {
        return Issue(issue.Code, issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning", issue.Message, issue.Action, issue.Context);
    }

    private static BuildCliCommandIssue ToIssue(BuildPreflightIssue issue)
    {
        return Issue(issue.Code, issue.Severity == BuildPreflightIssueSeverity.Blocking ? "Error" : "Warning", issue.Message, issue.Action, issue.Context);
    }

    private static BuildCliCommandIssue ToIssue(BuildExportIssue issue)
    {
        return Issue(issue.Code, issue.Severity == BuildExportIssueSeverity.Blocking ? "Error" : "Warning", issue.Message, issue.Action, issue.Context);
    }

    private static BuildCliCommandIssue Issue(
        string code,
        string severity,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildCliCommandIssue
        {
            Code = Sanitize(code),
            Severity = Sanitize(severity),
            Message = Sanitize(message),
            Action = Sanitize(action),
            Context = context.ToDictionary(pair => Sanitize(pair.Key), pair => Sanitize(pair.Value), StringComparer.Ordinal)
        };
    }

    private sealed record ProfileLoadResult(
        BuildProfile? Profile,
        BuildCliCommandStatus Status,
        string Summary,
        IReadOnlyList<BuildCliCommandIssue> Issues);
}
