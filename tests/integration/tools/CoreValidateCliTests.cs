using System.Diagnostics;
using System.Text.Json;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class CoreValidateCliTests
{
    private static readonly JsonSerializerOptions JsonWriteOptions = new()
    {
        WriteIndented = true
    };

    public static void CoreValidateCommandIsRegisteredAndUsesReportModel()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "GameFrameworkManager.Cli", "Program.cs"));

        TestAssert.True(source.Contains("case \"core-validate\":", StringComparison.Ordinal), "CLI should register a core-validate command.");
        TestAssert.True(source.Contains("CoreValidationService", StringComparison.Ordinal), "CLI should consume Story 001 CoreValidationService.");
        TestAssert.True(source.Contains("CoreValidationCliOutput.Format", StringComparison.Ordinal), "CLI should use deterministic Core validation output formatting.");
    }

    public static void HealthyCoreValidationProcessExitsZeroAndPrintsSummary()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));
        WriteCliValidationFiles(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), Lock("gf_core", "core", "1.0.0", "addons/core"));

        var result = RunCoreValidateProcess(project.Root);

        TestAssert.Equal(0, result.ExitCode);
        TestAssert.True(string.IsNullOrWhiteSpace(result.Stderr), "Healthy CLI process should not write stderr.");
        AssertContains(result.OutputLines, "Core Validation Report");
        AssertContains(result.OutputLines, "Overall Status: Healthy");
        AssertContains(result.OutputLines, "Core Bootable: yes");
        AssertContains(result.OutputLines, "Exit Code: 0");
        AssertContains(result.OutputLines, "[Autoload Readiness] Status=Healthy");
    }

    public static void BlockingCoreValidationProcessExitsNonZeroAndPrintsBlockingFindings()
    {
        using var project = CreateProject(includeAutoload: false, includeCoreScript: false, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));
        WriteCliValidationFiles(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), Lock("gf_core", "core", "1.0.0", "addons/core"));

        var result = RunCoreValidateProcess(project.Root);

        TestAssert.Equal(1, result.ExitCode);
        AssertContains(result.OutputLines, "Overall Status: Failed");
        AssertContains(result.OutputLines, "Core Bootable: no");
        AssertContains(result.OutputLines, "Exit Code: 1");
        AssertContains(result.OutputLines, "Error: gf.core.runtime_script_missing (GF-CORE) BlocksCoreBoot=yes");
        AssertContains(result.OutputLines, "Error: gf.boot.missing_autoload (GF-BOOT) BlocksCoreBoot=yes");
        AssertContains(result.OutputLines, "Error: gf.boot.autoload_script_missing (GF-BOOT) BlocksCoreBoot=yes");
    }

    public static void HealthyCoreValidationOutputIsDeterministicAndExitZero()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: true);
        Directory.CreateDirectory(Path.Combine(project.Root, "addons", "core"));

        var report = Validate(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), Lock("gf_core", "core", "1.0.0", "addons/core"));
        var first = CoreValidationCliOutput.Format(report);
        var second = CoreValidationCliOutput.Format(report);

        TestAssert.Equal(0, CoreValidationCliOutput.GetExitCode(report));
        TestAssert.Equal(string.Join('\n', first), string.Join('\n', second));
        AssertContains(first, "Core Validation Report");
        AssertContains(first, "Overall Status: Healthy");
        AssertContains(first, "Core Bootable: yes");
        AssertContains(first, "[Core Installed State] Status=Healthy");
        AssertContains(first, "[Autoload Readiness] Status=Healthy");
        AssertContains(first, "[Diagnostics Summary] Status=Healthy");
        AssertContains(first, "[Manifest Validation] Status=Healthy");
        AssertContains(first, "[Local File Presence] Status=Healthy");
        AssertContains(first, "[AI Tooling State] Status=Healthy");
        AssertContains(first, "Next Actions:");
    }

    public static void BlockingCoreValidationReturnsNonZeroAndPrintsAllBlockingFindings()
    {
        using var project = CreateProject(includeAutoload: false, includeCoreScript: false, includeReadyAiState: true);

        var report = Validate(project.Root, Manifest(InstallableAddon("gf_core", "core", "addons/core")), new LockFile());
        var output = CoreValidationCliOutput.Format(report);

        TestAssert.Equal(1, CoreValidationCliOutput.GetExitCode(report));
        AssertContains(output, "Overall Status: Failed");
        AssertContains(output, "Core Bootable: no");
        AssertContains(output, "Error: gf.core.runtime_script_missing (GF-CORE) BlocksCoreBoot=yes");
        AssertContains(output, "Error: gf.boot.missing_autoload (GF-BOOT) BlocksCoreBoot=yes");
        AssertContains(output, "Error: gf.boot.autoload_script_missing (GF-BOOT) BlocksCoreBoot=yes");
        AssertContains(output, "Error: gf.boot.preflight_blocked_by_autoload (GF-BOOT) BlocksCoreBoot=yes");
    }

    public static void WarningsManualGuidanceAndDeferredPackagesExitZero()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var manifest = Manifest(
            InstallableAddon("optional_tool", "optional", "addons/optional-missing"),
            ManualAddon("platform_steam", "platform_optional", "addons/platform/steam", "Configure Steam SDK only for Steam builds."),
            ManualAddon("default_ui", "project_default", "addons/default-ui", "Project Default UI remains replaceable."));
        var lockFile = Lock("optional_tool", "optional", "0.9.0", "addons/optional-old");

        var report = Validate(project.Root, manifest, lockFile);
        var output = CoreValidationCliOutput.Format(report);

        TestAssert.Equal(0, CoreValidationCliOutput.GetExitCode(report));
        AssertContains(output, "Core Bootable: yes");
        AssertContains(output, "Warning: gf.lock.version_drift (GF-MANIFEST) BlocksCoreBoot=no");
        AssertContains(output, "Warning: gf.lock.target_drift (GF-MANIFEST) BlocksCoreBoot=no");
        AssertContains(output, "Error: gf.local.target_missing (GF-MANIFEST) BlocksCoreBoot=no");
        AssertContains(output, "Info: gf.manifest.manual_source (GF-MANIFEST) BlocksCoreBoot=no");
        AssertContains(output, "Info: gf.ai.core_missing (GF-AI) BlocksCoreBoot=no");
    }

    public static void CliValidationOutputDocumentsEditorIndependenceAndSanitizesPaths()
    {
        using var project = CreateProject(includeAutoload: true, includeCoreScript: true, includeReadyAiState: false);
        var report = Validate(project.Root, Manifest(ManualAddon("manual_optional", "optional", "addons/manual", "Do not include local generated content.")), new LockFile());
        var text = string.Join('\n', CoreValidationCliOutput.Format(report));

        TestAssert.True(!text.Contains(project.Root, StringComparison.Ordinal), "CLI output should not leak absolute temporary project paths.");
        TestAssert.True(!text.Contains("EditorInterface", StringComparison.Ordinal), "CLI output should not claim editor API validation.");
        TestAssert.True(!text.Contains("GdUnit pass", StringComparison.OrdinalIgnoreCase), "CLI output should not claim GdUnit/headless execution.");
        TestAssert.True(text.Contains("Limits: CLI validation does not launch the Godot editor", StringComparison.Ordinal), "CLI output should document CLI-only validation limits.");
    }

    public static void SprintEvidenceDocumentsCoreValidationCli()
    {
        var root = RepositoryRoot();
        var evidencePath = Path.Combine(root, "ccgs-data", "production", "qa", "evidence", "sprint-2-core-validation-cli.md");
        var evidence = File.ReadAllText(evidencePath);

        TestAssert.True(evidence.Contains("core-validate", StringComparison.Ordinal), "Evidence should record the CLI command.");
        TestAssert.True(evidence.Contains("Exit-code policy", StringComparison.Ordinal), "Evidence should record exit-code behavior.");
        TestAssert.True(evidence.Contains("Godot editor/headless", StringComparison.Ordinal), "Evidence should record CLI-only validation limits.");
        TestAssert.True(evidence.Contains("tests/integration/tools/CoreValidateCliTests.cs", StringComparison.Ordinal), "Evidence should cite the integration test.");
    }

    private static CoreValidationReport Validate(string projectRoot, AddonManifest manifest, LockFile lockFile)
    {
        return new CoreValidationService().ValidateProject(projectRoot, manifest, lockFile);
    }

    private static void WriteCliValidationFiles(string projectRoot, AddonManifest manifest, LockFile lockFile)
    {
        File.WriteAllText(
            Path.Combine(projectRoot, "framework.addons.json"),
            JsonSerializer.Serialize(manifest, JsonWriteOptions) + Environment.NewLine);
        new LockFileService().Save(Path.Combine(projectRoot, "framework.addons.lock.json"), lockFile);
    }

    private static CliProcessResult RunCoreValidateProcess(string projectRoot)
    {
        var cliDll = FindCliDll();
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
        process.StartInfo.ArgumentList.Add(cliDll);
        process.StartInfo.ArgumentList.Add(projectRoot);
        process.StartInfo.ArgumentList.Add("core-validate");

        TestAssert.True(process.Start(), "CLI process should start.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(10000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("core-validate CLI process did not exit within 10 seconds.");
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
            RepositoryRoot(),
            "src",
            "GameFrameworkManager.Cli",
            "bin",
            ResolveBuildConfiguration(),
            "net8.0",
            "GameFrameworkManager.Cli.dll");

        if (!File.Exists(cliDll))
        {
            throw new FileNotFoundException("GameFrameworkManager.Cli.dll was not found. Build GameFrameworkManager.Cli before running CLI process integration tests.", cliDll);
        }

        return cliDll;
    }

    private static string ResolveBuildConfiguration()
    {
        var baseDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        return baseDirectory.Parent?.Name ?? "Debug";
    }

    private static TempProject CreateProject(bool includeAutoload, bool includeCoreScript, bool includeReadyAiState)
    {
        var project = new TempProject();
        var settings = "[application]" + Environment.NewLine +
                       "config/name=\"Core Validate CLI Test\"" + Environment.NewLine +
                       Environment.NewLine +
                       "[autoload]" + Environment.NewLine +
                       (includeAutoload
                           ? "GameFrameworkRoot=\"*res://src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs\"" + Environment.NewLine
                           : "");
        File.WriteAllText(Path.Combine(project.Root, "project.godot"), settings);

        if (includeCoreScript)
        {
            var scriptPath = Path.Combine(project.Root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);
            File.WriteAllText(scriptPath, "using Godot; public partial class GameFrameworkRoot : Node { }" + Environment.NewLine);
        }

        if (includeReadyAiState)
        {
            Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-upstream"));
            Directory.CreateDirectory(Path.Combine(project.Root, ".ccgs-core"));
            Directory.CreateDirectory(Path.Combine(project.Root, "ccgs-data"));
            Directory.CreateDirectory(Path.Combine(project.Root, ".agents"));
            File.WriteAllText(Path.Combine(project.Root, ".ccgs-core", "init.sh"), "#!/bin/bash" + Environment.NewLine);
            File.WriteAllText(Path.Combine(project.Root, "AGENTS.md"), "local entry" + Environment.NewLine);
            File.WriteAllText(
                Path.Combine(project.Root, ".gitignore"),
                string.Join(Environment.NewLine, AiFrameworkConfig.CreateDefault().GeneratedPaths) + Environment.NewLine);
        }

        return project;
    }

    private static AddonManifest Manifest(params AddonEntry[] addons)
    {
        return new AddonManifest
        {
            ManifestVersion = "1",
            GodotVersion = "4.7",
            Addons = addons.ToList()
        };
    }

    private static AddonEntry InstallableAddon(string id, string category, string targetPath)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = category,
            Version = "1.0.0",
            SourceKind = "zip",
            SourceUrl = "https://example.invalid/" + id + ".zip",
            TargetPath = targetPath
        };
    }

    private static AddonEntry ManualAddon(string id, string category, string targetPath, string requirement)
    {
        return new AddonEntry
        {
            Id = id,
            Name = id,
            Category = category,
            Version = "1.0.0",
            SourceKind = "manual",
            TargetPath = targetPath,
            ManualRequirements = [requirement]
        };
    }

    private static LockFile Lock(string id, string category, string version, string targetPath)
    {
        return new LockFile
        {
            Installed =
            [
                new LockEntry
                {
                    Id = id,
                    Name = id,
                    Category = category,
                    Version = version,
                    TargetPath = targetPath,
                    Enabled = false
                }
            ]
        };
    }

    private static void AssertContains(IReadOnlyList<string> lines, string expected)
    {
        TestAssert.True(lines.Any(line => line.Contains(expected, StringComparison.Ordinal)), "Expected CLI output line containing: " + expected);
    }

    private static string RepositoryRoot()
    {
        var current = AppContext.BaseDirectory;
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (File.Exists(Path.Combine(current, "GameFramework-at-Godot.csproj")))
            {
                return current;
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }

        throw new DirectoryNotFoundException("Repository root was not found.");
    }

    private sealed record CliProcessResult(int ExitCode, string Stdout, string Stderr)
    {
        public IReadOnlyList<string> OutputLines =>
            (Stdout + Environment.NewLine + Stderr)
            .Split([Environment.NewLine], StringSplitOptions.RemoveEmptyEntries);
    }
}
