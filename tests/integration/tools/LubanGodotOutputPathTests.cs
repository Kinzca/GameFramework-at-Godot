using System.Diagnostics;

internal static class LubanGodotOutputPathTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-luban-generation.md";
    private const string ShellScriptRelativePath = "Luban/gen_client_bin.sh";
    private const string BatchScriptRelativePath = "Luban/gen_client_bin.bat";
    private const string GodotCodePath = "addons/game_framework/generated/config";
    private const string GodotDataPath = "addons/game_framework/generated/config/bin";
    private const string GodotCodeResPath = "res://addons/game_framework/generated/config/";
    private const string GodotDataResPath = "res://addons/game_framework/generated/config/bin/";

    private static readonly string[] UnityOutputTokens =
    [
        "Client/Assets",
        "Client\\Assets",
        "Client%5CAssets",
        "AssetRaw",
        "GameMain",
        "HotFix",
        "UnityGameFramework",
        "HybridCLR",
        "YooAsset"
    ];

    private static readonly string[] MachineLocalOrIgnoredOutputTokens =
    [
        "/Users/",
        "C:\\",
        "ccgs-data",
        "ccgs-data\\"
    ];

    public static void GenerationScriptsRemoveUnityOutputPaths()
    {
        var shell = ReadRepositoryFile(ShellScriptRelativePath);
        var batch = ReadRepositoryFile(BatchScriptRelativePath);

        AssertNoUnityTokens(shell, ShellScriptRelativePath);
        AssertNoUnityTokens(batch, BatchScriptRelativePath);
        TestAssert.True(!batch.Contains("pause", StringComparison.OrdinalIgnoreCase), "Batch wrapper should not pause automated generation.");
    }

    public static void GenerationScriptsDeclareGodotRuntimeOutputPaths()
    {
        var shell = NormalizePathSeparators(ReadRepositoryFile(ShellScriptRelativePath));
        var batch = NormalizePathSeparators(ReadRepositoryFile(BatchScriptRelativePath));
        var evidence = ReadEvidence();

        RequireContains(shell, GodotCodePath, "Shell script should declare generated C# project-relative output path.");
        RequireContains(shell, GodotDataPath, "Shell script should declare generated binary data project-relative output path.");
        RequireContains(shell, GodotCodeResPath, "Shell script should document generated C# res:// boundary.");
        RequireContains(shell, GodotDataResPath, "Shell script should document generated binary data res:// boundary.");
        RequireContains(batch, GodotCodePath, "Batch script should declare generated C# project-relative output path.");
        RequireContains(batch, GodotDataPath, "Batch script should declare generated binary data project-relative output path.");
        RequireContains(batch, GodotCodeResPath, "Batch script should document generated C# res:// boundary.");
        RequireContains(batch, GodotDataResPath, "Batch script should document generated binary data res:// boundary.");
        RequireContains(shell, ".godot/gfg_tools/luban/Luban.dll", "Shell script should use the Manager-owned Luban tool target.");
        RequireContains(batch, ".godot/gfg_tools/luban/Luban.dll", "Batch script should use the Manager-owned Luban tool target.");

        RequireContains(evidence, "Story 002: Godot Output Path Rewrite And Generation Script Boundary", "Evidence should include Story 002 section.");
        RequireContains(evidence, "| Generated C# | `addons/game_framework/generated/config` | `res://addons/game_framework/generated/config/` | PASS |", "Evidence should record C# output path.");
        RequireContains(evidence, "| Generated binary data | `addons/game_framework/generated/config/bin` | `res://addons/game_framework/generated/config/bin/` | PASS |", "Evidence should record binary output path.");
    }

    public static void ShellDryRunWorksFromRepositoryRootAndLubanRoot()
    {
        var root = TestRepository.FindRepositoryRoot();

        var rootRun = OperatingSystem.IsWindows()
            ? RunBatchDryRun(root, "Luban\\gen_client_bin.bat")
            : RunBashDryRun(root, "Luban/gen_client_bin.sh");
        var lubanRun = OperatingSystem.IsWindows()
            ? RunBatchDryRun(Path.Combine(root, "Luban"), "gen_client_bin.bat")
            : RunBashDryRun(Path.Combine(root, "Luban"), "gen_client_bin.sh");

        AssertDryRunOutput(NormalizePathSeparators(rootRun.Output), "repository-root dry-run output");
        AssertDryRunOutput(NormalizePathSeparators(lubanRun.Output), "Luban-root dry-run output");
    }

    public static void GenerationScriptsAvoidMachineLocalAndIgnoredOutputPaths()
    {
        var shell = ReadRepositoryFile(ShellScriptRelativePath);
        var batch = ReadRepositoryFile(BatchScriptRelativePath);

        foreach (var forbidden in MachineLocalOrIgnoredOutputTokens)
        {
            RejectContains(shell, forbidden, $"{ShellScriptRelativePath} should not commit machine-local or ignored output token `{forbidden}`.");
            RejectContains(batch, forbidden, $"{BatchScriptRelativePath} should not commit machine-local or ignored output token `{forbidden}`.");
        }
    }

    public static void GeneratedCSharpOutputStaysInsideRootBuildBoundary()
    {
        var rootProject = ReadRepositoryFile("GameFramework-at-Godot.csproj");
        var normalizedRootProject = NormalizePathSeparators(rootProject);

        var exclusionLines = normalizedRootProject
            .Split('\n')
            .Where(line => line.Contains("Compile Remove", StringComparison.Ordinal) || line.Contains("DefaultItemExcludes", StringComparison.Ordinal))
            .ToList();

        foreach (var line in exclusionLines)
        {
            RejectContains(line, GodotCodePath, "Generated C# output path should not be excluded from root compile items.");
            RejectContains(line, "addons/game_framework/generated", "Generated C# output directory should not be excluded from root compile items.");
        }

        var shell = NormalizePathSeparators(ReadRepositoryFile(ShellScriptRelativePath));
        RequireContains(shell, $"OUTPUT_CODE_PATH=\"{GodotCodePath}\"", "Generated C# output path should stay inside project-owned addon path.");
        RequireContains(shell, $"OUTPUT_DATA_PATH=\"{GodotDataPath}\"", "Generated binary output path should stay inside project-owned addon path.");
    }

    public static void StoryTwoEvidenceDocumentsDryRunAndRuntimeBridgeBoundary()
    {
        var evidence = ReadEvidence();

        RequireContains(evidence, "`bash Luban/gen_client_bin.sh --dry-run`", "Evidence should record repository-root dry-run command.");
        RequireContains(evidence, "`cd Luban && bash gen_client_bin.sh --dry-run`", "Evidence should record Luban-root dry-run command.");
        RequireContains(evidence, "| `Client/Assets/AssetRaw/Configs` | ABSENT_FROM_ACTIVE_SCRIPT |", "Evidence should reject Unity binary output path.");
        RequireContains(evidence, "| `Client/Assets/GameMain/Scripts/HotFix/GameProto/GameConfig` | ABSENT_FROM_ACTIVE_SCRIPT |", "Evidence should reject Unity C# output path.");
        RequireContains(evidence, "No `IConfigService`, GF-RESOURCE, generated config runtime bridge, FairyGUI, or runtime UI adapter was implemented in Story 002.", "Evidence should keep runtime bridge out of Story 002.");
        RequireContains(evidence, "| `dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build` | PASS |", "Evidence should record test runner pass.");
    }

    private static string ReadEvidence()
    {
        return ReadRepositoryFile(EvidenceRelativePath);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static string NormalizePathSeparators(string value)
    {
        return value.Replace('\\', '/');
    }

    private static (int ExitCode, string Output) RunBashDryRun(string workingDirectory, string scriptPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "bash",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(scriptPath);
        startInfo.ArgumentList.Add("--dry-run");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start bash dry-run.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        TestAssert.Equal(0, process.ExitCode);
        TestAssert.True(string.IsNullOrWhiteSpace(error), "Dry-run should not write stderr: " + error);
        return (process.ExitCode, output);
    }

    /// <summary>在 Windows 上使用原生批处理验证相同的跨工作目录 dry-run 契约。</summary>
    private static (int ExitCode, string Output) RunBatchDryRun(string workingDirectory, string scriptPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("/d");
        startInfo.ArgumentList.Add("/c");
        startInfo.ArgumentList.Add(scriptPath);
        startInfo.ArgumentList.Add("--dry-run");

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start batch dry-run.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        TestAssert.Equal(0, process.ExitCode);
        TestAssert.True(string.IsNullOrWhiteSpace(error), "Dry-run should not write stderr: " + error);
        return (process.ExitCode, output);
    }

    private static void AssertDryRunOutput(string output, string label)
    {
        RequireContains(output, $"outputCodePath={GodotCodePath}", label + " should print generated C# path.");
        RequireContains(output, $"outputDataPath={GodotDataPath}", label + " should print generated binary path.");
        RequireContains(output, $"outputCodeResPath={GodotCodeResPath}", label + " should print generated C# res:// path.");
        RequireContains(output, $"outputDataResPath={GodotDataResPath}", label + " should print generated binary res:// path.");
        AssertNoUnityTokens(output, label);
        RejectContains(output, "/Users/", label + " should not print machine-local absolute paths.");
    }

    private static void AssertNoUnityTokens(string value, string label)
    {
        foreach (var token in UnityOutputTokens)
        {
            RejectContains(value, token, $"{label} should not contain Unity-only token `{token}`.");
        }
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string forbidden, string message)
    {
        TestAssert.True(!value.Contains(forbidden, StringComparison.Ordinal), message);
    }
}
