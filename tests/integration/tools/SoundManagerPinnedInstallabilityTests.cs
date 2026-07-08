using System.IO.Compression;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class SoundManagerPinnedInstallabilityTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-sound-manager-installability.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/story-002-soundmanager-pinned-manifest-and-installability.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-project-default-middleware-pinned-sources-panel-installability/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string SoundManagerCommit = "fd96cad9d7939044fe59b00b8f8a1e7e758e7876";

    public static void ManifestPinsSoundManagerToCommitZipWithInstallableFields()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var addon = FindSoundManager(manifest);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.Equal("project_default", addon.Category);
        TestAssert.Equal("audio_middleware", addon.Kind);
        TestAssert.Equal("zip", addon.SourceKind);
        TestAssert.Equal(SoundManagerCommit, addon.Version);
        TestAssert.Equal($"https://github.com/nathanhoad/godot_sound_manager/archive/{SoundManagerCommit}.zip", addon.SourceUrl);
        TestAssert.Equal("https://github.com/nathanhoad/godot_sound_manager", addon.DocumentationUrl);
        TestAssert.Equal("addons/sound_manager", addon.TargetPath);
        TestAssert.Equal("addons/sound_manager", addon.ArchiveSubdir);
        TestAssert.True(addon.EnablePlugin, "SoundManager should declare editor plugin enablement intent.");
        TestAssert.Equal("sound_manager", addon.PluginName);
        TestAssert.True(addon.IsInstallable, "Pinned SoundManager zip entry should be installable by manifest rules.");

        RejectMovingSource(addon.SourceUrl, addon.Version);
        RequireContains(evidence, "| Manifest source kind | `zip` |", "Evidence should record zip source kind.");
        RequireContains(evidence, "| Pinned commit | `" + SoundManagerCommit + "` |", "Evidence should record pinned commit.");
        RequireContains(evidence, "| Manifest installability | `PINNED_INSTALLABLE_CANDIDATE` |", "Evidence should record installable candidate state.");
    }

    public static void LockFileDoesNotClaimSoundManagerInstalledBeforeInstall()
    {
        var root = TestRepository.FindRepositoryRoot();
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "sound_manager"), "framework.addons.lock.json should not claim SoundManager installed before actual install.");
        RequireContains(evidence, "| `framework.addons.lock.json` sound_manager entry | ABSENT |", "Evidence should record absent lock entry.");
        RequireContains(evidence, "Manifest pinning is not install evidence.", "Evidence should distinguish manifest pinning from installation.");
        RejectContains(ReadRepositoryFile(LockRelativePath), "\"id\": \"sound_manager\"", "Lock file must not contain sound_manager until installer succeeds.");
    }

    public static void LocalZipFixtureInstallValidatesArchiveSubdirAndPluginCfg()
    {
        using var temp = new TempProject();
        var archivePath = Path.Combine(temp.Root, "sound-manager.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "repo-" + SoundManagerCommit + "/addons/sound_manager/plugin.cfg", "[plugin]\nname=\"SoundManager\"\nversion=\"2.6.2\"\nscript=\"plugin.gd\"\n");
            WriteEntry(archive, "repo-" + SoundManagerCommit + "/addons/sound_manager/plugin.gd", "extends EditorPlugin\n");
        }

        var addon = CreateFixtureAddon(new Uri(archivePath).AbsoluteUri);
        var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
        var lockFile = new LockFile();
        var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());

        installer.InstallAsync(temp.Root, addon, lockFile, lockPath).GetAwaiter().GetResult();

        TestAssert.True(File.Exists(Path.Combine(temp.Root, "addons", "sound_manager", "plugin.cfg")), "Installer should extract plugin.cfg to final addon root.");
        TestAssert.True(File.Exists(Path.Combine(temp.Root, "addons", "sound_manager", "plugin.gd")), "Installer should extract plugin.gd to final addon root.");
        var installedLock = new LockFileService().Load(lockPath);
        TestAssert.True(new LockFileService().IsInstalled(installedLock, "sound_manager"), "Successful install should write SoundManager lock entry.");
    }

    public static void BrokenPayloadDoesNotWriteLockAndPreservesExistingTarget()
    {
        using var temp = new TempProject();
        var target = Path.Combine(temp.Root, "addons", "sound_manager");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "plugin.cfg"), "old");

        var archivePath = Path.Combine(temp.Root, "broken-sound-manager.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "repo-" + SoundManagerCommit + "/addons/sound_manager/readme.txt", "missing plugin cfg");
        }

        var addon = CreateFixtureAddon(new Uri(archivePath).AbsoluteUri);
        var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
        var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());

        TestAssert.Throws<InvalidDataException>(() => installer.InstallAsync(temp.Root, addon, new LockFile(), lockPath).GetAwaiter().GetResult());
        TestAssert.Equal("old", File.ReadAllText(Path.Combine(target, "plugin.cfg")));
        TestAssert.True(!File.Exists(lockPath), "Failed payload validation should not write lock file.");

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "| Missing `plugin.cfg` | `PAYLOAD_PLUGIN_CFG_MISSING` |", "Evidence should name plugin.cfg failure state.");
        RequireContains(evidence, "| Target path conflict | `TARGET_CONFLICT` |", "Evidence should name target conflict state.");
    }

    public static void EvidenceDocumentsDiagnosticsAndCoreBoundary()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_FIX_02_SOUNDMANAGER_PINNED_INSTALLABILITY_READY`", "Evidence should record implementation result.");
        RequireContains(evidence, "| Network unavailable | `DOWNLOAD_UNAVAILABLE` |", "Evidence should document network failure recovery.");
        RequireContains(evidence, "| Download failure | `DOWNLOAD_FAILED` |", "Evidence should document download failure recovery.");
        RequireContains(evidence, "| Archive subdir mismatch | `PAYLOAD_SUBDIR_MISMATCH` |", "Evidence should document payload mismatch recovery.");
        RequireContains(evidence, "| Runtime SoundManager API access | NOT RUN |", "Evidence should not claim runtime API access.");
        RequireContains(evidence, "| `project.godot` plugin enablement | NOT MUTATED |", "Evidence should not claim editor enablement.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep SoundManager non-Core-blocking.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_SOUNDMANAGER_PINNED_INSTALLABILITY_READY`", "Story should record implementation result.");
        var root = TestRepository.FindRepositoryRoot();
        var audioContractPath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime", "IAudioService.cs");
        if (File.Exists(audioContractPath))
        {
            RejectContains(
                File.ReadAllText(audioContractPath),
                "SoundManager",
                "Formal audio service contract must stay independent from SoundManager after GF-AUDIO Story 001.");
        }

        RejectContains(evidence + "\n" + story, "| Audio playback | PASS |", "Story 002 should not claim audio playback runtime success.");
        RejectContains(evidence + "\n" + story, "| Runtime SoundManager API access | PASS |", "Story 002 should not claim SoundManager runtime API success.");
    }

    public static void CoreRuntimeDoesNotReferenceSoundManagerAndStoryIsActive()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        TestAssert.True(Directory.Exists(coreRuntimePath), "Core runtime path should exist.");

        foreach (var file in Directory.GetFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "SoundManager", "Core runtime must not reference SoundManager types: " + Path.GetFileName(file));
            RejectContains(content, "sound_manager", "Core runtime must not reference SoundManager plugin ids: " + Path.GetFileName(file));
        }

        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite SoundManager installability evidence.");
        RequireContains(story, "tests/integration/tools/SoundManagerPinnedInstallabilityTests.cs", "Story should cite SoundManager installability tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-002-soundmanager-pinned-manifest-and-installability.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 002 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 002 as active or complete: " + row);
    }

    private static AddonEntry FindSoundManager(AddonManifest manifest)
    {
        var addon = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));
        TestAssert.True(addon is not null, "framework.addons.json should contain sound_manager.");
        return addon!;
    }

    private static AddonEntry CreateFixtureAddon(string sourceUrl)
    {
        return new AddonEntry
        {
            Id = "sound_manager",
            Name = "Sound Manager",
            Category = "project_default",
            Version = SoundManagerCommit,
            Kind = "audio_middleware",
            SourceKind = "zip",
            SourceUrl = sourceUrl,
            DocumentationUrl = "https://github.com/nathanhoad/godot_sound_manager",
            TargetPath = "addons/sound_manager",
            ArchiveSubdir = "addons/sound_manager",
            EnablePlugin = true,
            PluginName = "sound_manager"
        };
    }

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private static void RejectMovingSource(string sourceUrl, string version)
    {
        var movingVersions = new[] { "main", "master", "latest", "head" };
        TestAssert.True(!movingVersions.Contains(version, StringComparer.OrdinalIgnoreCase), "SoundManager version must not be moving.");
        TestAssert.True(!sourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase), "SoundManager source URL must not use branch refs.");
        TestAssert.True(!sourceUrl.EndsWith("/main.zip", StringComparison.OrdinalIgnoreCase), "SoundManager source URL must not use main branch zip.");
        TestAssert.True(!sourceUrl.EndsWith("/master.zip", StringComparison.OrdinalIgnoreCase), "SoundManager source URL must not use master branch zip.");
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }
}
