using System.IO.Compression;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

var tests = new List<(string Name, Action Test)>
{
    ("Repository manifests load", RepositoryManifestsLoad),
    ("Manifest validation rejects missing id", ManifestRejectsMissingId),
    ("Manifest validation rejects moving source", ManifestRejectsMovingSource),
    ("Manifest validation rejects external tool in scanned resources", ManifestRejectsExternalToolInScannedResources),
    ("Path safety rejects sibling prefix escape", PathSafetyRejectsSiblingPrefixEscape),
    ("Archive extraction rejects traversal", ArchiveRejectsTraversal),
    ("Archive extraction supports subdir", ArchiveExtractsSubdir),
    ("Installer writes stable lock file", InstallerWritesLockFile),
    ("Installer preserves existing target on validation failure", InstallerPreservesExistingTargetOnValidationFailure),
    ("Installer rolls back target when lock write fails", InstallerRollsBackTargetWhenLockWriteFails)
};

var failures = 0;
foreach (var (name, test) in tests)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL {name}: {ex.Message}");
    }
}

if (failures > 0)
{
    Environment.Exit(1);
}

static void RepositoryManifestsLoad()
{
    var root = FindRepositoryRoot();
    var manifest = new ManifestService().LoadCombined(
        Path.Combine(root, "framework.addons.json"),
        Path.Combine(root, "platform_sdks.json"));

    AssertTrue(manifest.Addons.Any(addon => addon.Category == "core"), "Core addons should be present.");
    AssertTrue(manifest.Addons.Any(addon => addon.Category == "platform_optional"), "Platform SDK entries should be present.");
}

static void ManifestRejectsMissingId()
{
    var service = new ManifestService();
    var manifest = new AddonManifest
    {
        Addons =
        [
            new AddonEntry
            {
                Name = "Broken",
                Category = "core",
                Version = "1",
                TargetPath = "addons/broken"
            }
        ]
    };

    AssertThrows<InvalidDataException>(() => service.Validate(manifest, "test"));
}

static void ManifestRejectsMovingSource()
{
    var service = new ManifestService();
    var manifest = new AddonManifest
    {
        Addons =
        [
            new AddonEntry
            {
                Id = "moving",
                Name = "Moving",
                Category = "core",
                Version = "main",
                SourceKind = "zip",
                SourceUrl = "https://github.com/example/example/archive/refs/heads/main.zip",
                TargetPath = "addons/moving"
            }
        ]
    };

    AssertThrows<InvalidDataException>(() => service.Validate(manifest, "test"));
}

static void ManifestRejectsExternalToolInScannedResources()
{
    var service = new ManifestService();
    var manifest = new AddonManifest
    {
        Addons =
        [
            new AddonEntry
            {
                Id = "tool",
                Name = "Tool",
                Category = "core",
                Version = "1.0.0",
                Kind = "external_tool",
                SourceKind = "zip",
                SourceUrl = "https://example.com/tool.zip",
                TargetPath = "tools/tool"
            }
        ]
    };

    AssertThrows<InvalidDataException>(() => service.Validate(manifest, "test"));
}

static void PathSafetyRejectsSiblingPrefixEscape()
{
    using var temp = new TempProject();
    var sibling = ".." + Path.DirectorySeparatorChar + Path.GetFileName(temp.Root) + "_evil" + Path.DirectorySeparatorChar + "addon";
    AssertThrows<InvalidDataException>(() => PathSafety.ResolveInside(temp.Root, sibling));
}

static string FindRepositoryRoot()
{
    var current = Directory.GetCurrentDirectory();
    while (!string.IsNullOrWhiteSpace(current))
    {
        if (File.Exists(Path.Combine(current, "project.godot")))
        {
            return current;
        }

        current = Directory.GetParent(current)?.FullName ?? "";
    }

    throw new DirectoryNotFoundException("Could not find project.godot.");
}

static void ArchiveRejectsTraversal()
{
    using var temp = new TempProject();
    var archivePath = Path.Combine(temp.Root, "bad.zip");
    using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
    {
        var entry = archive.CreateEntry("root/../escape.txt");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("bad");
    }

    var service = new ArchiveService();
    AssertThrows<InvalidDataException>(() => service.ExtractZip(archivePath, Path.Combine(temp.Root, "out")));
}

static void ArchiveExtractsSubdir()
{
    using var temp = new TempProject();
    var archivePath = Path.Combine(temp.Root, "addon.zip");
    using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
    {
        var entry = archive.CreateEntry("repo-main/addons/example/plugin.cfg");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("[plugin]");
    }

    var service = new ArchiveService();
    var output = Path.Combine(temp.Root, "out");
    var count = service.ExtractZip(archivePath, output, "addons/example");
    AssertEqual(1, count);
    AssertTrue(File.Exists(Path.Combine(output, "plugin.cfg")), "plugin.cfg should be extracted from selected subdir.");
}

