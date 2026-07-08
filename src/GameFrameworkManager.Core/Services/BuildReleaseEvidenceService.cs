using System.Text;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

/// <summary>
/// Aggregates GF-BUILD release profile, generated artifact, preflight, export boundary, CLI, and publish handoff evidence.
/// </summary>
public sealed class BuildReleaseEvidenceService
{
    private const string EvidencePrefix = "ccgs-data/production/qa/evidence/";

    /// <summary>Generates final GF-BUILD release evidence for a selected profile.</summary>
    public BuildReleaseEvidenceReport Generate(BuildProfile profile, BuildReleaseEvidenceOptions options)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(options);

        var stages = new List<BuildReleaseEvidenceStage>();
        var profileReport = new BuildProfileValidator().Validate(profile);
        stages.Add(Stage(
            "profile-validation",
            "Profile Validation",
            StatusFromProfile(profileReport.Status),
            profileReport.Status == BuildProfileValidationStatus.Valid
                ? "Release profile schema is valid."
                : "Release profile produced diagnostics.",
            "BuildProfileValidator",
            profileReport.Issues.Select(issue => Issue("profile-validation", issue)).ToArray()));

        var buildInfoResult = new BuildInfoGenerator().Generate(profile, BuildInfoOptions(options));
        stages.Add(Stage(
            "build-info-generation",
            "Build Info Generation",
            buildInfoResult.Succeeded ? BuildReleaseStageStatus.Passed : BuildReleaseStageStatus.Blocked,
            buildInfoResult.Succeeded
                ? $"GF-VERSION build-info {buildInfoResult.Status.ToString().ToLowerInvariant()} at {buildInfoResult.OutputPath}."
                : "GF-VERSION build-info generation failed.",
            "BuildInfoGenerator",
            buildInfoResult.Issues.Select(issue => Issue("build-info-generation", issue)).ToArray()));

        var resourceManifestResult = new ResourceManifestGenerator().Generate(
            profile,
            ResourceManifestOptions(options),
            options.ResourceCatalogEntries.Count > 0 ? options.ResourceCatalogEntries : DefaultResourceCatalogEntries());
        stages.Add(Stage(
            "resource-manifest-generation",
            "Resource Manifest Generation",
            resourceManifestResult.Succeeded ? BuildReleaseStageStatus.Passed : BuildReleaseStageStatus.Blocked,
            resourceManifestResult.Succeeded
                ? $"GF-RESOURCE baseline manifest {resourceManifestResult.Status.ToString().ToLowerInvariant()} at {resourceManifestResult.OutputPath}."
                : "GF-RESOURCE baseline manifest generation failed.",
            "ResourceManifestGenerator",
            resourceManifestResult.Issues.Select(issue => Issue("resource-manifest-generation", issue)).ToArray()));

        var preflightReport = new BuildPreflightService().Validate(profile, PreflightOptions(options));
        stages.Add(Stage(
            "preflight",
            "Preflight",
            StatusFromPreflight(preflightReport.Status),
            $"Preflight completed with status {preflightReport.Status}.",
            "BuildPreflightService",
            preflightReport.Issues.Select(issue => Issue("preflight", issue)).ToArray()));

        var exportReport = new BuildExportBoundaryService().Validate(profile, ExportOptions(options));
        stages.Add(Stage(
            "export-boundary",
            "Export Boundary",
            StatusFromExportBoundary(exportReport.Status, options),
            $"Export boundary completed with status {exportReport.Status}.",
            "BuildExportBoundaryService",
            exportReport.Issues.Select(issue => Issue("export-boundary", issue)).ToArray()));

        stages.Add(RunCliEvidenceStage(options));
        stages.Add(PostflightStage(options));

