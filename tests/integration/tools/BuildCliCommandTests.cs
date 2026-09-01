using System.Diagnostics;
using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildCliCommandTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-cli-commands.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/story-006-buildcli-minimal-commands.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions BuildProfileJsonOptions = new(JsonOptions)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void MinimalCommandSurfaceRoutesToSharedServicesAndWritesEvidence()
    {
        using var temp = CreateReadyProject();
        var service = new BuildCliCommandService();

        var validate = service.Execute(Request(temp.Root, "gf-build-validate-profile"));
        var metadata = service.Execute(Request(temp.Root, "gf-build-metadata"));
        var manifest = service.Execute(Request(temp.Root, "gf-build-manifest"));
        var preflight = service.Execute(Request(temp.Root, "gf-build-preflight"));
        var export = service.Execute(Request(temp.Root, "gf-build-export-dry-run"));
        var evidence = service.Execute(Request(temp.Root, "gf-build-evidence"));

        TestAssert.Equal(BuildCliCommandStatus.Success, validate.Status);
        TestAssert.Equal(BuildCliCommandStatus.Success, metadata.Status);
        TestAssert.Equal(BuildCliCommandStatus.Success, manifest.Status);
        TestAssert.Equal(BuildCliCommandStatus.Success, preflight.Status);
        TestAssert.Equal(BuildCliCommandStatus.Warning, export.Status);
        TestAssert.Equal(BuildCliCommandStatus.Success, evidence.Status);
        TestAssert.True(File.Exists(Path.Combine(temp.Root, ToSystemPath(BuildInfoGenerationOptions.DefaultOutputPath))), "Metadata command should write build-info through BuildInfoGenerator.");
        TestAssert.True(File.Exists(Path.Combine(temp.Root, ToSystemPath(ResourceManifestGenerationOptions.DefaultOutputPath))), "Manifest command should write baseline manifest through ResourceManifestGenerator.");

        var evidenceText = Read(temp.Root, EvidenceRelativePath);
        RequireContains(evidenceText, "GF-BUILD BuildCLI Minimal Commands Evidence", "Evidence should name this Story 006 surface.");
        RequireContains(evidenceText, "BuildProfileSchemaParser", "Evidence should record shared profile parsing service.");
        RequireContains(evidenceText, "BuildInfoGenerator", "Evidence should record shared metadata service.");
        RequireContains(evidenceText, "ResourceManifestGenerator", "Evidence should record shared manifest service.");
        RequireContains(evidenceText, "BuildPreflightService", "Evidence should record shared preflight service.");
        RequireContains(evidenceText, "BuildExportBoundaryService", "Evidence should record shared export boundary service.");
    }

    public static void ExitStatusMappingIsStableForSuccessWarningBlockedManualAndInvalid()
    {
        using var temp = CreateReadyProject();
        var service = new BuildCliCommandService();
        service.Execute(Request(temp.Root, "gf-build-metadata"));
        service.Execute(Request(temp.Root, "gf-build-manifest"));

        var success = service.Execute(Request(temp.Root, "gf-build-validate-profile"));
        var warning = service.Execute(Request(temp.Root, "gf-build-export-dry-run"));
        var manual = service.Execute(Request(temp.Root, "gf-build-export-dry-run", dryRun: false));
        var blocked = service.Execute(Request(temp.Root, "gf-build-validate-profile", profilePath: "profiles/missing.json"));
        var invalid = service.Execute(Request(temp.Root, "gf-build-unknown"));

        TestAssert.Equal(BuildCliCommandService.ExitSuccess, success.ExitCode);
        TestAssert.Equal(BuildCliCommandService.ExitWarning, warning.ExitCode);
        TestAssert.Equal(BuildCliCommandService.ExitManualRequired, manual.ExitCode);
        TestAssert.Equal(BuildCliCommandService.ExitBlocked, blocked.ExitCode);
        TestAssert.Equal(BuildCliCommandService.ExitInvalid, invalid.ExitCode);
        TestAssert.Equal(BuildCliCommandStatus.ManualRequired, manual.Status);
        TestAssert.True(warning.OutputLines.Any(line => line.Contains("Dry Run: yes", StringComparison.Ordinal)), "Dry-run command should expose dry-run boundary.");
        TestAssert.True(manual.Issues.Any(issue => issue.Code == "gf.build.cli.export_check" && issue.Context.TryGetValue("status", out var status) && status == "NotRun"), "Manual/not-run export status should be explicit.");
    }

    public static void EvidenceOutputIsRedactedAndProjectRelative()
    {
        using var temp = CreateReadyProject();
        var service = new BuildCliCommandService();

        var valid = service.Execute(Request(
            temp.Root,
            "gf-build-validate-profile",
            argumentLabels: ["--profile", "profiles/linux-dev.json", "--secretToken", "/Users/example/private/token.txt"]));

        var evidence = Read(temp.Root, EvidenceRelativePath);
        TestAssert.True(!string.Join('\n', valid.OutputLines).Contains(temp.Root, StringComparison.Ordinal), "Command output must not expose temp repository roots.");
        TestAssert.True(!evidence.Contains(temp.Root, StringComparison.Ordinal), "Evidence must not expose temp repository roots.");
        TestAssert.True(!string.Join('\n', valid.OutputLines).Contains("/Users/example", StringComparison.Ordinal), "Unsafe argument labels should be redacted.");

        var unsafeProfile = service.Execute(Request(temp.Root, "gf-build-validate-profile", profilePath: "/Users/example/private/profile.json"));
        TestAssert.Equal(BuildCliCommandStatus.Invalid, unsafeProfile.Status);
        TestAssert.True(!string.Join('\n', unsafeProfile.OutputLines).Contains("/Users/example", StringComparison.Ordinal), "Unsafe profile paths should be redacted.");

        var unsafeEvidence = service.Execute(Request(temp.Root, "gf-build-validate-profile", evidencePath: "../outside.md"));
        TestAssert.Equal(BuildCliCommandService.ExitInvalid, unsafeEvidence.ExitCode);
        TestAssert.True(unsafeEvidence.Issues.Any(issue => issue.Code == "gf.build.cli.evidence_path_unsafe"), "Evidence must stay under ccgs-data/production/qa/evidence.");
    }

    public static void EvidenceWriteFailureBlocksCommandWithDiagnostic()
    {
        using var temp = CreateReadyProject();
        var evidenceParent = Path.Combine(temp.Root, "ccgs-data", "production", "qa", "evidence");
        Directory.CreateDirectory(Path.GetDirectoryName(evidenceParent)!);
        File.WriteAllText(evidenceParent, "not-a-directory");

        var result = new BuildCliCommandService().Execute(Request(temp.Root, "gf-build-validate-profile", evidencePath: "ccgs-data/production/qa/evidence/gf-build-cli-commands.md"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, result.Status);
        TestAssert.Equal(BuildCliCommandService.ExitBlocked, result.ExitCode);
        TestAssert.True(result.Issues.Any(issue => issue.Code == "gf.build.cli.evidence_write_failed"), "Evidence write failure should be explicit and blocking.");
        TestAssert.True(result.OutputLines.Any(line => line.Contains("gf.build.cli.evidence_write_failed", StringComparison.Ordinal)), "CLI output should expose the evidence write failure.");
        TestAssert.True(!string.Join('\n', result.OutputLines).Contains(temp.Root, StringComparison.Ordinal), "Evidence write failure output must not leak local repository roots.");
    }

    public static void EvidenceCommandPreservesProfileWarnings()
    {
        using var temp = CreateReadyProject();
        WriteProfile(temp.Root, targetPlatform: "console_x");

        var result = new BuildCliCommandService().Execute(Request(temp.Root, "gf-build-evidence"));

        TestAssert.Equal(BuildCliCommandStatus.Warning, result.Status);
        TestAssert.Equal(BuildCliCommandService.ExitWarning, result.ExitCode);
        TestAssert.True(result.Issues.Any(issue => issue.Code == "gf.build.profile.unknown_target_platform"), "Profile warning should remain visible on evidence command.");
    }

    public static void CliProcessRoutesGfBuildValidateProfile()
    {
        using var temp = CreateReadyProject();
        var result = RunCliProcess(
            temp.Root,
            "gf-build-validate-profile",
            "--profile",
            "profiles/linux-dev.json",
            "--evidence",
            "ccgs-data/production/qa/evidence/gf-build-cli-process.md");

        TestAssert.Equal(0, result.ExitCode);
        TestAssert.True(string.IsNullOrWhiteSpace(result.Stderr), "Valid GF-BUILD CLI process should not write stderr.");
        RequireContains(result.Stdout, "GF-BUILD Command Result", "CLI output should render the shared command result.");
        RequireContains(result.Stdout, "Command: gf-build-validate-profile", "CLI output should include command name.");
        RequireContains(result.Stdout, "Profile Id: linux-dev", "CLI output should include profile id.");
        RequireContains(result.Stdout, "Target Platform: linux", "CLI output should include target platform.");
        RequireContains(result.Stdout, "Evidence Output: ccgs-data/production/qa/evidence/gf-build-cli-process.md", "CLI output should name the evidence path.");
    }

    public static void BuildCliCommandsRemainToolingOnly()
    {
        var root = TestRepository.FindRepositoryRoot();
        var serviceSource = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Services", "BuildCliCommandService.cs"));
        var cliSource = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Cli", "Program.cs"));
        var combined = serviceSource + Environment.NewLine + cliSource;

        foreach (var forbidden in new[]
        {
            "GameFramework.Runtime.Core",
            "GodotSharp",
            "Godot;",
            "SoundManager",
            "PhantomCamera",
            "ISettingsService"
        })
        {
            TestAssert.True(!combined.Contains(forbidden, StringComparison.Ordinal), "GF-BUILD commands must remain tooling-only: " + forbidden);
        }

        RequireContains(cliSource, "gf-build-", "CLI should register the GF-BUILD command family.");
        RequireContains(cliSource, "BuildCliCommandService", "CLI should delegate GF-BUILD behavior to the shared command service.");
        RequireContains(serviceSource, "BuildProfileSchemaParser", "Command service should reuse profile parser.");
        RequireContains(serviceSource, "BuildInfoGenerator", "Command service should reuse build-info generator.");
        RequireContains(serviceSource, "ResourceManifestGenerator", "Command service should reuse manifest generator.");
        RequireContains(serviceSource, "BuildPreflightService", "Command service should reuse preflight service.");
        RequireContains(serviceSource, "BuildExportBoundaryService", "Command service should reuse export boundary service.");
    }

    public static void EvidenceDocumentsBuildCliScopeAndStoryStatus()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, ToSystemPath(EvidenceRelativePath)));
        var story = File.ReadAllText(Path.Combine(root, ToSystemPath(StoryRelativePath)));
        var epic = File.ReadAllText(Path.Combine(root, ToSystemPath(EpicRelativePath)));

        RequireContains(evidence, "GF-BUILD BuildCLI Minimal Commands Evidence", "Evidence should name Story 006 scope.");
        RequireContains(evidence, "PASS - BUILDCLI MINIMAL COMMANDS IMPLEMENTED", "Evidence should record implementation verdict.");
        RequireContains(evidence, "0 success, 3 warning, 4 not-run/manual, 1 blocker", "Evidence should document deterministic exit policy.");
        RequireContains(evidence, "ccgs-data/production/qa/evidence/", "Evidence should document evidence output boundary.");
        RequireContains(evidence, "Real Godot export", "Evidence should document out-of-scope real export handoff.");
        RequireContains(story, "tests/integration/tools/BuildCliCommandTests.cs", "Story should cite the integration tests.");
        RequireContains(story, "ccgs-data/production/qa/evidence/gf-build-cli-commands.md", "Story should cite the evidence file.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story evidence status should be updated after implementation.");
        RequireContains(epic, "| 006 | [BuildCLI Minimal Commands](story-006-buildcli-minimal-commands.md) | Integration | Complete |", "Epic should mirror Story 006 completion status.");
    }

    private static BuildCliCommandRequest Request(
        string root,
        string command,
        string profilePath = "profiles/linux-dev.json",
        string evidencePath = EvidenceRelativePath,
        bool dryRun = true,
        IReadOnlyList<string>? argumentLabels = null)
    {
        return new BuildCliCommandRequest
        {
            CommandName = command,
            RepositoryRoot = root,
            ProfilePath = profilePath,
            EvidencePath = evidencePath,
            FrameworkVersion = "0.2.0-framework",
            ConfigBuildId = "config-20260707",
            DryRun = dryRun,
            Godot = BuildToolAvailability.Available("godot", "4.7", "4.7.stable.mono", "godot"),
            DotNet = BuildToolAvailability.Available("dotnet", "8.0", "8.0.100", "dotnet"),
            ArgumentLabels = argumentLabels ?? []
        };
    }

    private static TempProject CreateReadyProject()
    {
        var temp = new TempProject();
        WriteProfile(temp.Root);
        WriteProjectFiles(temp.Root);
        WriteGeneratedConfig(temp.Root);
        WriteDefaultResourceFiles(temp.Root);
        WriteManifests(temp.Root);
        WriteLinuxExportPreset(temp.Root);
        return temp;
    }

    private static void WriteProfile(string root, string targetPlatform = "linux")
    {
        var profile = new BuildProfile
        {
            ProfileId = "linux-dev",
            TargetPlatform = targetPlatform,
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = [],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.2.3",
            BuildNumber = "20260707",
            ResourceManifestVersion = "res-20260707"
        };
        Write(root, "profiles/linux-dev.json", JsonSerializer.Serialize(profile, BuildProfileJsonOptions) + Environment.NewLine);
    }

    private static void WriteProjectFiles(string root)
    {
        Write(root, "GameFramework-at-Godot.csproj", "<Project Sdk=\"Godot.NET.Sdk/4.7.0\"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>");
        Write(root, "project.godot", "[application]\nconfig/name=\"GF-BUILD CLI Test\"\n");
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

    private static CliProcessResult RunCliProcess(string projectRoot, string command, params string[] args)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add(FindCliDll());
        process.StartInfo.ArgumentList.Add(projectRoot);
        process.StartInfo.ArgumentList.Add(command);
        foreach (var arg in args)
        {
            process.StartInfo.ArgumentList.Add(arg);
        }

        TestAssert.True(process.Start(), "GF-BUILD CLI process should start.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(10000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("GF-BUILD CLI process did not exit within 10 seconds.");
        }

        process.WaitForExit();
        return new CliProcessResult(
            process.ExitCode,
            stdoutTask.GetAwaiter().GetResult(),
            stderrTask.GetAwaiter().GetResult());
    }

    private static string FindCliDll()
    {
        var cliDll = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            "GameFrameworkManager.Cli",
            "bin",
            ResolveBuildConfiguration(),
            "net8.0",
            "GameFrameworkManager.Cli.dll");
        if (!File.Exists(cliDll))
        {
            throw new FileNotFoundException("GameFrameworkManager.Cli.dll was not found. Build GameFrameworkManager.Cli before running GF-BUILD CLI tests.", cliDll);
        }

        return cliDll;
    }

    private static string ResolveBuildConfiguration()
    {
        var baseDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        return baseDirectory.Parent?.Name ?? "Debug";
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
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private sealed record CliProcessResult(int ExitCode, string Stdout, string Stderr);
}
