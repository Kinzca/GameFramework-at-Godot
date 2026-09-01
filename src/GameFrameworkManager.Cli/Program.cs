using System.Diagnostics;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: GameFrameworkManager.Cli <projectRoot> <command> [value|options]");
    return 2;
}

var projectRoot = Path.GetFullPath(args[0]);
var command = args[1];
var value = args.Length >= 3 ? args[2] : "";

try
{
    if (command.StartsWith("ai-", StringComparison.OrdinalIgnoreCase))
    {
        return await RunAiCommandAsync(projectRoot, command, value);
    }

    if (command.StartsWith("core-", StringComparison.OrdinalIgnoreCase))
    {
        return RunCoreCommand(projectRoot, command, args.Skip(2).ToArray());
    }

    if (command.StartsWith("gf-build-", StringComparison.OrdinalIgnoreCase))
    {
        return RunBuildCommand(projectRoot, command, args.Skip(2).ToArray());
    }

    if (args.Length < 3)
    {
        Console.Error.WriteLine("Usage: GameFrameworkManager.Cli <projectRoot> <install-addon|install-category|uninstall-addon|core-ensure-autoload|core-validate-autoload|core-validate|gf-build-help|gf-build-*> [id-or-category|options]");
        return 2;
    }

    var manifestService = new ManifestService();
    var lockFileService = new LockFileService();
    var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), lockFileService);

    var manifest = manifestService.LoadCombined(
        Path.Combine(projectRoot, "framework.addons.json"),
        Path.Combine(projectRoot, "platform_sdks.json"));
    var lockPath = Path.Combine(projectRoot, "framework.addons.lock.json");
    var lockFile = lockFileService.Load(lockPath);

    if (command.Equals("uninstall-addon", StringComparison.OrdinalIgnoreCase))
    {
        var addon = manifest.Addons.FirstOrDefault(entry => entry.Id.Equals(value, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"Addon '{value}' was not found.");
        var result = installer.Uninstall(projectRoot, addon, lockFile, lockPath);
        Console.WriteLine(result.Message);
        return 0;
    }

    var entries = AddonDependencyResolver.ResolveInstallOrder(manifest, ResolveEntries(manifest, command, value));
    if (entries.Count == 0)
    {
        Console.Error.WriteLine($"No installable entries found for {command} '{value}'.");
        return 3;
    }

    var installedCount = 0;
    foreach (var addon in entries)
    {
        Console.WriteLine($"Installing {addon.Name} [{addon.Version}] -> {addon.TargetPath}");
        var result = await installer.InstallAsync(projectRoot, addon, lockFile, lockPath);
        Console.WriteLine(result.Message);
        if (result.Installed)
        {
            installedCount++;
        }
    }

    Console.WriteLine($"Install complete. Installed {installedCount} entr{(installedCount == 1 ? "y" : "ies")}.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static List<AddonEntry> ResolveEntries(AddonManifest manifest, string command, string value)
{
    if (command.Equals("install-addon", StringComparison.OrdinalIgnoreCase))
    {
        var addon = manifest.Addons.FirstOrDefault(entry =>
            entry.Id.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (addon is null)
        {
            throw new InvalidDataException($"Addon '{value}' was not found.");
        }

        if (!addon.IsInstallable)
        {
            throw new InvalidDataException($"{addon.Name} is a manual setup entry. Add a pinned zip source before one-click install.");
        }

        return [addon];
    }

    if (command.Equals("install-category", StringComparison.OrdinalIgnoreCase))
    {
        return manifest.Addons
            .Where(entry => entry.Category.Equals(value, StringComparison.OrdinalIgnoreCase) && entry.IsInstallable)
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    throw new InvalidDataException($"Unknown command '{command}'.");
}

static async Task<int> RunAiCommandAsync(string projectRoot, string command, string value)
{
    var service = new AiFrameworkService(new SystemProcessRunner());
    var config = service.LoadConfig(projectRoot);

    switch (command.ToLowerInvariant())
    {
        case "ai-status":
            PrintAiStatus(service.GetStatus(projectRoot, config), config);
            return 0;

        case "ai-validate":
            foreach (var message in service.ValidateProject(projectRoot, config))
            {
                Console.WriteLine($"{message.Severity}: {message.Id} - {message.Message}");
            }
            return 0;

        case "ai-ensure-ignore":
            service.EnsureGeneratedPathsIgnored(projectRoot, config);
            Console.WriteLine("AI generated paths are ignored.");
            return 0;

        case "ai-install-core":
            PrintResult(await service.InstallCoreAsync(projectRoot, config));
            return 0;

        case "ai-verify-data":
            PrintResult(await service.VerifyDataAsync(projectRoot, config));
            return 0;

        case "ai-gen-entry":
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidDataException("ai-gen-entry requires claude, gemini, cursor, codex, or all.");
            }

            PrintResult(await service.GenerateEntryAsync(projectRoot, config, value));
            return 0;

        case "ai-link-codex-skills":
            PrintResult(await service.LinkCodexSkillsAsync(projectRoot, config));
            return 0;

        default:
            throw new InvalidDataException($"Unknown AI command '{command}'.");
    }
}

static int RunCoreCommand(string projectRoot, string command, string[] commandArgs)
{
    switch (command.ToLowerInvariant())
    {
        case "core-ensure-autoload":
            var service = new CoreAutoloadService();
            var preflightMessages = service.ValidateAutoloadScript(projectRoot);
            if (preflightMessages.Count > 0)
            {
                PrintValidationMessages(preflightMessages);
                return HasError(preflightMessages) ? 1 : 0;
            }

            var changed = service.EnsureProjectAutoload(projectRoot);
            Console.WriteLine(changed
                ? $"Core Autoload ensured: {CoreAutoloadService.AutoloadName} -> {CoreAutoloadService.AutoloadPath}"
                : $"Core Autoload already valid: {CoreAutoloadService.AutoloadName} -> {CoreAutoloadService.AutoloadPath}");
            return PrintCoreAutoloadValidation(service, projectRoot);

        case "core-validate-autoload":
            return PrintCoreAutoloadValidation(new CoreAutoloadService(), projectRoot);

        case "core-validate":
            return PrintCoreValidation(projectRoot, ResolveCoreGodotBin(commandArgs));

        default:
            throw new InvalidDataException($"Unknown Core command '{command}'.");
    }
}

/// <summary>解析 Core Validation 的 Godot 路径，并兼容两种常用环境变量名。</summary>
static string ResolveCoreGodotBin(string[] commandArgs)
{
    if (commandArgs.Length == 0)
    {
        return Environment.GetEnvironmentVariable("GODOT_BIN") ??
               Environment.GetEnvironmentVariable("GODOT4") ??
               string.Empty;
    }

    if (commandArgs.Length != 2 ||
        !commandArgs[0].Equals("--godot-bin", StringComparison.OrdinalIgnoreCase) ||
        string.IsNullOrWhiteSpace(commandArgs[1]))
    {
        throw new InvalidDataException("Core Validation accepts only '--godot-bin <executable path>'.");
    }

    return commandArgs[1];
}

static int RunBuildCommand(string projectRoot, string command, string[] commandArgs)
{
    BuildCliCommandRequest request;
    try
    {
        request = CreateBuildRequest(projectRoot, command, commandArgs);
    }
    catch (InvalidDataException ex)
    {
        Console.Error.WriteLine(ex.Message);
        return BuildCliCommandService.ExitInvalid;
    }

    var result = new BuildCliCommandService().Execute(request);
    foreach (var line in result.OutputLines)
    {
        Console.WriteLine(line);
    }

    return result.ExitCode;
}

static BuildCliCommandRequest CreateBuildRequest(string projectRoot, string command, string[] commandArgs)
{
    if (commandArgs.Any(arg => arg.Equals("--help", StringComparison.OrdinalIgnoreCase)))
    {
        command = "gf-build-help";
    }

    var approvedPlatformSdkPackages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var signingContext = new Dictionary<string, string>(StringComparer.Ordinal);
    var diagnosticContext = new Dictionary<string, string>(StringComparer.Ordinal);
    var profilePath = string.Empty;
    var evidencePath = "ccgs-data/production/qa/evidence/gf-build-cli-commands.md";
    var buildInfoOutputPath = BuildInfoGenerationOptions.DefaultOutputPath;
    var resourceManifestOutputPath = ResourceManifestGenerationOptions.DefaultOutputPath;
    var exportPresetsPath = "export_presets.cfg";
    var exportPresetName = string.Empty;
    var exportMatrixPath = string.Empty;
    var frameworkVersion = "0.1.0-dev";
    var configBuildId = "local-config-placeholder";
    string? buildId = null;
    var dryRun = !command.Equals("gf-build-export", StringComparison.OrdinalIgnoreCase);
    var exportedArtifactPath = string.Empty;
    var allowReleaseAuthoritative = false;
    var godotBin = Environment.GetEnvironmentVariable("GODOT_BIN") ?? string.Empty;

    for (var index = 0; index < commandArgs.Length; index++)
    {
        var arg = commandArgs[index];
        switch (arg)
        {
            case "--help":
                break;
            case "--profile":
                profilePath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--evidence":
                evidencePath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--build-info-output":
                buildInfoOutputPath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--resource-manifest-output":
                resourceManifestOutputPath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--export-presets":
                exportPresetsPath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--preset":
                exportPresetName = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--matrix":
                exportMatrixPath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--framework-version":
                frameworkVersion = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--config-build-id":
                configBuildId = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--build-id":
                buildId = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--allow-release-authoritative":
                allowReleaseAuthoritative = true;
                break;
            case "--dry-run":
                dryRun = true;
                break;
            case "--export-artifact":
            case "--artifact":
                dryRun = false;
                exportedArtifactPath = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--godot-bin":
                godotBin = RequireBuildOptionValue(commandArgs, ref index, arg);
                break;
            case "--approved-platform-sdk":
                approvedPlatformSdkPackages.Add(RequireBuildOptionValue(commandArgs, ref index, arg));
                break;
            case "--signing-context":
                AddBuildKeyValue(signingContext, RequireBuildOptionValue(commandArgs, ref index, arg), arg);
                break;
            case "--diagnostic-context":
                AddBuildKeyValue(diagnosticContext, RequireBuildOptionValue(commandArgs, ref index, arg), arg);
                break;
            default:
                throw new InvalidDataException($"Unknown GF-BUILD option '{arg}'. Run gf-build-help for supported options.");
        }
    }

    return new BuildCliCommandRequest
    {
        CommandName = command,
        RepositoryRoot = projectRoot,
        ProfilePath = profilePath,
        EvidencePath = evidencePath,
        BuildInfoOutputPath = buildInfoOutputPath,
        ResourceManifestOutputPath = resourceManifestOutputPath,
        ExportPresetsPath = exportPresetsPath,
        ExportPresetName = exportPresetName,
        ExportMatrixPath = exportMatrixPath,
        FrameworkVersion = frameworkVersion,
        ConfigBuildId = configBuildId,
        BuildId = buildId,
        AllowReleaseAuthoritative = allowReleaseAuthoritative,
        DryRun = dryRun,
        ExportedArtifactPath = exportedArtifactPath,
        Godot = ProbeGodotAvailability(godotBin),
        DotNet = ProbeDotNetAvailability(),
        ApprovedPlatformSdkPackages = approvedPlatformSdkPackages,
        SigningContext = signingContext,
        DiagnosticContext = diagnosticContext,
        ArgumentLabels = commandArgs.Select(BuildProfileValidator.SanitizeDiagnosticValue).ToArray()
    };
}

static BuildToolAvailability ProbeDotNetAvailability()
{
    try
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
        process.StartInfo.ArgumentList.Add("--version");
        if (!process.Start())
        {
            return BuildToolAvailability.Missing(
                "dotnet",
                "8.0",
                ".NET version probe could not be started.",
                "dotnet");
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(5000))
        {
            process.Kill(entireProcessTree: true);
            return BuildToolAvailability.Missing(
                "dotnet",
                "8.0",
                ".NET version probe timed out.",
                "dotnet");
        }

        process.WaitForExit();
        var actualVersion = (stdoutTask.GetAwaiter().GetResult() + " " + stderrTask.GetAwaiter().GetResult()).Trim();
        if (process.ExitCode != 0)
        {
            return BuildToolAvailability.Missing(
                "dotnet",
                "8.0",
                ".NET version probe exited with a non-zero code.",
                "dotnet");
        }

        return actualVersion.StartsWith("8.", StringComparison.Ordinal)
            ? BuildToolAvailability.Available("dotnet", "8.0", actualVersion, "dotnet")
            : BuildToolAvailability.VersionMismatch(
                "dotnet",
                "8.0",
                actualVersion,
                ".NET SDK version does not match the pinned 8.0 baseline.",
                "dotnet");
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return BuildToolAvailability.Missing(
            "dotnet",
            "8.0",
            ".NET version probe failed: " + ex.GetType().Name,
            "dotnet");
    }
}

static BuildToolAvailability ProbeGodotAvailability(string executablePath)
{
    if (string.IsNullOrWhiteSpace(executablePath))
    {
        return BuildToolAvailability.NotRun(
            "godot",
            "4.7",
            "Godot executable probe was not run.");
    }

    var trimmed = executablePath.Trim();
    if (!IsShellCommandName(trimmed) && !File.Exists(trimmed))
    {
        return BuildToolAvailability.Missing(
            "godot",
            "4.7",
            "Configured Godot executable was not found.",
            trimmed);
    }

    try
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = trimmed,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("--version");
        if (!process.Start())
        {
            return BuildToolAvailability.Missing(
                "godot",
                "4.7",
                "Configured Godot executable could not be started.",
                trimmed);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(5000))
        {
            process.Kill(entireProcessTree: true);
            return BuildToolAvailability.Missing(
                "godot",
                "4.7",
                "Godot version probe timed out.",
                trimmed);
        }

        process.WaitForExit();
        var actualVersion = (stdoutTask.GetAwaiter().GetResult() + " " + stderrTask.GetAwaiter().GetResult()).Trim();
        if (process.ExitCode != 0)
        {
            return BuildToolAvailability.Missing(
                "godot",
                "4.7",
                "Godot version probe exited with a non-zero code.",
                trimmed);
        }

        if (!actualVersion.Contains("4.7", StringComparison.Ordinal))
        {
            return BuildToolAvailability.VersionMismatch(
                "godot",
                "4.7",
                actualVersion,
                "Godot executable version does not match the pinned 4.7 baseline.",
                trimmed);
        }

        return actualVersion.Contains(".mono", StringComparison.OrdinalIgnoreCase)
            ? BuildToolAvailability.Available("godot", "4.7 .NET", actualVersion, trimmed)
            : BuildToolAvailability.VersionMismatch(
                "godot",
                "4.7 .NET",
                actualVersion,
                "The selected Godot executable is the Standard build; this C# project requires the .NET build.",
                trimmed);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return BuildToolAvailability.Missing(
            "godot",
            "4.7",
            "Godot version probe failed: " + ex.GetType().Name,
            trimmed);
    }
}

static bool IsShellCommandName(string value)
{
    return !Path.IsPathRooted(value) &&
           !value.Contains('/', StringComparison.Ordinal) &&
           !value.Contains('\\', StringComparison.Ordinal);
}

static string RequireBuildOptionValue(string[] args, ref int index, string optionName)
{
    if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
    {
        throw new InvalidDataException($"GF-BUILD option '{optionName}' requires a value.");
    }

    index++;
    return args[index];
}

static void AddBuildKeyValue(Dictionary<string, string> target, string value, string optionName)
{
    var separator = value.IndexOf('=', StringComparison.Ordinal);
    if (separator <= 0 || separator == value.Length - 1)
    {
        throw new InvalidDataException($"GF-BUILD option '{optionName}' requires key=value.");
    }

    target[value[..separator]] = value[(separator + 1)..];
}

static int PrintCoreValidation(string projectRoot, string godotBin)
{
    var manifestService = new ManifestService();
    var lockFileService = new LockFileService();
    var godotAvailability = string.IsNullOrWhiteSpace(godotBin)
        ? null
        : ProbeGodotAvailability(godotBin);
    var report = new CoreValidationService().ValidateProject(
        projectRoot,
        manifestService.LoadCombined(
            Path.Combine(projectRoot, "framework.addons.json"),
            Path.Combine(projectRoot, "platform_sdks.json")),
        lockFileService.Load(Path.Combine(projectRoot, "framework.addons.lock.json")),
        godotAvailability: godotAvailability);

    foreach (var line in CoreValidationCliOutput.Format(report))
    {
        Console.WriteLine(line);
    }

    return CoreValidationCliOutput.GetExitCode(report);
}

static int PrintCoreAutoloadValidation(CoreAutoloadService service, string projectRoot)
{
    var messages = service.ValidateProject(projectRoot);
    PrintValidationMessages(messages);

    if (messages.Count == 0)
    {
        Console.WriteLine($"Info: gf.boot.autoload_valid - GF-BOOT: {CoreAutoloadService.AutoloadName} is enabled at {CoreAutoloadService.AutoloadPath}.");
        return 0;
    }

    return HasError(messages) ? 1 : 0;
}

static void PrintValidationMessages(IEnumerable<ValidationMessage> messages)
{
    foreach (var message in messages)
    {
        Console.WriteLine($"{message.Severity}: {message.Id} - {message.Message}");
    }
}

static bool HasError(IEnumerable<ValidationMessage> messages)
{
    return messages.Any(message => message.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase));
}

static void PrintAiStatus(AiFrameworkStatus status, AiFrameworkConfig config)
{
    Console.WriteLine($"{config.Name} ({config.Id})");
    Console.WriteLine($"Repository: {config.RepositoryUrl}");
    Console.WriteLine($"Reference: {config.Reference}");
    Console.WriteLine($"Data path: {config.DataPath}");
    Console.WriteLine($"Upstream: {(status.UpstreamExists ? "present" : "missing")}");
    Console.WriteLine($"Core: {(status.CoreExists ? "present" : "missing")}");
    Console.WriteLine($"init.sh: {(status.InitScriptExists ? "present" : "missing")}");
    Console.WriteLine($"Data: {(status.DataExists ? "present" : "missing")}");
    Console.WriteLine($"Codex entry: {(status.CodexEntryExists ? "present" : "missing")}");
    Console.WriteLine($"Ignore rules: {(status.IgnoreRulesComplete ? "complete" : "missing " + string.Join(", ", status.MissingIgnorePatterns))}");
}

static void PrintResult(AiFrameworkOperationResult result)
{
    Console.WriteLine(result.Message);
    if (!string.IsNullOrWhiteSpace(result.Output))
    {
        Console.WriteLine(result.Output);
    }
}
