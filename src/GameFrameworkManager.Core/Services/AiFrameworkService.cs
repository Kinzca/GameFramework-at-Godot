using System.Text.Json;
using GameFrameworkManager.Core.Models;

namespace GameFrameworkManager.Core.Services;

public sealed class AiFrameworkService
{
    private static readonly string[] EntryTargets = ["claude", "gemini", "cursor", "codex", "all"];
    private readonly IProcessRunner _processRunner;

    public AiFrameworkService(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public AiFrameworkConfig LoadConfig(string projectRoot, string configPath = "framework.ai.json")
    {
        var fullPath = PathSafety.ResolveInside(projectRoot, configPath);
        if (!File.Exists(fullPath))
        {
            return AiFrameworkConfig.CreateDefault();
        }

        var json = File.ReadAllText(fullPath);
        var config = JsonSerializer.Deserialize<AiFrameworkConfig>(json, JsonOptions.Read)
                     ?? throw new InvalidDataException($"Unable to parse AI framework config: {configPath}");
        ValidateConfig(config, configPath);
        return config;
    }

    public void ValidateConfig(AiFrameworkConfig config, string sourceName)
    {
        Require(config.Id, sourceName, "id");
        Require(config.Name, sourceName, "name");
        Require(config.RepositoryUrl, sourceName, "repository_url");
        Require(config.UpstreamPath, sourceName, "upstream_path");
        Require(config.CorePath, sourceName, "core_path");
        Require(config.DataPath, sourceName, "data_path");

        if (!config.DataPath.Equals(config.DataPath.ToLowerInvariant(), StringComparison.Ordinal))
        {
            throw new InvalidDataException($"AI config {sourceName} data_path must be lowercase.");
        }

        if (config.GeneratedPaths.Count == 0)
        {
            throw new InvalidDataException($"AI config {sourceName} must list generated_paths.");
        }
    }

    public AiFrameworkStatus GetStatus(string projectRoot, AiFrameworkConfig config)
    {
        var missingIgnorePatterns = GetMissingIgnorePatterns(projectRoot, config).ToList();
        var corePath = PathSafety.ResolveInside(projectRoot, config.CorePath);

        return new AiFrameworkStatus
        {
            UpstreamExists = Directory.Exists(PathSafety.ResolveInside(projectRoot, config.UpstreamPath)),
            CoreExists = Directory.Exists(corePath),
            InitScriptExists = File.Exists(Path.Combine(corePath, "init.sh")),
            DataExists = Directory.Exists(PathSafety.ResolveInside(projectRoot, config.DataPath)),
            CodexEntryExists = File.Exists(Path.Combine(projectRoot, "AGENTS.md")),
            AgentsBridgeExists = Directory.Exists(Path.Combine(projectRoot, ".agents")),
            IgnoreRulesComplete = missingIgnorePatterns.Count == 0,
            MissingIgnorePatterns = missingIgnorePatterns
        };
    }

    public List<ValidationMessage> ValidateProject(string projectRoot, AiFrameworkConfig config)
    {
        var messages = new List<ValidationMessage>();
        var status = GetStatus(projectRoot, config);

        if (!status.IgnoreRulesComplete)
        {
            messages.Add(new ValidationMessage(
                "Warning",
                config.Id,
                "AI generated output is not fully ignored: " + string.Join(", ", status.MissingIgnorePatterns)));
        }

        if (!status.CoreExists)
        {
            messages.Add(new ValidationMessage("Info", config.Id, "AI core is not installed. Use Install Core before generating entries."));
        }
        else if (!status.InitScriptExists)
        {
            messages.Add(new ValidationMessage("Error", config.Id, $"AI core is missing init.sh under {config.CorePath}."));
        }

        if (status.CoreExists && !status.DataExists)
        {
            messages.Add(new ValidationMessage("Info", config.Id, $"Data directory {config.DataPath} has not been initialized yet."));
        }

        if (messages.Count == 0)
        {
            messages.Add(new ValidationMessage("Info", config.Id, "AI framework status is valid."));
        }

        return messages;
    }

    public void EnsureGeneratedPathsIgnored(string projectRoot, AiFrameworkConfig config)
    {
        var ignorePath = Path.Combine(projectRoot, ".gitignore");
        var existingLines = File.Exists(ignorePath)
            ? File.ReadAllLines(ignorePath).ToList()
            : [];
        var existing = new HashSet<string>(
            existingLines
                .Select(line => NormalizeIgnorePattern(line))
                .Where(line => line.Length > 0 && !line.StartsWith('#')),
            StringComparer.Ordinal);
        var missing = NormalizeGeneratedPaths(config).Where(pattern => !existing.Contains(NormalizeIgnorePattern(pattern))).ToList();

        if (missing.Count == 0)
        {
            return;
        }

        if (existingLines.Count > 0 && existingLines[^1].Length > 0)
        {
            existingLines.Add("");
        }

        existingLines.Add("# Local AI framework initialization output");
        existingLines.AddRange(missing);
        File.WriteAllLines(ignorePath, existingLines);
    }

    public async Task<AiFrameworkOperationResult> InstallCoreAsync(
        string projectRoot,
        AiFrameworkConfig config,
        CancellationToken cancellationToken = default)
    {
        EnsureGeneratedPathsIgnored(projectRoot, config);

        var upstreamPath = PathSafety.ResolveInside(projectRoot, config.UpstreamPath);
        var upstreamGitPath = Path.Combine(upstreamPath, ".git");
        if (Directory.Exists(upstreamPath) && !Directory.Exists(upstreamGitPath))
        {
            throw new InvalidDataException($"{config.UpstreamPath} exists but is not a git checkout.");
        }

        var output = new List<string>();
        if (!Directory.Exists(upstreamPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(upstreamPath)!);
            output.Add(await RunRequiredAsync("git", ["clone", config.RepositoryUrl, upstreamPath], projectRoot, cancellationToken));
        }
        else
        {
            output.Add(await RunRequiredAsync("git", ["-C", upstreamPath, "fetch", "--prune", "--tags", "origin"], projectRoot, cancellationToken));
        }

        if (!string.IsNullOrWhiteSpace(config.Reference))
        {
            output.Add(await RunRequiredAsync("git", ["-C", upstreamPath, "checkout", config.Reference], projectRoot, cancellationToken));
            if (config.Reference.Equals("main", StringComparison.OrdinalIgnoreCase) ||
                config.Reference.Equals("master", StringComparison.OrdinalIgnoreCase))
            {
                output.Add(await RunRequiredAsync("git", ["-C", upstreamPath, "pull", "--ff-only", "origin", config.Reference], projectRoot, cancellationToken));
            }
        }

        var sourceCore = Path.Combine(upstreamPath, config.CorePath);
        if (!Directory.Exists(sourceCore))
        {
            throw new DirectoryNotFoundException($"Upstream checkout does not contain {config.CorePath}.");
        }

        ReplaceDirectory(sourceCore, PathSafety.ResolveInside(projectRoot, config.CorePath), projectRoot);
        WriteDataDirectoryEnv(PathSafety.ResolveInside(projectRoot, config.CorePath), config.DataPath);

        return new AiFrameworkOperationResult(
            config.Id,
            Success: true,
            Message: $"Installed {config.Name} core. Data directory is configured as {config.DataPath}.",
            Output: string.Join(Environment.NewLine, output.Where(line => !string.IsNullOrWhiteSpace(line))));
    }

    public async Task<AiFrameworkOperationResult> VerifyDataAsync(
        string projectRoot,
        AiFrameworkConfig config,
        CancellationToken cancellationToken = default)
    {
        EnsureGeneratedPathsIgnored(projectRoot, config);
        RequireInstalledCore(projectRoot, config);
        WriteDataDirectoryEnv(PathSafety.ResolveInside(projectRoot, config.CorePath), config.DataPath);

        var output = await RunRequiredAsync("bash", [Path.Combine(config.CorePath, "init.sh")], projectRoot, cancellationToken);
        return new AiFrameworkOperationResult(config.Id, true, $"Verified {config.DataPath} skeleton.", output);
    }

    public async Task<AiFrameworkOperationResult> GenerateEntryAsync(
        string projectRoot,
        AiFrameworkConfig config,
        string entryTarget,
        CancellationToken cancellationToken = default)
    {
        if (!EntryTargets.Contains(entryTarget, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"Unknown AI entry target '{entryTarget}'. Expected: {string.Join(", ", EntryTargets)}.");
        }

        EnsureGeneratedPathsIgnored(projectRoot, config);
        RequireInstalledCore(projectRoot, config);
        WriteDataDirectoryEnv(PathSafety.ResolveInside(projectRoot, config.CorePath), config.DataPath);

        var output = await RunRequiredAsync(
            "bash",
            [Path.Combine(config.CorePath, "init.sh"), "--gen-entry", entryTarget],
            projectRoot,
            cancellationToken);
        return new AiFrameworkOperationResult(config.Id, true, $"Generated {entryTarget} AI entry files.", output);
    }

    public async Task<AiFrameworkOperationResult> LinkCodexSkillsAsync(
        string projectRoot,
        AiFrameworkConfig config,
        CancellationToken cancellationToken = default)
    {
        EnsureGeneratedPathsIgnored(projectRoot, config);
        RequireInstalledCore(projectRoot, config);
        WriteDataDirectoryEnv(PathSafety.ResolveInside(projectRoot, config.CorePath), config.DataPath);

        var output = await RunRequiredAsync(
            "bash",
            [Path.Combine(config.CorePath, "init.sh"), "--link-codex-skills"],
            projectRoot,
            cancellationToken);
        return new AiFrameworkOperationResult(config.Id, true, "Linked CCGS workflows into local Codex skills.", output);
    }

    private static void RequireInstalledCore(string projectRoot, AiFrameworkConfig config)
    {
        var initPath = Path.Combine(PathSafety.ResolveInside(projectRoot, config.CorePath), "init.sh");
        if (!File.Exists(initPath))
        {
            throw new FileNotFoundException($"AI core is not installed or is missing init.sh: {config.CorePath}/init.sh");
        }
    }

    private async Task<string> RunRequiredAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var result = await _processRunner.RunAsync(fileName, arguments, workingDirectory, cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"{fileName} failed with exit code {result.ExitCode}: {result.CombinedOutput}");
        }

