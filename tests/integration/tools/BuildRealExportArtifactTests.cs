using System.IO.Compression;
using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class BuildRealExportArtifactTests
{
    private const string MatrixRelativePath = "profiles/export-matrix-debug.json";
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-real-export-artifacts.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-build-real-export-artifact-ci-matrix/EPIC.md";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly JsonSerializerOptions BuildProfileJsonOptions = new(JsonOptions)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static void RepositoryExportMatrixCoversLayeredTargets()
    {
        var root = TestRepository.FindRepositoryRoot();
        var matrix = ReadMatrix(Path.Combine(root, ToSystemPath(MatrixRelativePath)));

        RequireEntry(matrix, "windows-debug", "windows", "profiles/windows-debug.json", "Windows Debug Preflight", "build/preflight/windows/GameFramework-at-Godot.exe", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "macos-debug", "macos", "profiles/macos-debug.json", "macOS Debug Preflight", "build/preflight/macos/GameFramework-at-Godot.zip", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "android-debug", "android", "profiles/android-debug.json", "Android Debug Preflight", "build/preflight/android/GameFramework-at-Godot.apk", artifactRequired: true, allowManualHandoff: false);
        RequireEntry(matrix, "ios-debug", "ios", "profiles/ios-debug.json", "iOS Debug Preflight", "build/preflight/ios/GameFramework-at-Godot.zip", artifactRequired: false, allowManualHandoff: true);

        foreach (var entry in matrix.Entries)
        {
            TestAssert.True(File.Exists(Path.Combine(root, ToSystemPath(entry.ProfilePath))), "Matrix profile should exist: " + entry.ProfilePath);
            TestAssert.True(entry.ArtifactPath.StartsWith($"build/preflight/{entry.TargetPlatform}/", StringComparison.Ordinal), "Matrix artifacts must stay under target preflight directories.");
            TestAssert.True(entry.HostedCiRequired, "Every P1 matrix entry should be attempted by hosted CI.");
        }
    }

    public static void RealExportCommandInvokesGodotAndVerifiesArtifact()
    {
        using var temp = CreateReadyProject();
        var runner = new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                WriteDesktopDotNetArtifact(workingDirectory, arguments[^1], "linux");
                return new ProcessRunResult(0, "export ok", "");
            }
        };
        var service = new BuildCliCommandService(runner);

        var result = service.Execute(Request(
            temp.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "build/preflight/linux/GameFramework-at-Godot.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Success, result.Status);
        TestAssert.Equal(BuildCliCommandService.ExitSuccess, result.ExitCode);
        TestAssert.True(runner.Commands.Any(command => command.Contains("--export-debug", StringComparison.Ordinal) && command.Contains("Linux Debug Preflight", StringComparison.Ordinal)), "Real export should invoke Godot --export-debug with the selected preset.");
        TestAssert.True(runner.RedirectOutputValues.Contains(false), "Real export should inherit Godot stdout/stderr because redirected output can produce incomplete .NET macOS artifacts.");
        TestAssert.True(File.Exists(Path.Combine(temp.Root, "build", "preflight", "linux", "GameFramework-at-Godot.x86_64")), "Real export should leave the verified artifact in build/preflight/linux.");

        var evidence = Read(temp.Root, EvidenceRelativePath);
        RequireContains(evidence, "`gf-build-export`", "Evidence should name the real export command.");
        RequireContains(evidence, "build/preflight/linux/GameFramework-at-Godot.x86_64", "Evidence should record the exported artifact path.");
        RequireContains(evidence, "Godot `--export-debug`", "Evidence should document the Godot export invocation boundary.");
    }

    public static void RealExportCommandOverwritesInvalidExistingArtifact()
    {
        using var temp = CreateReadyProject();
        WriteProfile(temp.Root, "macos-debug", "macos", "profiles/macos-debug.json");
        WriteExportPresets(temp.Root, includeMacos: true);
        WriteZip(temp.Root, "build/preflight/macos/GameFramework-at-Godot.zip", ("GameFramework-at-Godot.app/Contents/Resources/GameFramework-at-Godot.pck", "old-shell-only"));

        var runner = new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                WriteZip(
                    workingDirectory,
                    arguments[^1],
                    ("GameFramework-at-Godot.app/Contents/Resources/data_GameFramework-at-Godot_macos_x86_64/GodotSharp.dll", "godot-sharp"),
                    ("GameFramework-at-Godot.app/Contents/Resources/data_GameFramework-at-Godot_macos_x86_64/GameFramework-at-Godot.dll", "project-assembly"));
                return new ProcessRunResult(0, "export ok", "");
            }
        };

        var result = new BuildCliCommandService(runner).Execute(Request(
            temp.Root,
            "gf-build-export",
            profilePath: "profiles/macos-debug.json",
            presetName: "macOS Debug Preflight",
            artifactPath: "build/preflight/macos/GameFramework-at-Godot.zip"));

        TestAssert.Equal(BuildCliCommandStatus.Success, result.Status);
        TestAssert.True(runner.Commands.Count == 1, "Invalid existing artifacts should not block Godot from overwriting the target path.");
        TestAssert.True(!result.Issues.Any(issue => issue.Code == "gf.build.real_export.artifact_dotnet_payload_missing"), "The replacement macOS artifact should satisfy .NET payload validation.");
    }

    public static void RealExportCommandBlocksUnsafeArtifactPath()
    {
        using var temp = CreateReadyProject();
        var result = new BuildCliCommandService(new ArtifactWritingProcessRunner()).Execute(Request(
            temp.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "../outside.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, result.Status);
        RequireIssue(result, "gf.build.real_export.artifact_path_unsafe");
    }

    public static void RealExportCommandBlocksFailedProcessAndInvalidArtifacts()
    {
        using var failedProject = CreateReadyProject();
        var failed = new BuildCliCommandService(new ArtifactWritingProcessRunner
        {
            OnRun = (_, _, _) => new ProcessRunResult(1, "/Users/example/secret", "export failed with token=abc")
        }).Execute(Request(
            failedProject.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "build/preflight/linux/GameFramework-at-Godot.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, failed.Status);
        RequireIssue(failed, "gf.build.real_export.process_failed");
        TestAssert.True(!string.Join("|", failed.Issues.SelectMany(issue => issue.Context.Values)).Contains("/Users/example", StringComparison.Ordinal), "Process failure context should redact local paths.");
        TestAssert.True(!string.Join("|", failed.Issues.SelectMany(issue => issue.Context.Values)).Contains("token=abc", StringComparison.Ordinal), "Process failure context should redact token-like values.");

        using var missingProject = CreateReadyProject();
        var missing = new BuildCliCommandService(new ArtifactWritingProcessRunner
        {
            OnRun = (_, _, _) => new ProcessRunResult(0, "ok", "")
        }).Execute(Request(
            missingProject.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "build/preflight/linux/GameFramework-at-Godot.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, missing.Status);
        RequireIssue(missing, "gf.build.real_export.artifact_missing");

        using var emptyProject = CreateReadyProject();
        var empty = new BuildCliCommandService(new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                Write(workingDirectory, arguments[^1], string.Empty);
                return new ProcessRunResult(0, "ok", "");
            }
        }).Execute(Request(
            emptyProject.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "build/preflight/linux/GameFramework-at-Godot.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, empty.Status);
        RequireIssue(empty, "gf.build.real_export.artifact_empty");

        using var sidecarProject = CreateReadyProject();
        var sidecarMissing = new BuildCliCommandService(new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                Write(workingDirectory, arguments[^1], "binary");
                return new ProcessRunResult(0, "ok", "");
            }
        }).Execute(Request(
            sidecarProject.Root,
            "gf-build-export",
            presetName: "Linux Debug Preflight",
            artifactPath: "build/preflight/linux/GameFramework-at-Godot.x86_64"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, sidecarMissing.Status);
        RequireIssue(sidecarMissing, "gf.build.real_export.artifact_dotnet_payload_missing");

        using var macosShellProject = CreateReadyProject();
        WriteProfile(macosShellProject.Root, "macos-debug", "macos", "profiles/macos-debug.json");
        WriteExportPresets(macosShellProject.Root, includeMacos: true);
        var shellOnly = new BuildCliCommandService(new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                WriteZip(workingDirectory, arguments[^1], ("GameFramework-at-Godot.app/Contents/Resources/GameFramework-at-Godot.pck", "pck"));
                return new ProcessRunResult(0, "ok", "");
            }
        }).Execute(Request(
            macosShellProject.Root,
            "gf-build-export",
            profilePath: "profiles/macos-debug.json",
            presetName: "macOS Debug Preflight",
            artifactPath: "build/preflight/macos/GameFramework-at-Godot.zip"));

        TestAssert.Equal(BuildCliCommandStatus.Blocked, shellOnly.Status);
        RequireIssue(shellOnly, "gf.build.real_export.artifact_dotnet_payload_missing");
    }

    public static void MatrixCommandKeepsIosAsManualHandoff()
    {
        using var temp = CreateReadyProject();
        WriteProfile(temp.Root, "ios-debug", "ios", "profiles/ios-debug.json");
        WriteMatrix(temp.Root);
        WriteExportPresets(temp.Root, includeIos: true);

        var runner = new ArtifactWritingProcessRunner
        {
            OnRun = (_, arguments, workingDirectory) =>
            {
                if (arguments.Contains("iOS Debug Preflight", StringComparer.Ordinal))
                {
                    return new ProcessRunResult(1, "", "Xcode signing/project export unavailable in hosted Linux runner");
                }

                WriteDesktopDotNetArtifact(workingDirectory, arguments[^1], "linux");
                return new ProcessRunResult(0, "ok", "");
            }
        };

        var result = new BuildCliCommandService(runner).Execute(Request(
            temp.Root,
            "gf-build-export-matrix",
            matrixPath: MatrixRelativePath));

        TestAssert.Equal(BuildCliCommandStatus.ManualRequired, result.Status);
        TestAssert.Equal(BuildCliCommandService.ExitManualRequired, result.ExitCode);
        TestAssert.True(File.Exists(Path.Combine(temp.Root, "build", "preflight", "linux", "GameFramework-at-Godot.x86_64")), "Required Linux artifact should still be verified before iOS manual handoff.");
        TestAssert.True(result.Issues.Any(issue => issue.Context.TryGetValue("target_platform", out var target) && target == "ios" && issue.Context.TryGetValue("status", out var status) && status == "ManualRequired"), "iOS matrix entry should be downgraded to explicit manual handoff.");
    }

    public static void WorkflowDocumentsHostedGodotTemplatesAndArtifactUploads()
    {
        var root = TestRepository.FindRepositoryRoot();
        var workflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "export-artifacts.yml"));
        var testsWorkflow = File.ReadAllText(Path.Combine(root, ".github", "workflows", "tests.yml"));

        RequireContains(workflow, "GODOT_LINUX_DOTNET_URL", "Hosted CI should install Godot instead of relying on a pre-set GODOT_BIN.");
        RequireContains(workflow, "GODOT_DOTNET_TEMPLATES_URL", "Hosted CI should install Godot export templates.");
        RequireContains(workflow, "push:", "Hosted CI should run export artifacts on main pushes.");
        RequireContains(workflow, "project.godot", "Hosted CI should rerun exports when the Godot project changes.");
        RequireContains(workflow, "src/GameFramework.Runtime.Core/**", "Hosted CI should rerun exports when runtime Core changes.");
        RequireContains(workflow, "addons/**", "Hosted CI should rerun exports when exported addons/resources change.");
        RequireContains(workflow, "sdkmanager", "Hosted CI should install Android SDK packages for debug APK export.");
        RequireContains(workflow, "editor_settings-4.7.tres", "Hosted CI should configure Godot editor settings for Android export.");
        RequireContains(workflow, "export/android/java_sdk_path", "Hosted CI should set the Java SDK path Godot requires for Android export.");
        RequireContains(workflow, "export/android/android_sdk_path", "Hosted CI should set the Android SDK path Godot requires for Android export.");
        RequireContains(workflow, "gf-build-export-matrix", "Hosted CI should run the real export matrix command.");
        RequireContains(workflow, "profiles/export-matrix-debug.json", "Hosted CI should use the committed export matrix.");
        RequireContains(workflow, "actions/upload-artifact@v4", "Hosted CI should upload artifacts and evidence.");
        RequireContains(workflow, "name: windows-debug", "Hosted CI should upload a named Windows artifact.");
        RequireContains(workflow, "build/preflight/windows/**", "Hosted CI should upload Windows executable sidecars.");
        RequireContains(workflow, "name: macos-debug", "Hosted CI should upload a named macOS artifact.");
        RequireContains(workflow, "name: android-debug", "Hosted CI should upload a named Android artifact.");
        RequireContains(workflow, "build/preflight/linux/**", "Hosted CI should upload Linux executable sidecars.");
        RequireContains(workflow, "gf-build-real-export-evidence", "Hosted CI should upload real export evidence.");
        TestAssert.True(!workflow.Contains("profiles/*-debug.json", StringComparison.Ordinal), "Workflow must not glob the matrix file as a profile.");
        TestAssert.True(!testsWorkflow.Contains("profiles/*-debug.json", StringComparison.Ordinal), "Tests workflow must not glob the matrix file as a profile.");
    }

    public static void EvidenceDocumentsRealExportScopeAndEpic()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = File.ReadAllText(Path.Combine(root, ToSystemPath(EvidenceRelativePath)));
        var epic = File.ReadAllText(Path.Combine(root, ToSystemPath(EpicRelativePath)));

        RequireContains(evidence, "GF-BUILD 真实导出产物与 Hosted CI 矩阵证据", "Evidence should document the P1 real export scope.");
        RequireContains(evidence, "Hosted CI run：待运行", "Evidence must not claim hosted CI success before a real run exists.");
        RequireContains(evidence, "Windows/macOS/Android 为 P1 blocking artifact", "Evidence should document the layered artifact gate.");
        RequireContains(evidence, "iOS unsigned export/project 为 manual handoff", "Evidence should document the iOS signing boundary.");
        RequireContains(evidence, "gf-build-export-matrix", "Evidence should cite the matrix command.");
        RequireContains(epic, "Hosted CI 成功 run 之前，P1 不能声明完成", "Epic should preserve the hosted CI completion gate.");
        RequireContains(epic, "Story 003", "Epic should include the hosted CI artifact pipeline slice.");
    }

    private static BuildCliCommandRequest Request(
        string root,
        string command,
        string profilePath = "profiles/linux-debug.json",
        string presetName = "",
        string artifactPath = "",
        string matrixPath = "",
        string evidencePath = EvidenceRelativePath)
    {
        return new BuildCliCommandRequest
        {
            CommandName = command,
            RepositoryRoot = root,
            ProfilePath = profilePath,
            ExportPresetName = presetName,
            ExportedArtifactPath = artifactPath,
            ExportMatrixPath = matrixPath,
            EvidencePath = evidencePath,
            FrameworkVersion = "0.2.0-framework",
            ConfigBuildId = "config-20260708",
            BuildId = "build-20260708",
            DryRun = false,
            Godot = BuildToolAvailability.Available("godot", "4.7", "4.7.stable.mono", "godot"),
            DotNet = BuildToolAvailability.Available("dotnet", "8.0", "8.0.100", "dotnet")
        };
    }

    private static TempProject CreateReadyProject()
    {
        var temp = new TempProject();
        WriteProfile(temp.Root, "linux-debug", "linux", "profiles/linux-debug.json");
        WriteProjectFiles(temp.Root);
        WriteGeneratedConfig(temp.Root);
        WriteDefaultResourceFiles(temp.Root);
        WriteManifests(temp.Root);
        WriteExportPresets(temp.Root);
        return temp;
    }

    private static void WriteProfile(string root, string profileId, string targetPlatform, string relativePath)
    {
        var profile = new BuildProfile
        {
            ProfileId = profileId,
            TargetPlatform = targetPlatform,
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = [],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.2.3",
            BuildNumber = "20260708",
            ResourceManifestVersion = "res-20260708"
        };
        Write(root, relativePath, JsonSerializer.Serialize(profile, BuildProfileJsonOptions) + Environment.NewLine);
    }

    private static void WriteProjectFiles(string root)
    {
        Write(root, "GameFramework-at-Godot.csproj", "<Project Sdk=\"Godot.NET.Sdk/4.7.0\"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>");
        Write(root, "project.godot", "[application]\nconfig/name=\"GF-BUILD Real Export Test\"\n");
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
        Write(root, "scenes/default/Loading.tscn", "[gd_scene format=3]\n[node name=\"Loading\" type=\"Control\"]\n");
        Write(root, "scenes/default/MainMenu.tscn", "[gd_scene format=3]\n[node name=\"MainMenu\" type=\"Control\"]\n");
        Write(root, "addons/game_framework/fairygui/FrameworkHome/FrameworkHome_fui.bytes", "fairygui-home");
        Write(root, "addons/game_framework/generated/config/bin/projectdefault_startupconfig.bytes", "startup-config");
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

    private static void WriteMatrix(string root)
    {
        Write(
            root,
            MatrixRelativePath,
            """
            {
              "schemaVersion": "1",
              "entries": [
                {
                  "id": "linux-debug",
                  "profile": "profiles/linux-debug.json",
                  "preset": "Linux Debug Preflight",
                  "artifact": "build/preflight/linux/GameFramework-at-Godot.x86_64",
                  "targetPlatform": "linux",
                  "runner": "ubuntu-latest",
                  "hostedCiRequired": true,
                  "artifactRequired": true,
                  "allowManualHandoff": false
                },
                {
                  "id": "ios-debug",
                  "profile": "profiles/ios-debug.json",
                  "preset": "iOS Debug Preflight",
                  "artifact": "build/preflight/ios/GameFramework-at-Godot.zip",
                  "targetPlatform": "ios",
                  "runner": "ubuntu-latest",
                  "hostedCiRequired": true,
                  "artifactRequired": false,
                  "allowManualHandoff": true
                }
              ]
            }
            """);
    }

    private static void WriteExportPresets(string root, bool includeMacos = false, bool includeIos = false)
    {
        var presets = """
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
            """;

        if (includeMacos)
        {
            presets += """

            [preset.1]
            name="macOS Debug Preflight"
            platform="macOS"
            runnable=true
            export_filter="all_resources"
            include_filter=""
            exclude_filter=""
            export_path="build/preflight/macos/GameFramework-at-Godot.zip"

            [preset.1.options]
            application/bundle_identifier="com.ccgs.gameframework"
            """;
        }

        if (includeIos)
        {
            presets += """

            [preset.2]
            name="iOS Debug Preflight"
            platform="iOS"
            runnable=true
            export_filter="all_resources"
            include_filter=""
            exclude_filter=""
            export_path="build/preflight/ios/GameFramework-at-Godot.zip"

            [preset.2.options]
            application/app_store_team_id=""
            """;
        }

        Write(root, "export_presets.cfg", presets);
    }

    private static BuildExportMatrix ReadMatrix(string path)
    {
        return JsonSerializer.Deserialize<BuildExportMatrix>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
               ?? throw new InvalidDataException("Export matrix could not be parsed.");
    }

    private static void RequireEntry(
        BuildExportMatrix matrix,
        string id,
        string targetPlatform,
        string profilePath,
        string presetName,
        string artifactPath,
        bool artifactRequired,
        bool allowManualHandoff)
    {
        var entry = matrix.Entries.Single(item => item.Id == id);
        TestAssert.Equal(targetPlatform, entry.TargetPlatform);
        TestAssert.Equal(profilePath, entry.ProfilePath);
        TestAssert.Equal(presetName, entry.PresetName);
        TestAssert.Equal(artifactPath, entry.ArtifactPath);
        TestAssert.Equal(artifactRequired, entry.ArtifactRequired);
        TestAssert.Equal(allowManualHandoff, entry.AllowManualHandoff);
    }

    private static void RequireIssue(BuildCliCommandResult result, string code)
    {
        TestAssert.True(result.Issues.Any(issue => issue.Code == code), "Expected issue: " + code);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void Write(string root, string relativePath, string text)
    {
        var path = Path.Combine(root, ToSystemPath(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void WriteZip(string root, string relativePath, params (string Path, string Text)[] entries)
    {
        var path = Path.Combine(root, ToSystemPath(relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var entry in entries)
        {
            var zipEntry = archive.CreateEntry(entry.Path);
            using var writer = new StreamWriter(zipEntry.Open());
            writer.Write(entry.Text);
        }
    }

    private static void WriteDesktopDotNetArtifact(string root, string artifactPath, string targetPlatform)
    {
        var artifactName = Path.GetFileNameWithoutExtension(artifactPath);
        var artifactDirectory = Path.GetDirectoryName(artifactPath)!.Replace('\\', '/');
        var platformSuffix = targetPlatform == "windows" ? "windows_x86_64" : "linuxbsd_x86_64";
        Write(root, artifactPath, "binary");
        Write(root, $"{artifactDirectory}/{artifactName}.pck", "pck");
        Write(root, $"{artifactDirectory}/data_{artifactName}_{platformSuffix}/GodotSharp.dll", "godot-sharp");
        Write(root, $"{artifactDirectory}/data_{artifactName}_{platformSuffix}/{artifactName}.dll", "project-assembly");
    }

    private static string Read(string root, string relativePath)
    {
        return File.ReadAllText(Path.Combine(root, ToSystemPath(relativePath)));
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private sealed class ArtifactWritingProcessRunner : IProcessRunner
    {
        public List<string> Commands { get; } = [];
        public List<bool> RedirectOutputValues { get; } = [];

        public Func<string, IReadOnlyList<string>, string, ProcessRunResult>? OnRun { get; init; }

        public Task<ProcessRunResult> RunAsync(
            string fileName,
            IReadOnlyList<string> arguments,
            string workingDirectory,
            CancellationToken cancellationToken = default,
            bool redirectOutput = true)
        {
            Commands.Add(fileName + " " + string.Join(" ", arguments));
            RedirectOutputValues.Add(redirectOutput);
            return Task.FromResult(OnRun?.Invoke(fileName, arguments, workingDirectory) ?? new ProcessRunResult(0, "ok", ""));
        }
    }
}
