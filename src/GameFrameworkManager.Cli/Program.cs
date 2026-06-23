using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: GameFrameworkManager.Cli <projectRoot> <install-addon|install-category> <id-or-category>");
    return 2;
}

var projectRoot = Path.GetFullPath(args[0]);
var command = args[1];
var value = args[2];

try
{
    var manifestService = new ManifestService();
    var lockFileService = new LockFileService();
    var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), lockFileService);

    var manifest = manifestService.LoadCombined(
        Path.Combine(projectRoot, "framework.addons.json"),
        Path.Combine(projectRoot, "platform_sdks.json"));
    var lockPath = Path.Combine(projectRoot, "framework.addons.lock.json");
    var lockFile = lockFileService.Load(lockPath);

    var entries = ResolveEntries(manifest, command, value);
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