static void InstallerWritesLockFile()
{
    using var temp = new TempProject();
    var archivePath = Path.Combine(temp.Root, "addon.zip");
    using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
    {
        var entry = archive.CreateEntry("repo-main/addons/example/plugin.cfg");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("[plugin]");
    }

    var addon = new AddonEntry
    {
        Id = "example",
        Name = "Example",
        Category = "core",
        Version = "1.0.0",
        Kind = "godot_addon",
        SourceKind = "zip",
        SourceUrl = new Uri(archivePath).AbsoluteUri,
        TargetPath = "addons/example",
        ArchiveSubdir = "addons/example",
        EnablePlugin = true,
        PluginName = "example"
    };

    var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
    var lockFile = new LockFile();
    var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());
    installer.InstallAsync(temp.Root, addon, lockFile, lockPath).GetAwaiter().GetResult();

    AssertTrue(File.Exists(Path.Combine(temp.Root, "addons", "example", "plugin.cfg")), "Installed plugin.cfg should exist.");
    var lockText = File.ReadAllText(lockPath);
    AssertTrue(lockText.Contains("\"id\": \"example\"", StringComparison.Ordinal), "Lock file should include addon id.");
    AssertTrue(!lockText.Contains("installed_at", StringComparison.OrdinalIgnoreCase), "Lock file should avoid timestamps.");
}

static void InstallerPreservesExistingTargetOnValidationFailure()
{
    using var temp = new TempProject();
    var target = Path.Combine(temp.Root, "addons", "example");
    Directory.CreateDirectory(target);
    File.WriteAllText(Path.Combine(target, "plugin.cfg"), "old");

    var archivePath = Path.Combine(temp.Root, "broken-addon.zip");
    using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
    {
        var entry = archive.CreateEntry("repo-main/addons/example/readme.txt");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("missing plugin cfg");
    }

    var addon = new AddonEntry
    {
        Id = "example",
        Name = "Example",
        Category = "core",
        Version = "1.0.0",
        Kind = "godot_addon",
        SourceKind = "zip",
        SourceUrl = new Uri(archivePath).AbsoluteUri,
        TargetPath = "addons/example",
        ArchiveSubdir = "addons/example",
        EnablePlugin = true,
        PluginName = "example"
    };

    var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
    var lockFile = new LockFile();
    var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());
    AssertThrows<InvalidDataException>(() => installer.InstallAsync(temp.Root, addon, lockFile, lockPath).GetAwaiter().GetResult());

    AssertEqual("old", File.ReadAllText(Path.Combine(target, "plugin.cfg")));
    AssertTrue(!File.Exists(lockPath), "Lock file should not be written for failed install.");
}

static void InstallerRollsBackTargetWhenLockWriteFails()
{
    using var temp = new TempProject();
    var target = Path.Combine(temp.Root, "addons", "example");
    Directory.CreateDirectory(target);
    File.WriteAllText(Path.Combine(target, "plugin.cfg"), "old");

    var archivePath = Path.Combine(temp.Root, "addon.zip");
    using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
    {
        var entry = archive.CreateEntry("repo-main/addons/example/plugin.cfg");
        using var writer = new StreamWriter(entry.Open());
        writer.Write("new");
    }

    var addon = new AddonEntry
    {
        Id = "example",
        Name = "Example",
        Category = "core",
        Version = "1.0.0",
        Kind = "godot_addon",
        SourceKind = "zip",
        SourceUrl = new Uri(archivePath).AbsoluteUri,
        TargetPath = "addons/example",
        ArchiveSubdir = "addons/example",
        EnablePlugin = true,
        PluginName = "example"
    };

    var lockFile = new LockFile();
    var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());
    AssertThrows<UnauthorizedAccessException>(() => installer.InstallAsync(temp.Root, addon, lockFile, temp.Root).GetAwaiter().GetResult());

    AssertEqual("old", File.ReadAllText(Path.Combine(target, "plugin.cfg")));
}

static void AssertThrows<T>(Action action) where T : Exception
{
    try
    {
        action();
    }
    catch (T)
    {
        return;
    }

    throw new Exception($"Expected exception {typeof(T).Name}.");
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new Exception($"Expected {expected}, got {actual}.");
    }
}

static void AssertTrue(bool condition, string message)
{
    if (!condition)
    {
        throw new Exception(message);
    }
}

internal sealed class TempProject : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "gfg-tests", Guid.NewGuid().ToString("N"));

    public TempProject()
    {
        Directory.CreateDirectory(Root);
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
