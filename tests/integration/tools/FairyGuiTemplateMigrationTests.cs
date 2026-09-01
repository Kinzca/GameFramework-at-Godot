using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using System.Text.Json;

internal static class FairyGuiTemplateMigrationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/sprint-4-fairygui-template-migration.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/story-003-migrated-fairygui-template-assets-and-resource-keys.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/sprint-4-fairygui-feasibility-spike/EPIC.md";
    private const string TemplateCatalogRelativePath = "packages/project_default/payload/fairygui/fairygui_template_catalog.json";
    private const string UnityReferenceRoot = "/Users/chengyibo/Documents/XZQ/Gameframework-at-Unity-main";

    private static readonly FairyGuiPackageMigration[] Packages =
    [
        new(
            "FrameworkLoading",
            "ui.fairygui.loading",
            "Client/Assets/AssetRaw/UI/FrameworkLoading/FrameworkLoading_fui.bytes",
            "packages/project_default/payload/fairygui/source/FrameworkGuideUI/assets/FrameworkLoading/package.xml",
            "packages/project_default/payload/fairygui/FrameworkLoading/FrameworkLoading_fui.bytes",
            "res://addons/game_framework_project_default/fairygui/FrameworkLoading/FrameworkLoading_fui.bytes"),
        new(
            "FrameworkHome",
            "ui.fairygui.start",
            "Client/Assets/AssetRaw/UI/FrameworkHome/FrameworkHome_fui.bytes",
            "packages/project_default/payload/fairygui/source/FrameworkGuideUI/assets/FrameworkHome/package.xml",
            "packages/project_default/payload/fairygui/FrameworkHome/FrameworkHome_fui.bytes",
            "res://addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes"),
        new(
            "FrameworkGuide",
            "ui.fairygui.game",
            "Client/Assets/AssetRaw/UI/FrameworkGuide/FrameworkGuide_fui.bytes",
            "packages/project_default/payload/fairygui/source/FrameworkGuideUI/assets/FrameworkGuide/package.xml",
            "packages/project_default/payload/fairygui/FrameworkGuide/FrameworkGuide_fui.bytes",
            "res://addons/game_framework_project_default/fairygui/FrameworkGuide/FrameworkGuide_fui.bytes")
    ];

    public static void MigratedTemplateBytesAreTrackedWithLocalSourceBoundary()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        foreach (var package in Packages)
        {
            var sourcePath = Path.Combine(UnityReferenceRoot, ToSystemPath(package.SourceRelativePath));
            var localSourcePath = Path.Combine(root, ToSystemPath(package.LocalSourceRelativePath));
            var destinationPath = Path.Combine(root, ToSystemPath(package.DestinationRelativePath));
            var destinationHash = Sha256(destinationPath);

            TestAssert.True(File.Exists(sourcePath), "Unity source bytes should exist: " + package.PackageName);
            TestAssert.True(File.Exists(localSourcePath), "Godot-local FairyGUI source should exist: " + package.PackageName);
            TestAssert.True(File.Exists(destinationPath), "Migrated Godot bytes should exist: " + package.PackageName);
            TestAssert.True(new FileInfo(destinationPath).Length > 0, "Migrated Godot bytes should be populated: " + package.PackageName);

            RequireContains(evidence, sourcePath, "Evidence should record exact Unity source path for " + package.PackageName);
            RequireContains(evidence, package.LocalSourceRelativePath, "Evidence should record Godot-local FairyGUI source path for " + package.PackageName);
            RequireContains(evidence, package.DestinationRelativePath, "Evidence should record Godot destination path for " + package.PackageName);
            RequireContains(evidence, package.ResourceKey, "Evidence should record stable UI/resource key for " + package.PackageName);
            RequireContains(evidence, destinationHash, "Evidence should record current Godot package hash for " + package.PackageName);
            RequireContains(evidence, "| " + package.PackageName + " | COPIED |", "Evidence should mark package copied: " + package.PackageName);
        }
    }

    public static void ResourceCatalogDefinesFairyGuiKeysSeparatelyFromDefaultLoading()
    {
        var catalog = ProjectDefaultRuntimeCatalog.CreateResourceCatalog();
        var templateEntries = ReadTemplateCatalogEntries();

        TestAssert.True(catalog.TryGet("ui.default.loading", out var defaultLoading), "Default Godot-native Loading UI should remain in catalog.");
        TestAssert.Equal(ResourceCatalogCategory.Ui, defaultLoading!.Category);
        TestAssert.Equal("res://addons/game_framework_project_default/scenes/default/Loading.tscn", defaultLoading.Path);
        TestAssert.Equal(ResourceCatalogEntry.ControlExpectedType, defaultLoading.ExpectedType);
        TestAssert.Equal("default-loading-ui", defaultLoading.DiagnosticName);

        foreach (var package in Packages)
        {
            TestAssert.True(!catalog.TryGet(package.ResourceKey, out _), "Project Default fallback catalog should not include optional FairyGUI keys: " + package.ResourceKey);
            var entry = templateEntries.Single(item => item.ResourceKey == package.ResourceKey);
            TestAssert.Equal(package.PackageName, entry.PackageName);
            TestAssert.Equal("ui_package_bytes", entry.Category);
            TestAssert.Equal(ResourceCatalogEntry.BytesExpectedType, entry.ExpectedType);
            TestAssert.Equal(package.ResourcePath, entry.ResourcePath);
            TestAssert.Equal("not_runtime_tested", entry.RuntimeStatus);
            TestAssert.True(entry.ResourcePath.EndsWith("_fui.bytes", StringComparison.Ordinal), "FairyGUI catalog entries should point at package bytes.");
            TestAssert.True(entry.ResourcePath != defaultLoading.Path, "FairyGUI key must not reuse the Godot-native fallback scene path.");
        }

        TestAssert.Equal(3, templateEntries.Count);
    }

    public static void EvidenceSeparatesCopiedImportAdapterAndRuntimeStates()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `S4_09_STORY_003_FAIRYGUI_TEMPLATE_ASSETS_STAGED`", "Evidence should name the Story 003 result.");
        RequireContains(evidence, "| Copied/staged package bytes | PASS |", "Evidence should mark copied bytes as pass.");
        RequireContains(evidence, "| Godot FairyGUI plugin import | NOT RUN |", "Evidence should not claim plugin import.");
        RequireContains(evidence, "| FairyGUI adapter consumed packages | NOT RUN |", "Evidence should not claim adapter consumption.");
        RequireContains(evidence, "| Loading -> Start/Home -> Game/Guide visual flow | NOT RUN |", "Evidence should not claim rendered flow.");
        RequireContains(evidence, "Copied bytes are migration inputs only and are not rendered UI proof.", "Evidence should reject file-only runtime proof.");
        RequireContains(evidence, "Story 004 owns adapter proof; Story 005 owns runtime/manual flow walkthrough.", "Evidence should hand off runtime proof.");

        RejectContains(evidence, "| Godot FairyGUI plugin import | PASS |", "Plugin import must not be marked pass.");
        RejectContains(evidence, "| FairyGUI adapter consumed packages | PASS |", "Adapter consumption must not be marked pass.");
        RejectContains(evidence, "| Loading -> Start/Home -> Game/Guide visual flow | PASS |", "Visual flow must not be marked pass.");
        RejectContains(evidence, "| FairyGUI runtime is usable in Godot | PASS |", "Evidence must not claim runtime usability.");
    }

    public static void MigrationDoesNotMutateDefaultFlowOrFallback()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var defaultFlowFiles = new[]
        {
            "packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultFlowStartupExtension.cs",
            "packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/DefaultStartupSettingsKeys.cs",
            "packages/project_default/payload/src/GameFramework.ProjectDefault/Runtime/GodotLoadingUiAdapter.cs"
        };

        foreach (var relativePath in defaultFlowFiles)
        {
            var content = ReadRepositoryFile(relativePath);
            RejectContains(content, "fairygui", "Default Flow and Godot-native Loading fallback must not require FairyGUI in Story 003: " + relativePath);
            RejectContains(content, "FrameworkLoading_fui.bytes", "Default Flow must not hard-code migrated FairyGUI bytes: " + relativePath);
        }

        RequireContains(story, "does not modify Default Flow to require FairyGUI", "Story should keep fallback boundary visible.");
        RequireContains(story, "does not remove the Godot-native Loading UI fallback", "Story should keep fallback boundary visible.");
    }

    public static void StoryAndEpicReferenceTemplateMigrationEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite the template migration evidence file.");
        RequireContains(story, "tests/integration/tools/FairyGuiTemplateMigrationTests.cs", "Story should cite the targeted evidence test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence as created.");
        RequireContains(story, "Current implementation result: `S4_09_STORY_003_FAIRYGUI_TEMPLATE_ASSETS_STAGED`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-003-migrated-fairygui-template-assets-and-resource-keys.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 003 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 003 as active or complete: " + row);
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static IReadOnlyList<FairyGuiTemplateCatalogEntry> ReadTemplateCatalogEntries()
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), TemplateCatalogRelativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected FairyGUI template catalog to exist: " + TemplateCatalogRelativePath);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var entries = document.RootElement.GetProperty("entries").EnumerateArray()
            .Select(entry => new FairyGuiTemplateCatalogEntry(
                entry.GetProperty("package").GetString() ?? string.Empty,
                entry.GetProperty("resource_key").GetString() ?? string.Empty,
                entry.GetProperty("category").GetString() ?? string.Empty,
                entry.GetProperty("expected_type").GetString() ?? string.Empty,
                entry.GetProperty("path").GetString() ?? string.Empty,
                entry.GetProperty("runtime_status").GetString() ?? string.Empty))
            .ToArray();
        return entries;
    }

    private static string ToSystemPath(string relativePath)
    {
        return relativePath.Replace('/', Path.DirectorySeparatorChar);
    }

    private static string Sha256(string path)
    {
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }

    private sealed record FairyGuiPackageMigration(
        string PackageName,
        string ResourceKey,
        string SourceRelativePath,
        string LocalSourceRelativePath,
        string DestinationRelativePath,
        string ResourcePath);

    private sealed record FairyGuiTemplateCatalogEntry(
        string PackageName,
        string ResourceKey,
        string Category,
        string ExpectedType,
        string ResourcePath,
        string RuntimeStatus);
}
