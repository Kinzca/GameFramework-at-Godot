using System.IO.Compression;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class FairyGuiAddonLayoutTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-addon-layout.md";
    private const string SourceDecisionEvidenceRelativePath = "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-source-decision.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/story-002-standard-addon-package-layout-and-plugin-descriptor-proof.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/s4-09-fix-02-fairygui-godot-plugin-packaging-runtime-enablement/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string SagasarateCommit = "faa7c9ee723b99f0f14e349707c6daa28f18af01";

    public static void SourceDecisionIsConsumedBeforePackagingProof()
    {
        var sourceEvidence = ReadRepositoryFile(SourceDecisionEvidenceRelativePath);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(sourceEvidence, "Current implementation result: `S4_09_FIX_02_STORY_001_FAIRYGUI_SOURCE_DECISION_PACKAGING_REQUIRED`", "Story 001 source evidence should exist and record the packaging-required result.");
        RequireContains(sourceEvidence, "| `https://github.com/sagasarate/FairyGUI-godot` |", "Story 001 should name the sagasarate source.");
        RequireContains(sourceEvidence, "Candidate classification: `PACKAGING_REQUIRED`", "Story 001 should classify sagasarate as packaging-required.");
        RequireContains(sourceEvidence, "Candidate classification: `MODULE_ONLY`", "Story 001 should classify mkdevkit as module-only.");

        RequireContains(evidence, SourceDecisionEvidenceRelativePath, "Story 002 evidence should cite Story 001 evidence.");
        RequireContains(evidence, "| Consumed candidate | `sagasarate/FairyGUI-godot` | `PACKAGING_REQUIRED` |", "Story 002 evidence should consume sagasarate classification.");
        RequireContains(evidence, "| Rejected candidate | `mkdevkit/FairyGUI-Godot` | `MODULE_ONLY` |", "Story 002 evidence should preserve the module-only rejection.");
        RequireContains(evidence, "| Story 001 handoff | CONSUMED |", "Story 002 evidence should explicitly record the handoff as consumed.");
    }

    public static void LocalZipFixtureInstallValidatesArchiveSubdirTargetRootAndPluginCfg()
    {
        using var temp = new TempProject();
        var archivePath = Path.Combine(temp.Root, "fairygui-addon.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/plugin.cfg", "[plugin]\nname=\"FairyGUI\"\nversion=\"proof-" + SagasarateCommit + "\"\nscript=\"plugin.gd\"\n");
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/plugin.gd", "extends EditorPlugin\n");
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/runtime/README.md", "fixture payload");
            WriteEntry(archive, "repo-" + SagasarateCommit + "/UIProject/ignored.txt", "not under archive_subdir");
        }

        var addon = CreateFixtureAddon(new Uri(archivePath).AbsoluteUri);
        var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
        var lockFile = new LockFile();
        var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());

        installer.InstallAsync(temp.Root, addon, lockFile, lockPath).GetAwaiter().GetResult();

        TestAssert.True(File.Exists(Path.Combine(temp.Root, "addons", "fairygui", "plugin.cfg")), "Installer should extract plugin.cfg to final FairyGUI addon root.");
        TestAssert.True(File.Exists(Path.Combine(temp.Root, "addons", "fairygui", "plugin.gd")), "Installer should extract plugin.gd to final FairyGUI addon root.");
        TestAssert.True(File.Exists(Path.Combine(temp.Root, "addons", "fairygui", "runtime", "README.md")), "Installer should preserve files below the selected addon root.");
        TestAssert.True(!Directory.Exists(Path.Combine(temp.Root, "UIProject")), "Installer should ignore files outside archive_subdir.");
        TestAssert.True(!Directory.Exists(Path.Combine(temp.Root, "repo-" + SagasarateCommit)), "Installer should not preserve repository root nesting at target.");

        var installedLock = new LockFileService().Load(lockPath);
        TestAssert.True(new LockFileService().IsInstalled(installedLock, "fairygui"), "Successful fixture install should write a FairyGUI lock entry.");
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "| Fixture archive subdir | `addons/fairygui` |", "Evidence should record archive_subdir.");
        RequireContains(evidence, "| Fixture target root | `addons/fairygui` |", "Evidence should record target root.");
        RequireContains(evidence, "| Final descriptor | `addons/fairygui/plugin.cfg` | PROVEN_BY_LOCAL_FIXTURE |", "Evidence should record descriptor proof.");
    }

    public static void BrokenPayloadDoesNotOverwriteExistingFairyGuiTargetOrWriteLock()
    {
        using var temp = new TempProject();
        var target = Path.Combine(temp.Root, "addons", "fairygui");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "plugin.cfg"), "old");

        var archivePath = Path.Combine(temp.Root, "broken-fairygui-addon.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/readme.txt", "missing plugin cfg");
        }

        var addon = CreateFixtureAddon(new Uri(archivePath).AbsoluteUri);
        var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
        var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());

        TestAssert.Throws<InvalidDataException>(() => installer.InstallAsync(temp.Root, addon, new LockFile(), lockPath).GetAwaiter().GetResult());
        TestAssert.Equal("old", File.ReadAllText(Path.Combine(target, "plugin.cfg")));
        TestAssert.True(!File.Exists(lockPath), "Failed payload validation should not write lock file.");

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "| Missing `plugin.cfg` | `PAYLOAD_PLUGIN_CFG_MISSING` | Preserve target and keep FairyGUI `MANUAL_ONLY` |", "Evidence should name missing descriptor failure state.");
        RequireContains(evidence, "| Existing target conflict | `TARGET_CONFLICT_ROLLBACK_REQUIRED` | Preserve existing target unless install succeeds |", "Evidence should name target conflict rollback requirement.");
    }

    public static void TraversalPayloadIsRejectedBeforeTargetMutation()
    {
        using var temp = new TempProject();
        var target = Path.Combine(temp.Root, "addons", "fairygui");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "plugin.cfg"), "old");

        var archivePath = Path.Combine(temp.Root, "unsafe-fairygui-addon.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/plugin.cfg", "[plugin]\nname=\"FairyGUI\"\nscript=\"plugin.gd\"\n");
            WriteEntry(archive, "repo-" + SagasarateCommit + "/addons/fairygui/../evil.txt", "escape");
        }

        var addon = CreateFixtureAddon(new Uri(archivePath).AbsoluteUri);
        var lockPath = Path.Combine(temp.Root, "framework.addons.lock.json");
        var installer = new AddonInstaller(new DownloadService(), new ArchiveService(), new LockFileService());

        TestAssert.Throws<InvalidDataException>(() => installer.InstallAsync(temp.Root, addon, new LockFile(), lockPath).GetAwaiter().GetResult());
        TestAssert.Equal("old", File.ReadAllText(Path.Combine(target, "plugin.cfg")));
        TestAssert.True(!File.Exists(lockPath), "Unsafe archive extraction should fail before lock write.");
        TestAssert.True(!File.Exists(Path.Combine(temp.Root, "addons", "evil.txt")), "Traversal payload should not escape addon root.");

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "| Traversal path | `PAYLOAD_TRAVERSAL_REJECTED` | Reject before target mutation |", "Evidence should document traversal rejection.");
    }

    public static void LiveManifestAndProjectRemainManualUntilStoryThree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var addon = manifest.Addons.SingleOrDefault(entry => entry.Id.Equals("fairygui", StringComparison.OrdinalIgnoreCase));
        TestAssert.True(addon is not null, "framework.addons.json should contain fairygui.");

        TestAssert.Equal("optional", addon!.Category);
        TestAssert.Equal("ui_middleware", addon.Kind);
        TestAssert.Equal("local_directory", addon.SourceKind);
        TestAssert.Equal("0.2.4-framework-pin", addon.Version);
        TestAssert.Equal("", addon.SourceUrl);
        TestAssert.Equal("packages/fairygui/payload", addon.SourcePath);
        TestAssert.Equal("addons/fairygui", addon.TargetPath);
        TestAssert.Equal("", addon.ArchiveSubdir);
        TestAssert.True(addon.EnablePlugin, "FairyGUI manifest still records desired plugin behavior.");
        TestAssert.Equal("fairygui", addon.PluginName);
        TestAssert.True(addon.IsInstallable, "The repository-owned FairyGUI payload should be deterministically installable.");

        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "fairygui"), "framework.addons.lock.json should not claim FairyGUI installed during layout proof.");
        TestAssert.True(
            !ReadRepositoryFile("project.godot").Contains("res://addons/fairygui/plugin.cfg", StringComparison.Ordinal),
            "Framework source project should not enable optional FairyGUI by default.");

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "| Live `framework.addons.json` fairygui state | `MANUAL_ONLY` |", "Evidence should keep live manifest manual.");
        RequireContains(evidence, "| Live `framework.addons.lock.json` fairygui entry | ABSENT |", "Evidence should keep lock entry absent.");
        RequireContains(evidence, "| Live `project.godot` FairyGUI enablement | ENABLED_BY_DIRECT_FIX |", "Evidence should document current direct fix enablement.");
    }

    public static void EvidenceRejectsEditorRuntimeAndPanelInstallFalseClaims()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_FIX_02_STORY_002_FAIRYGUI_ADDON_LAYOUT_PROOF_READY`", "Evidence should record implementation result.");
        RequireContains(evidence, "| Godot editor plugin enablement | NOT RUN |", "Evidence should not claim editor enablement.");
        RequireContains(evidence, "| Godot import / resource scan | NOT RUN |", "Evidence should not claim import success.");
        RequireContains(evidence, "| FairyGUI visual runtime walkthrough | BLOCKED/NOT RUN |", "Evidence should keep runtime walkthrough blocked.");
        RequireContains(evidence, "| Panel one-click installability | DEFERRED_TO_STORY_003 |", "Evidence should defer panel installability.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep FairyGUI non-Core-blocking.");
        RequireContains(story, "Current implementation result: `S4_09_FIX_02_STORY_002_FAIRYGUI_ADDON_LAYOUT_PROOF_READY`", "Story should record implementation result.");

        RejectContains(evidence + "\n" + story, "| Godot editor plugin enablement | PASS |", "Story 002 should not claim editor enablement pass.");
        RejectContains(evidence + "\n" + story, "| FairyGUI visual runtime walkthrough | PASS |", "Story 002 should not claim visual runtime pass.");
        RejectContains(evidence + "\n" + story, "| Panel one-click installability | PASS |", "Story 002 should not claim panel installability pass.");
    }

    public static void StoryAndEpicReferenceAddonLayoutEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite FairyGUI addon layout evidence.");
        RequireContains(story, "tests/integration/tools/FairyGuiAddonLayoutTests.cs", "Story should cite FairyGUI addon layout tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-002-standard-addon-package-layout-and-plugin-descriptor-proof.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 002 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 002 as active or complete: " + row);
        RequireContains(epic, "FairyGUI addon layout proof", "Epic should record Story 002 handoff summary.");
    }

    private static AddonEntry CreateFixtureAddon(string sourceUrl)
    {
        return new AddonEntry
        {
            Id = "fairygui",
            Name = "FairyGUI",
            Category = "project_default",
            Version = SagasarateCommit,
            Kind = "ui_middleware",
            SourceKind = "zip",
            SourceUrl = sourceUrl,
            DocumentationUrl = "https://github.com/sagasarate/FairyGUI-godot",
            TargetPath = "addons/fairygui",
            ArchiveSubdir = "addons/fairygui",
            EnablePlugin = true,
            PluginName = "fairygui"
        };
    }

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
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