        return result.CombinedOutput;
    }

    private static void ReplaceDirectory(string sourceDirectory, string targetDirectory, string projectRoot)
    {
        var cacheRoot = Path.Combine(projectRoot, ".godot", "gfg_cache", "ai");
        var stagingPath = Path.Combine(cacheRoot, $"stage-{Guid.NewGuid():N}");
        var backupPath = $"{targetDirectory}.gfg_ai_backup_{Guid.NewGuid():N}";
        var targetMoved = false;

        try
        {
            CopyDirectory(sourceDirectory, stagingPath);
            Directory.CreateDirectory(Path.GetDirectoryName(targetDirectory)!);

            if (Directory.Exists(targetDirectory))
            {
                Directory.Move(targetDirectory, backupPath);
                targetMoved = true;
            }

            Directory.Move(stagingPath, targetDirectory);

            if (targetMoved && Directory.Exists(backupPath))
            {
                Directory.Delete(backupPath, recursive: true);
            }
        }
        catch
        {
            if (Directory.Exists(stagingPath))
            {
                Directory.Delete(stagingPath, recursive: true);
            }

            if (Directory.Exists(targetDirectory))
            {
                Directory.Delete(targetDirectory, recursive: true);
            }

            if (targetMoved && Directory.Exists(backupPath))
            {
                Directory.Move(backupPath, targetDirectory);
            }

            throw;
        }
    }

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        Directory.CreateDirectory(destinationDirectory);

        foreach (var sourceFile in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, sourceFile);
            if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains(".git"))
            {
                continue;
            }

            var destinationFile = Path.Combine(destinationDirectory, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
            File.Copy(sourceFile, destinationFile, overwrite: true);
        }
    }

    private static void WriteDataDirectoryEnv(string coreDirectory, string dataPath)
    {
        var envPath = Path.Combine(coreDirectory, "ccgs.env");
        var lines = File.Exists(envPath)
            ? File.ReadAllLines(envPath).ToList()
            : [];
        var replaced = false;

        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].StartsWith("DATA_DIR=", StringComparison.Ordinal))
            {
                lines[index] = $"DATA_DIR=\"{dataPath}\"";
                replaced = true;
            }
        }

        if (!replaced)
        {
            lines.Add($"DATA_DIR=\"{dataPath}\"");
        }

        File.WriteAllLines(envPath, lines);
    }

    private IEnumerable<string> GetMissingIgnorePatterns(string projectRoot, AiFrameworkConfig config)
    {
        var ignorePath = Path.Combine(projectRoot, ".gitignore");
        var existing = File.Exists(ignorePath)
            ? new HashSet<string>(
                File.ReadAllLines(ignorePath)
                    .Select(line => NormalizeIgnorePattern(line))
                    .Where(line => line.Length > 0 && !line.StartsWith('#')),
                StringComparer.Ordinal)
            : [];

        return NormalizeGeneratedPaths(config).Where(pattern => !existing.Contains(NormalizeIgnorePattern(pattern)));
    }

    private static IEnumerable<string> NormalizeGeneratedPaths(AiFrameworkConfig config)
    {
        return config.GeneratedPaths
            .Select(path => path.Replace('\\', '/').Trim())
            .Where(path => path.Length > 0)
            .Distinct(StringComparer.Ordinal);
    }

    private static string NormalizeIgnorePattern(string pattern)
    {
        var normalized = pattern.Replace('\\', '/').Trim();
        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized[2..];
        }

        while (normalized.StartsWith("/", StringComparison.Ordinal))
        {
            normalized = normalized[1..];
        }

        return normalized;
    }

    private static void Require(string value, string sourceName, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"AI config {sourceName} is missing {field}.");
        }
    }
}