        var deferred = DefaultDeferredCapabilities();
        var issues = stages.SelectMany(stage => stage.Issues).ToList();
        var evidencePath = NormalizePath(options.EvidencePath);
        var buildTestEvidencePath = NormalizePath(options.BuildTestEvidencePath);
        var report = CreateReport(
            profile,
            options,
            stages,
            deferred,
            issues,
            evidencePath,
            buildTestEvidencePath);

        if (!options.WriteEvidence)
        {
            return report;
        }

        return WriteEvidence(report, options);
    }

    private static BuildReleaseEvidenceReport WriteEvidence(
        BuildReleaseEvidenceReport report,
        BuildReleaseEvidenceOptions options)
    {
        var issues = report.Issues.ToList();
        var stages = report.Stages.ToList();

        if (!TryResolveEvidencePath(options.RepositoryRoot, report.EvidencePath, out var evidencePath, out _))
        {
            issues.Add(Issue(
                "evidence-write",
                "gf.build.release.evidence_path_unsafe",
                "Error",
                "Release evidence path is unsafe or outside ccgs-data/production/qa/evidence/.",
                "Write GF-BUILD release evidence under ccgs-data/production/qa/evidence/.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["evidence_path"] = Sanitize(report.EvidencePath)
                }));
            stages.Add(Stage(
                "evidence-write",
                "Evidence Write",
                BuildReleaseStageStatus.Blocked,
                "Final release evidence path is unsafe.",
                "BuildReleaseEvidenceService",
                [issues[^1]]));
            return WithWriteResult(report, stages, issues, BuildReleaseEvidenceStatus.Blocked);
        }

        if (!TryResolveEvidencePath(options.RepositoryRoot, report.BuildTestEvidencePath, out var buildTestEvidencePath, out _))
        {
            issues.Add(Issue(
                "build-test-evidence-write",
                "gf.build.release.build_test_evidence_path_unsafe",
                "Error",
                "Build/test evidence path is unsafe or outside ccgs-data/production/qa/evidence/.",
                "Write GF-BUILD build/test evidence under ccgs-data/production/qa/evidence/.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["evidence_path"] = Sanitize(report.BuildTestEvidencePath)
                }));
            stages.Add(Stage(
                "build-test-evidence-write",
                "Build/Test Evidence Write",
                BuildReleaseStageStatus.Blocked,
                "Build/test evidence path is unsafe.",
                "BuildReleaseEvidenceService",
                [issues[^1]]));
            return WithWriteResult(report, stages, issues, BuildReleaseEvidenceStatus.Blocked);
        }

        try
        {
            var releaseMarkdown = CreateReleaseEvidenceMarkdown(report);
            var buildTestMarkdown = CreateBuildTestEvidenceMarkdown(report, options);
            WriteEvidenceFile(buildTestEvidencePath, buildTestMarkdown);
            WriteEvidenceFile(evidencePath, releaseMarkdown);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            issues.Add(Issue(
                "evidence-write",
                "gf.build.release.evidence_write_failed",
                "Error",
                "Release evidence could not be written.",
                "Fix the evidence output path or filesystem permissions, then rerun GF-BUILD evidence.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["exception_type"] = ex.GetType().Name
                }));
            stages.Add(Stage(
                "evidence-write",
                "Evidence Write",
                BuildReleaseStageStatus.Blocked,
                "Final release evidence write failed.",
                "BuildReleaseEvidenceService",
                [issues[^1]]));
            var blockedReport = WithWriteResult(report, stages, issues, BuildReleaseEvidenceStatus.Blocked);
            TryWriteBlockedBuildTestEvidence(buildTestEvidencePath, blockedReport, options);
            TryWriteBlockedReleaseEvidence(evidencePath, blockedReport);
            return blockedReport;
        }

        return report;
    }

    private static void WriteEvidenceFile(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, Encoding.UTF8);
    }

    private static void TryWriteBlockedReleaseEvidence(string evidencePath, BuildReleaseEvidenceReport report)
    {
        try
        {
            WriteEvidenceFile(evidencePath, CreateReleaseEvidenceMarkdown(report));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // If the same filesystem failure blocks the diagnostic rewrite, return the blocked report
            // and avoid writing a misleading successful release evidence file.
        }
    }

    private static void TryWriteBlockedBuildTestEvidence(
        string buildTestEvidencePath,
        BuildReleaseEvidenceReport report,
        BuildReleaseEvidenceOptions options)
    {
        try
        {
            WriteEvidenceFile(buildTestEvidencePath, CreateBuildTestEvidenceMarkdown(report, options));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The returned blocked report remains authoritative if the failed path is the build/test
            // evidence file itself.
        }
    }

    private static BuildReleaseEvidenceReport CreateReport(
        BuildProfile profile,
        BuildReleaseEvidenceOptions options,
        IReadOnlyList<BuildReleaseEvidenceStage> stages,
        IReadOnlyList<BuildReleaseDeferredCapability> deferred,
        IReadOnlyList<BuildReleaseEvidenceIssue> issues,
        string evidencePath,
        string buildTestEvidencePath)
    {
        return new BuildReleaseEvidenceReport
        {
            Status = AggregateStatus(stages),
            ProfileId = Sanitize(profile.ProfileId),
            TargetPlatform = Sanitize(profile.TargetPlatform),
            Channel = Sanitize(profile.Channel),
            Environment = Sanitize(profile.Environment),
            BuildMode = Sanitize(profile.BuildMode),
            IncludeProjectDefault = profile.IncludeProjectDefault,
            SelectedOptionalPackages = profile.SelectedOptionalPackages.Select(Sanitize).ToArray(),
            SelectedPlatformSdkPackages = profile.SelectedPlatformSdkPackages.Select(Sanitize).ToArray(),
            SigningProfileId = Sanitize(profile.SigningProfileId),
            BuildInfoPath = Sanitize(options.BuildInfoOutputPath),
            ResourceManifestPath = Sanitize(options.ResourceManifestOutputPath),
            EvidencePath = evidencePath,
            BuildTestEvidencePath = buildTestEvidencePath,
            Stages = stages.ToList(),
            DeferredCapabilities = deferred.ToList(),
            Issues = issues.ToList()
        };
    }

    private static BuildReleaseEvidenceReport WithWriteResult(
        BuildReleaseEvidenceReport report,
        IReadOnlyList<BuildReleaseEvidenceStage> stages,
        IReadOnlyList<BuildReleaseEvidenceIssue> issues,
        BuildReleaseEvidenceStatus status)
    {
        return new BuildReleaseEvidenceReport
        {
            Status = status,
            ProfileId = report.ProfileId,
            TargetPlatform = report.TargetPlatform,
            Channel = report.Channel,
            Environment = report.Environment,
            BuildMode = report.BuildMode,
            IncludeProjectDefault = report.IncludeProjectDefault,
            SelectedOptionalPackages = report.SelectedOptionalPackages,
            SelectedPlatformSdkPackages = report.SelectedPlatformSdkPackages,
            SigningProfileId = report.SigningProfileId,
            BuildInfoPath = report.BuildInfoPath,
            ResourceManifestPath = report.ResourceManifestPath,
            EvidencePath = report.EvidencePath,
            BuildTestEvidencePath = report.BuildTestEvidencePath,
            Stages = stages.ToList(),
            DeferredCapabilities = report.DeferredCapabilities,
            Issues = issues.ToList()
        };
    }

    private static BuildReleaseEvidenceStage RunCliEvidenceStage(BuildReleaseEvidenceOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ProfilePath))
        {
            return Stage(
                "buildcli-command",
                "BuildCLI Command",
                BuildReleaseStageStatus.NotRun,
                "GF-BUILD CLI evidence command was not run because no profile path was supplied.",
                "BuildCliCommandService",
                [
                    Issue(
                        "buildcli-command",
                        "gf.build.release.cli_profile_path_missing",
                        "Warning",
                        "BuildCLI evidence command requires a repository-relative profile path.",
                        "Pass BuildReleaseEvidenceOptions.ProfilePath to include CLI command proof.",
                        new Dictionary<string, string>(StringComparer.Ordinal))
                ]);
        }

        var result = new BuildCliCommandService().Execute(new BuildCliCommandRequest
        {
            CommandName = "gf-build-evidence",
            RepositoryRoot = options.RepositoryRoot,
            ProfilePath = options.ProfilePath,
            EvidencePath = options.CliEvidencePath,
            BuildInfoOutputPath = options.BuildInfoOutputPath,
            ResourceManifestOutputPath = options.ResourceManifestOutputPath,
            ExportPresetsPath = options.ExportPresetsPath,
            FrameworkVersion = options.FrameworkVersion,
            ConfigBuildId = options.ConfigBuildId,
            BuildId = options.BuildId,
            AllowReleaseAuthoritative = options.AllowReleaseAuthoritative,
            DryRun = options.DryRun,
            ExportedArtifactPath = options.ExportedArtifactPath,
            Godot = options.Godot,
            DotNet = options.DotNet,
            ApprovedPlatformSdkPackages = options.ApprovedPlatformSdkPackages,
            SigningContext = options.SigningContext,
            DiagnosticContext = options.DiagnosticContext,
            ResourceCatalogEntries = options.ResourceCatalogEntries,
            WriteEvidence = false
        });

        return Stage(
            "buildcli-command",
            "BuildCLI Command",
            StatusFromCli(result.Status),
            $"GF-BUILD CLI evidence command completed with status {result.Status}.",
            "BuildCliCommandService",
            result.Issues.Select(issue => Issue("buildcli-command", issue)).ToArray());
    }

    private static BuildReleaseEvidenceStage PostflightStage(BuildReleaseEvidenceOptions options)
    {
        var summary = options.DryRun
            ? "Postflight is a manual handoff because export remained dry-run and publish/upload is deferred."
            : string.IsNullOrWhiteSpace(options.ExportedArtifactPath)
                ? "Postflight is not-run because no exported artifact path was supplied."
                : "Postflight captured external export artifact evidence; publish/upload still remains manual.";
        var status = options.DryRun
            ? BuildReleaseStageStatus.ManualHandoff
            : string.IsNullOrWhiteSpace(options.ExportedArtifactPath)
                ? BuildReleaseStageStatus.NotRun
                : BuildReleaseStageStatus.ManualHandoff;

        return Stage(
            "postflight-handoff",
            "Postflight / Publish Handoff",
            status,
            summary,
            "BuildReleaseEvidenceService",
            []);
    }

    private static BuildInfoGenerationOptions BuildInfoOptions(BuildReleaseEvidenceOptions options)
    {
        return new BuildInfoGenerationOptions
        {
            RepositoryRoot = options.RepositoryRoot,
            OutputPath = options.BuildInfoOutputPath,
            FrameworkVersion = options.FrameworkVersion,
            ConfigBuildId = options.ConfigBuildId,
            BuildId = options.BuildId,
            AllowReleaseAuthoritative = options.AllowReleaseAuthoritative
        };
    }

    private static ResourceManifestGenerationOptions ResourceManifestOptions(BuildReleaseEvidenceOptions options)
    {
        return new ResourceManifestGenerationOptions
        {
            RepositoryRoot = options.RepositoryRoot,
            OutputPath = options.ResourceManifestOutputPath,
            ConfigBuildId = options.ConfigBuildId,
            BuildId = options.BuildId
        };
    }

    private static BuildPreflightOptions PreflightOptions(BuildReleaseEvidenceOptions options)
    {
        return new BuildPreflightOptions
        {
            RepositoryRoot = options.RepositoryRoot,
            BuildInfoPath = options.BuildInfoOutputPath,
            Godot = options.Godot,
            DotNet = options.DotNet,
            ApprovedPlatformSdkPackages = options.ApprovedPlatformSdkPackages,
            DiagnosticContext = options.DiagnosticContext
        };
    }

    private static BuildExportBoundaryOptions ExportOptions(BuildReleaseEvidenceOptions options)
    {
        return new BuildExportBoundaryOptions
        {
            RepositoryRoot = options.RepositoryRoot,
            ExportPresetsPath = options.ExportPresetsPath,
            BuildInfoPath = options.BuildInfoOutputPath,
            ResourceManifestPath = options.ResourceManifestOutputPath,
            Godot = options.Godot,
            ExportInvocation = ResolveExportInvocation(options),
            ApprovedPlatformSdkPackages = options.ApprovedPlatformSdkPackages,
            SigningContext = options.SigningContext
        };
    }

    private static BuildExportInvocationEvidence ResolveExportInvocation(BuildReleaseEvidenceOptions options)
    {
        if (options.DryRun)
        {
            return BuildExportInvocationEvidence.DryRun("GF-BUILD release evidence ran export boundary as dry-run evidence.");
        }

        return string.IsNullOrWhiteSpace(options.ExportedArtifactPath)
            ? BuildExportInvocationEvidence.NotRun("Real Godot export invocation was not supplied to final release evidence.")
            : BuildExportInvocationEvidence.Invoked(options.ExportedArtifactPath, "GF-BUILD release evidence received external export artifact evidence.");
    }

    private static BuildReleaseStageStatus StatusFromProfile(BuildProfileValidationStatus status)
    {
        return status switch
        {
            BuildProfileValidationStatus.Valid => BuildReleaseStageStatus.Passed,
            BuildProfileValidationStatus.Warning => BuildReleaseStageStatus.Warning,
            _ => BuildReleaseStageStatus.Blocked
        };
    }

    private static BuildReleaseStageStatus StatusFromPreflight(BuildPreflightStatus status)
    {
        return status switch
        {
            BuildPreflightStatus.Passed => BuildReleaseStageStatus.Passed,
            BuildPreflightStatus.Warning => BuildReleaseStageStatus.Warning,
            BuildPreflightStatus.NotRun => BuildReleaseStageStatus.NotRun,
            _ => BuildReleaseStageStatus.Blocked
        };
    }

    private static BuildReleaseStageStatus StatusFromExportBoundary(BuildExportBoundaryStatus status, BuildReleaseEvidenceOptions options)
    {
        return status switch
        {
            BuildExportBoundaryStatus.Passed => BuildReleaseStageStatus.Passed,
            BuildExportBoundaryStatus.Warning when options.DryRun => BuildReleaseStageStatus.DryRun,
            BuildExportBoundaryStatus.Warning => BuildReleaseStageStatus.Warning,
            BuildExportBoundaryStatus.NotRun => BuildReleaseStageStatus.NotRun,
            _ => BuildReleaseStageStatus.Blocked
        };
    }

    private static BuildReleaseStageStatus StatusFromCli(BuildCliCommandStatus status)
    {
        return status switch
        {
            BuildCliCommandStatus.Success => BuildReleaseStageStatus.Passed,
            BuildCliCommandStatus.Warning => BuildReleaseStageStatus.Warning,
            BuildCliCommandStatus.ManualRequired => BuildReleaseStageStatus.ManualHandoff,
            _ => BuildReleaseStageStatus.Blocked
        };
    }

    private static BuildReleaseEvidenceStatus AggregateStatus(IReadOnlyList<BuildReleaseEvidenceStage> stages)
    {
        if (stages.Any(stage => stage.Status == BuildReleaseStageStatus.Blocked))
        {
            return BuildReleaseEvidenceStatus.Blocked;
        }

        if (stages.Any(stage => stage.Status == BuildReleaseStageStatus.NotRun))
        {
            return BuildReleaseEvidenceStatus.NotRun;
        }

        if (stages.Any(stage => stage.Status == BuildReleaseStageStatus.ManualHandoff))
        {
            return BuildReleaseEvidenceStatus.ManualHandoff;
        }

        if (stages.Any(stage => stage.Status == BuildReleaseStageStatus.DryRun))
        {
            return BuildReleaseEvidenceStatus.DryRun;
        }

        return stages.Any(stage => stage.Status == BuildReleaseStageStatus.Warning)
            ? BuildReleaseEvidenceStatus.Warning
            : BuildReleaseEvidenceStatus.Passed;
    }

    private static BuildReleaseEvidenceStage Stage(
        string stageId,
        string name,
        BuildReleaseStageStatus status,
        string summary,
        string evidenceSource,
        IReadOnlyList<BuildReleaseEvidenceIssue> issues)
    {
        return new BuildReleaseEvidenceStage
        {
            StageId = Sanitize(stageId),
            Name = Sanitize(name),
            Status = status,
            Summary = Sanitize(summary),
            EvidenceSource = Sanitize(evidenceSource),
            Issues = issues.ToList()
        };
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, BuildProfileIssue issue)
    {
        return Issue(
            stageId,
            issue.Code,
            issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning",
            issue.Message,
            issue.Action,
            issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, BuildInfoGenerationIssue issue)
    {
        return Issue(
            stageId,
            issue.Code,
            issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning",
            issue.Message,
            issue.Action,
            issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, ResourceManifestGenerationIssue issue)
    {
        return Issue(
            stageId,
            issue.Code,
            issue.Severity == BuildProfileIssueSeverity.Blocking ? "Error" : "Warning",
            issue.Message,
            issue.Action,
            issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, BuildPreflightIssue issue)
    {
        return Issue(
            stageId,
            issue.Code,
            issue.Severity == BuildPreflightIssueSeverity.Blocking ? "Error" : "Warning",
            issue.Message,
            issue.Action,
            issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, BuildExportIssue issue)
    {
        return Issue(
            stageId,
            issue.Code,
            issue.Severity == BuildExportIssueSeverity.Blocking ? "Error" : "Warning",
            issue.Message,
            issue.Action,
            issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(string stageId, BuildCliCommandIssue issue)
    {
        return Issue(stageId, issue.Code, issue.Severity, issue.Message, issue.Action, issue.Context);
    }

    private static BuildReleaseEvidenceIssue Issue(
        string stageId,
        string code,
        string severity,
        string message,
        string action,
        IReadOnlyDictionary<string, string> context)
    {
        return new BuildReleaseEvidenceIssue
        {
            StageId = Sanitize(stageId),
            Code = Sanitize(code),
            Severity = Sanitize(severity),
            Message = Sanitize(message),
            Action = Sanitize(action),
            Context = context.ToDictionary(pair => Sanitize(pair.Key), pair => Sanitize(pair.Value), StringComparer.Ordinal)
        };
    }

    private static string CreateReleaseEvidenceMarkdown(BuildReleaseEvidenceReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# GF-BUILD Release Evidence");
        builder.AppendLine();
        builder.AppendLine("## Verdict");
        builder.AppendLine();
        builder.AppendLine($"- Overall Status: `{report.Status}`");
        builder.AppendLine("- Release Readiness: `manual handoff only; not a platform/store/CDN release approval`");
        builder.AppendLine($"- Evidence Path: `{report.EvidencePath}`");
        builder.AppendLine($"- Build/Test Evidence Path: `{report.BuildTestEvidencePath}`");
        builder.AppendLine();
        builder.AppendLine("## Profile Identity");
        builder.AppendLine();
        builder.AppendLine($"- Profile Id: `{report.ProfileId}`");
        builder.AppendLine($"- Target Platform: `{report.TargetPlatform}`");
        builder.AppendLine($"- Channel: `{report.Channel}`");
        builder.AppendLine($"- Environment: `{report.Environment}`");
        builder.AppendLine($"- Build Mode: `{report.BuildMode}`");
        builder.AppendLine($"- Include Project Default: `{(report.IncludeProjectDefault ? "yes" : "no")}`");
        builder.AppendLine($"- Selected Optional Packages: `{JoinOrNone(report.SelectedOptionalPackages)}`");
        builder.AppendLine($"- Selected Platform SDK Packages: `{JoinOrNone(report.SelectedPlatformSdkPackages)}`");
        builder.AppendLine($"- Signing Profile Id: `{(string.IsNullOrWhiteSpace(report.SigningProfileId) ? "none" : report.SigningProfileId)}`");
        builder.AppendLine($"- Generated Metadata Path: `{report.BuildInfoPath}`");
        builder.AppendLine($"- Baseline Manifest Path: `{report.ResourceManifestPath}`");
        builder.AppendLine();
        builder.AppendLine("## Stage Matrix");
        builder.AppendLine();
        builder.AppendLine("| Stage | Status | Evidence Source | Summary |");
        builder.AppendLine("|---|---|---|---|");
        foreach (var stage in report.Stages)
        {
            builder.AppendLine($"| `{stage.Name}` | `{stage.Status}` | `{stage.EvidenceSource}` | {stage.Summary} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Deferred Capabilities");
        builder.AppendLine();
        foreach (var capability in report.DeferredCapabilities)
        {
            builder.AppendLine($"- `{capability.CapabilityId}` {capability.Title}: {capability.Reason} Owner: {capability.OwnerBoundary}.");
        }

        builder.AppendLine();
        builder.AppendLine("## Runtime Isolation");
        builder.AppendLine();
        builder.AppendLine("- GF-BUILD is tooling-only; runtime Core boot does not load GF-BUILD command services.");
        builder.AppendLine("- Core boot remains valid without Project Default, Optional packages, Platform SDKs, or GF-BUILD commands.");
        builder.AppendLine("- Runtime consumes generated build-info/resource manifest only through GF-VERSION/GF-RESOURCE boundaries.");
        builder.AppendLine();
        builder.AppendLine("## Issues");
        builder.AppendLine();
        if (report.Issues.Count == 0)
        {
            builder.AppendLine("- None.");
        }
        else
        {
            foreach (var issue in report.Issues)
            {
                builder.AppendLine($"- `{issue.StageId}` `{issue.Severity}` `{issue.Code}`: {issue.Message} Action: {issue.Action}");
            }
        }

        return builder.ToString();
    }

    private static string CreateBuildTestEvidenceMarkdown(BuildReleaseEvidenceReport report, BuildReleaseEvidenceOptions options)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# GF-BUILD Build/Test Evidence");
        builder.AppendLine();
        builder.AppendLine("## Scope");
        builder.AppendLine();
        builder.AppendLine("- This file records the build/test/smoke handoff commands for GF-BUILD final release evidence.");
        builder.AppendLine("- Command results must be updated by the story runner after local execution; generated service output records them as explicit `NotRun` handoff rows.");
        builder.AppendLine();
        builder.AppendLine("## Command Matrix");
        builder.AppendLine();
        builder.AppendLine("| Command | Status | Notes |");
        builder.AppendLine("|---|---|---|");
        foreach (var result in BuildTestCommandRows(options))
        {
            builder.AppendLine($"| `{Sanitize(result.Command)}` | `{Sanitize(result.Status)}` | {Sanitize(result.Notes)} |");
        }

        builder.AppendLine();
        builder.AppendLine("## Release Evidence Link");
        builder.AppendLine();
        builder.AppendLine($"- Release Evidence: `{report.EvidencePath}`");
        builder.AppendLine($"- Current Release Evidence Status: `{report.Status}`");
        return builder.ToString();
    }

    private static IReadOnlyList<BuildReleaseBuildTestCommandResult> BuildTestCommandRows(BuildReleaseEvidenceOptions options)
    {
        if (options.BuildTestCommandResults.Count > 0)
        {
            return options.BuildTestCommandResults
                .Select(result => new BuildReleaseBuildTestCommandResult
                {
                    Command = result.Command,
                    Status = string.IsNullOrWhiteSpace(result.Status) ? "NotRun" : result.Status,
                    Notes = string.IsNullOrWhiteSpace(result.Notes)
                        ? "Awaiting local story-runner verification or exact failure capture."
                        : result.Notes
                })
                .ToArray();
        }

        return options.BuildTestCommands
            .Select(command => new BuildReleaseBuildTestCommandResult
            {
                Command = command
            })
            .ToArray();
    }

    private static IReadOnlyList<BuildReleaseDeferredCapability> DefaultDeferredCapabilities()
    {
        return
        [
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "platform-sdks",
                Title = "Concrete Platform SDKs",
                Reason = "SDK packages are gated by target-platform ADRs and are not implemented by GF-BUILD final evidence.",
                OwnerBoundary = "future target-platform ADR/EPIC"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "store-submission",
                Title = "Store Submission",
                Reason = "Store upload/review submission requires account and platform-specific workflow evidence.",
                OwnerBoundary = "future release/platform EPIC"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "signing-credentials",
                Title = "Signing Credential Handling",
                Reason = "Committed evidence may reference signing profile ids only and must not store credentials.",
                OwnerBoundary = "future secure signing ADR"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "cdn-upload",
                Title = "Automatic CDN Upload",
                Reason = "CDN/bucket upload and deployment credentials remain out of this local GF-BUILD slice.",
                OwnerBoundary = "future deployment ADR"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "hybridclr-hot-update",
                Title = "HybridCLR / Code Hot Update",
                Reason = "HybridCLR is Unity-specific; any Godot code update equivalent requires a separate architecture decision.",
                OwnerBoundary = "future hot update ADR"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "network-geekserver-protobuf",
                Title = "GF-NETWORK / GeekServer / Protobuf",
                Reason = "Concrete network transports, backend protocol generation, and server deployment are not part of GF-BUILD.",
                OwnerBoundary = "future GF-NETWORK EPIC"
            },
            new BuildReleaseDeferredCapability
            {
                CapabilityId = "remote-patch-activation",
                Title = "Remote Patch Activation",
                Reason = "GF-BUILD writes baseline manifest evidence only; remote patch download/activation/rollback is deferred.",
                OwnerBoundary = "future GF-RESOURCE patch EPIC"
            }
        ];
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

    private static bool TryResolveEvidencePath(
        string repositoryRoot,
        string evidencePath,
        out string fullPath,
        out string normalizedRelativePath)
    {
        if (!TryResolveInside(repositoryRoot, string.IsNullOrWhiteSpace(evidencePath) ? "ccgs-data/production/qa/evidence/gf-build-release-evidence.md" : evidencePath, out fullPath, out normalizedRelativePath))
        {
            return false;
        }

        return normalizedRelativePath.StartsWith(EvidencePrefix, StringComparison.Ordinal) &&
               normalizedRelativePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase);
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

        var root = string.IsNullOrWhiteSpace(repositoryRoot)
            ? Path.GetFullPath(Directory.GetCurrentDirectory())
            : Path.GetFullPath(repositoryRoot);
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

    private static string NormalizePath(string path)
    {
        return Sanitize(path.Replace('\\', '/'));
    }

    private static string Sanitize(string? value)
    {
        return BuildProfileValidator.SanitizeDiagnosticValue(value);
    }

    private static string JoinOrNone(IReadOnlyList<string> values)
    {
        return values.Count == 0 ? "none" : string.Join(",", values.Select(Sanitize));
    }
}
