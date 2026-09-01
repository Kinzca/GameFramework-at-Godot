using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildReleaseEvidenceTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-release-evidence.md";
    private const string BuildTestEvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-build-test-evidence.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/story-007-release-evidence-and-gate-handoff.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md";
    private const string IndexRelativePath = "ccgs-data/production/epics/index.md";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions BuildProfileJsonOptions = new(JsonOptions)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void ReleaseEvidenceAggregatesAllGfBuildStagesAndWritesReports()
    {
        using var temp = CreateReadyProject();

        var report = new BuildReleaseEvidenceService().Generate(Profile(), Options(temp.Root));

        TestAssert.Equal(BuildReleaseEvidenceStatus.ManualHandoff, report.Status);
        RequireStage(report, "profile-validation", BuildReleaseStageStatus.Passed);
        RequireStage(report, "build-info-generation", BuildReleaseStageStatus.Passed);
        RequireStage(report, "resource-manifest-generation", BuildReleaseStageStatus.Passed);
        RequireStage(report, "preflight", BuildReleaseStageStatus.Passed);
        RequireStage(report, "export-boundary", BuildReleaseStageStatus.DryRun);
        RequireStage(report, "buildcli-command", BuildReleaseStageStatus.Passed);
        RequireStage(report, "postflight-handoff", BuildReleaseStageStatus.ManualHandoff);

        var releaseEvidence = Read(temp.Root, EvidenceRelativePath);
        var buildTestEvidence = Read(temp.Root, BuildTestEvidenceRelativePath);
        RequireContains(releaseEvidence, "GF-BUILD Release Evidence", "Release evidence should use the final GF-BUILD title.");
        RequireContains(releaseEvidence, "Profile Validation", "Release evidence should aggregate profile validation.");
        RequireContains(releaseEvidence, "Build Info Generation", "Release evidence should aggregate build-info generation.");
        RequireContains(releaseEvidence, "Resource Manifest Generation", "Release evidence should aggregate resource manifest generation.");
        RequireContains(releaseEvidence, "Preflight", "Release evidence should aggregate preflight.");
        RequireContains(releaseEvidence, "Export Boundary", "Release evidence should aggregate export boundary.");
        RequireContains(releaseEvidence, "BuildCLI Command", "Release evidence should aggregate CLI command state.");
        RequireContains(releaseEvidence, "Postflight / Publish Handoff", "Release evidence should aggregate postflight handoff.");
        RequireContains(buildTestEvidence, "dotnet build GameFramework-at-Godot.csproj --no-restore", "Build/test evidence should list the main build command.");
        RequireContains(buildTestEvidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build", "Build/test evidence should list the registered test runner.");
        TestAssert.True(!releaseEvidence.Contains(temp.Root, StringComparison.Ordinal), "Release evidence must not leak temp repository roots.");
        TestAssert.True(!buildTestEvidence.Contains(temp.Root, StringComparison.Ordinal), "Build/test evidence must not leak temp repository roots.");
    }

    public static void ReleaseEvidenceDistinguishesDryRunNotRunManualAndBlockedStates()
    {
        using var temp = CreateReadyProject();
        var notRunReport = new BuildReleaseEvidenceService().Generate(
            Profile(),
            Options(temp.Root, profilePath: string.Empty, dryRun: false));

        TestAssert.Equal(BuildReleaseEvidenceStatus.NotRun, notRunReport.Status);
        RequireStage(notRunReport, "export-boundary", BuildReleaseStageStatus.NotRun);
        RequireStage(notRunReport, "buildcli-command", BuildReleaseStageStatus.NotRun);
        RequireStage(notRunReport, "postflight-handoff", BuildReleaseStageStatus.NotRun);

        using var blockedProject = CreateReadyProject(selectedPlatformSdkPackages: ["steam"]);
        var blockedReport = new BuildReleaseEvidenceService().Generate(
            Profile(selectedPlatformSdkPackages: ["steam"]),
            Options(blockedProject.Root));

        TestAssert.Equal(BuildReleaseEvidenceStatus.Blocked, blockedReport.Status);
        RequireStage(blockedReport, "preflight", BuildReleaseStageStatus.Blocked);
        TestAssert.True(blockedReport.Issues.Any(issue => issue.Code == "gf.build.preflight.platform_sdk_adr_missing"), "Unapproved Platform SDK should stay a blocker in final release evidence.");
    }

    public static void ReleaseEvidenceWritesActualBuildTestCommandResults()
    {
        using var temp = CreateReadyProject();

        _ = new BuildReleaseEvidenceService().Generate(
            Profile(),
            Options(
                temp.Root,
                buildTestCommandResults:
                [
                    new BuildReleaseBuildTestCommandResult
                    {
                        Command = "dotnet build GameFramework-at-Godot.csproj --no-restore",
                        Status = "PASS",
                        Notes = "0 warnings / 0 errors."
                    },
                    new BuildReleaseBuildTestCommandResult
                    {
                        Command = "git diff --check",
                        Status = "FAIL",
                        Notes = "trailing whitespace detected in sample file."
                    }
                ]));

        var buildTestEvidence = Read(temp.Root, BuildTestEvidenceRelativePath);
        RequireContains(buildTestEvidence, "| `dotnet build GameFramework-at-Godot.csproj --no-restore` | `PASS` | 0 warnings / 0 errors. |", "Build/test evidence should preserve actual PASS rows.");
        RequireContains(buildTestEvidence, "| `git diff --check` | `FAIL` | trailing whitespace detected in sample file. |", "Build/test evidence should preserve exact failure rows.");
        TestAssert.True(!buildTestEvidence.Contains("Awaiting local story-runner", StringComparison.Ordinal), "Actual command results must not be downgraded to NotRun handoff rows.");
    }

    public static void ReleaseEvidenceWriteFailureRecordsBlockedEvidence()
    {
        using var temp = CreateReadyProject();
        Directory.CreateDirectory(Path.Combine(temp.Root, ToSystemPath(BuildTestEvidenceRelativePath)));

        var report = new BuildReleaseEvidenceService().Generate(Profile(), Options(temp.Root));

        TestAssert.Equal(BuildReleaseEvidenceStatus.Blocked, report.Status);
        RequireStage(report, "evidence-write", BuildReleaseStageStatus.Blocked);
        TestAssert.True(report.Issues.Any(issue => issue.Code == "gf.build.release.evidence_write_failed"), "Write failure should be reported in the returned evidence report.");

        var releaseEvidence = Read(temp.Root, EvidenceRelativePath);
        RequireContains(releaseEvidence, "Overall Status: `Blocked`", "Best-effort release evidence should reflect the blocked write result.");
        RequireContains(releaseEvidence, "gf.build.release.evidence_write_failed", "Blocked release evidence should include the write failure issue.");
        TestAssert.True(!releaseEvidence.Contains("Overall Status: `ManualHandoff`", StringComparison.Ordinal), "A failed build/test evidence write must not leave a successful release status.");
    }

    public static void ReleaseEvidenceFileFailureRefreshesBuildTestStatus()
    {
        using var temp = CreateReadyProject();
        Directory.CreateDirectory(Path.Combine(temp.Root, ToSystemPath(EvidenceRelativePath)));

        var report = new BuildReleaseEvidenceService().Generate(Profile(), Options(temp.Root));

        TestAssert.Equal(BuildReleaseEvidenceStatus.Blocked, report.Status);
        RequireStage(report, "evidence-write", BuildReleaseStageStatus.Blocked);

        var buildTestEvidence = Read(temp.Root, BuildTestEvidenceRelativePath);
        RequireContains(buildTestEvidence, "Current Release Evidence Status: `Blocked`", "Build/test evidence should reflect the blocked release write result.");
        TestAssert.True(!buildTestEvidence.Contains("Current Release Evidence Status: `ManualHandoff`", StringComparison.Ordinal), "A failed release evidence write must not leave stale successful status in build/test evidence.");
    }

    public static void ReleaseEvidenceRecordsSanitizedIdentityAndDeferredCapabilities()
    {
        using var temp = CreateReadyProject();

        var report = new BuildReleaseEvidenceService().Generate(Profile(signingProfileId: "internal-linux-dev"), Options(temp.Root));
        var evidence = Read(temp.Root, EvidenceRelativePath);

        TestAssert.Equal("linux-dev", report.ProfileId);
        TestAssert.Equal("linux", report.TargetPlatform);
        TestAssert.Equal("dev", report.Channel);
        TestAssert.Equal("local", report.Environment);
        TestAssert.Equal("development", report.BuildMode);
        TestAssert.Equal("internal-linux-dev", report.SigningProfileId);
        TestAssert.Equal(BuildInfoGenerationOptions.DefaultOutputPath, report.BuildInfoPath);
        TestAssert.Equal(ResourceManifestGenerationOptions.DefaultOutputPath, report.ResourceManifestPath);
        RequireContains(evidence, "Concrete Platform SDKs", "Deferred platform SDK capability must be explicit.");
        RequireContains(evidence, "Store Submission", "Deferred store submission capability must be explicit.");
        RequireContains(evidence, "Signing Credential Handling", "Deferred signing credential handling capability must be explicit.");
        RequireContains(evidence, "Automatic CDN Upload", "Deferred CDN upload capability must be explicit.");
        RequireContains(evidence, "HybridCLR / Code Hot Update", "Deferred hot update capability must be explicit.");
        RequireContains(evidence, "GF-NETWORK / GeekServer / Protobuf", "Deferred network/protocol/backend capability must be explicit.");
        RequireContains(evidence, "Remote Patch Activation", "Deferred remote patch activation capability must be explicit.");
        TestAssert.True(!evidence.Contains("/Users/", StringComparison.Ordinal), "Evidence must not contain machine-local absolute paths.");
    }

    public static void ReleaseEvidenceServiceStaysToolingOnlyAndDocumentsCoreBoundary()
    {
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Services", "BuildReleaseEvidenceService.cs"));
        var evidence = File.ReadAllText(Path.Combine(root, ToSystemPath(EvidenceRelativePath)));

        foreach (var forbidden in new[]
        {
            "using GameFrameworkAtGodot",
            "using Godot",
            "GameFrameworkAtGodot.Core",
            "IFrameworkService",
            "GameFrameworkRoot",
            "SceneTree",
            "FairyGUI",
            "SoundManager",
            "PhantomCamera"
        })
        {
            TestAssert.True(!source.Contains(forbidden, StringComparison.Ordinal), "GF-BUILD release evidence service should remain tooling-only: " + forbidden);
        }

        RequireContains(evidence, "runtime Core boot does not load GF-BUILD command services", "Evidence should document GF-BUILD runtime isolation.");
        RequireContains(evidence, "Core boot remains valid without Project Default", "Evidence should document Core-only boundary.");
        RequireContains(evidence, "GF-VERSION/GF-RESOURCE", "Evidence should document generated artifact handoff instead of runtime tooling dependency.");
    }

    public static void EvidenceDocumentsStoryStatusAndGateHandoff()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, ToSystemPath(EvidenceRelativePath)));
        var buildTestEvidence = File.ReadAllText(Path.Combine(root, ToSystemPath(BuildTestEvidenceRelativePath)));
        var story = File.ReadAllText(Path.Combine(root, ToSystemPath(StoryRelativePath)));
        var epic = File.ReadAllText(Path.Combine(root, ToSystemPath(EpicRelativePath)));
        var index = File.ReadAllText(Path.Combine(root, ToSystemPath(IndexRelativePath)));

        RequireContains(evidence, "GF-BUILD Release Evidence", "Final release evidence should exist.");
        RequireContains(evidence, "PASS - RELEASE EVIDENCE IMPLEMENTED, MANUAL HANDOFF REMAINS", "Evidence should state the implemented-but-manual-handoff verdict.");
        RequireContains(evidence, "DryRun", "Evidence should distinguish dry-run state.");
        RequireContains(evidence, "NotRun", "Evidence should distinguish not-run state.");
        RequireContains(evidence, "ManualHandoff", "Evidence should distinguish manual handoff state.");
        RequireContains(evidence, "Blocked", "Evidence should document blocker/fail semantics.");
        RequireContains(buildTestEvidence, "git diff --check", "Build/test evidence should include whitespace diff check.");
        RequireContains(buildTestEvidence, "Story 007 verification", "Build/test evidence should name this story verification.");
        RequireContains(story, "tests/integration/tools/BuildReleaseEvidenceTests.cs", "Story should cite release evidence tests.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-build-release-evidence.md", "Story should cite release evidence.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-build-build-test-evidence.md", "Story should cite build/test evidence.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story test evidence status should be updated after implementation.");
        RequireContains(epic, "Release Evidence And Gate Handoff", "Epic should include Story 007.");
        RequireContains(index, "GF-BUILD Release Profile Export Evidence", "Epics index should include GF-BUILD.");
    }

    private static TempProject CreateReadyProject(IReadOnlyList<string>? selectedPlatformSdkPackages = null)
    {
        var temp = new TempProject();
        WriteProfile(temp.Root, selectedPlatformSdkPackages);
        WriteProjectFiles(temp.Root);
        WriteGeneratedConfig(temp.Root);
        WriteDefaultResourceFiles(temp.Root);
        WriteManifests(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        return temp;
    }

    private static BuildReleaseEvidenceOptions Options(
        string root,
        string profilePath = "profiles/linux-dev.json",
        bool dryRun = true,
        IReadOnlyList<BuildReleaseBuildTestCommandResult>? buildTestCommandResults = null)
    {
        return new BuildReleaseEvidenceOptions
        {
            RepositoryRoot = root,
            ProfilePath = profilePath,
            FrameworkVersion = "0.2.0-framework",
            ConfigBuildId = "config-20260707",
            DryRun = dryRun,
            Godot = BuildToolAvailability.Available("godot", "4.7", "4.7.stable.mono", "godot"),
            DotNet = BuildToolAvailability.Available("dotnet", "8.0", "8.0.100", "dotnet"),
            BuildTestCommandResults = buildTestCommandResults ?? []
        };
    }

    private static BuildProfile Profile(IReadOnlyList<string>? selectedPlatformSdkPackages = null, string? signingProfileId = null)
    {
        return new BuildProfile
        {
            ProfileId = "linux-dev",
            TargetPlatform = "linux",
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

    private static void WriteProfile(string root, IReadOnlyList<string>? selectedPlatformSdkPackages)
    {
        Write(root, "profiles/linux-dev.json", JsonSerializer.Serialize(Profile(selectedPlatformSdkPackages), BuildProfileJsonOptions) + Environment.NewLine);
    }

    private static void WriteProjectFiles(string root)
    {
        Write(root, "GameFramework-at-Godot.csproj", "<Project Sdk=\"Godot.NET.Sdk/4.7.0\"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>");
        Write(root, "project.godot", "[application]\nconfig/name=\"GF-BUILD Release Evidence Test\"\n");
    }

    private static void WriteGeneratedConfig(string root)
    {
        foreach (var relativePath in BuildPreflightOptions.DefaultRequiredGeneratedConfigPaths)
        {
            Write(root, relativePath, "generated");
        }
    }

    private static void WriteDefaultResourceFiles(string root)
    {
        Write(root, "packages/project_default/payload/scenes/default/Loading.tscn", "[gd_scene format=3]\n[node name=\"Loading\" type=\"Control\"]\n");
        Write(root, "packages/project_default/payload/scenes/default/MainMenu.tscn", "[gd_scene format=3]\n[node name=\"MainMenu\" type=\"Control\"]\n");
        Write(root, "packages/project_default/payload/fairygui/FrameworkHome/FrameworkHome_fui.bytes", "fairygui-home");
        Write(root, "packages/project_default/payload/generated/config/bin/projectdefault_startupconfig.bytes", "startup-config");
    }

    private static void WriteManifests(string root)
    {
        var manifest = new AddonManifest
        {
            ManifestVersion = "1",
            GodotVersion = "4.7",
            Addons = []
        };
        Write(root, "framework.addons.json", JsonSerializer.Serialize(manifest, JsonOptions) + Environment.NewLine);
        Write(root, "platform_sdks.json", JsonSerializer.Serialize(manifest, JsonOptions) + Environment.NewLine);
        Write(root, "framework.addons.lock.json", JsonSerializer.Serialize(new LockFile(), JsonOptions) + Environment.NewLine);
    }

    private static void WriteLinuxExportPreset(string root)
    {
        Write(
            root,
            "export_presets.cfg",
            """
            [preset.0]
            name="Linux Debug Preflight"
            platform="Linux"
            runnable=true
            export_filter="all_resources"
            include_filter=""
            exclude_filter=""
            export_path="build/preflight/linux/GameFramework-at-Godot.x86_64"

            [preset.0.options]
            binary_format/architecture="x86_64"
            """);
    }

    private static void RequireStage(BuildReleaseEvidenceReport report, string stageId, BuildReleaseStageStatus expectedStatus)
    {
        var stage = report.Stages.FirstOrDefault(stage => stage.StageId == stageId);
        TestAssert.True(stage is not null, "Expected release evidence stage: " + stageId);
        TestAssert.Equal(expectedStatus, stage!.Status);
    }

    private static void Write(string root, string relativePath, string text)
    {
        var path = Path.Combine(root, ToSystemPath(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Read(string root, string relativePath)
    {
        return File.ReadAllText(Path.Combine(root, ToSystemPath(relativePath)));
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }
}
