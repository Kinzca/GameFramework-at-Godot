using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GameFrameworkAtGodot.Core;
using GameFrameworkManager.Core.Models;
using GameFrameworkManager.Core.Services;

internal static class ResourceManifestBaselineGenerationTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-build-resource-manifest-baseline.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/story-004-resource-manifest-baseline-generation.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-build-release-profile-export-evidence/EPIC.md";
    private const string BuildInfoRelativePath = "addons/game_framework/generated/version/build-info.json";

    public static void ValidProfileGeneratesBaselineResourceManifest()
    {
        using var temp = new TempProject();
        SeedBaselineFiles(temp.Root);

        var result = Generate(temp.Root);

        TestAssert.Equal(ResourceManifestGenerationStatus.Generated, result.Status);
        TestAssert.True(result.Changed, "First generation should write the baseline manifest.");
        TestAssert.Equal(ResourceManifestGenerationOptions.DefaultOutputPath, result.OutputPath);
        TestAssert.Equal(0, result.Issues.Count);
        TestAssert.True(File.Exists(OutputPath(temp.Root)), "Generated baseline resource manifest should exist.");

        using var document = JsonDocument.Parse(File.ReadAllText(OutputPath(temp.Root)));
        var root = document.RootElement;
        TestAssert.Equal(ResourceManifestGenerationOptions.CurrentManifestFormatVersion, root.GetProperty("manifest_format_version").GetString());
        TestAssert.Equal("1.2.3", root.GetProperty("app_version").GetString());
        TestAssert.Equal("res-20260707", root.GetProperty("resource_manifest_version").GetString());
        TestAssert.Equal("local-dev-20260707", root.GetProperty("build_id").GetString());
        TestAssert.Equal("config-20260707", root.GetProperty("config_build_id").GetString());
        TestAssert.Equal("dev", root.GetProperty("channel").GetString());
        TestAssert.Equal("editor", root.GetProperty("platform").GetString());
        TestAssert.Equal(4, root.GetProperty("catalog_entries").GetArrayLength());
        TestAssert.Equal(2, root.GetProperty("package_entries").GetArrayLength());

        var entries = root.GetProperty("catalog_entries").EnumerateArray().ToArray();
        TestAssert.True(entries.Any(entry =>
            entry.GetProperty("resource_key").GetString() == "scene.default.main_menu" &&
            entry.GetProperty("logical_type").GetString() == "scene" &&
            entry.GetProperty("baseline_path").GetString() == "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn" &&
            entry.GetProperty("content_hash").GetString()!.Length == 64 &&
            entry.GetProperty("size_bytes").GetInt64() > 0),
            "Manifest should include the stable MainMenu scene entry with local hash and size.");
        TestAssert.True(entries.All(entry => entry.GetProperty("baseline_path").GetString()!.StartsWith("res://", StringComparison.Ordinal)), "All baseline paths should remain bundled res:// paths.");
    }

    public static void RepositoryBaselineManifestMatchesCommittedResources()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifestPath = Path.Combine(root, ResourceManifestGenerationOptions.DefaultOutputPath.Replace('/', Path.DirectorySeparatorChar));
        var manifest = JsonSerializer.Deserialize<BaselineResourceManifest>(File.ReadAllText(manifestPath));

        TestAssert.True(manifest is not null, "Committed baseline manifest should deserialize into the GF-BUILD model.");
        TestAssert.Equal(ResourceManifestGenerationOptions.CurrentManifestFormatVersion, manifest!.ManifestFormatVersion);
        TestAssert.True(manifest.CatalogEntries.Count > 0, "Committed baseline manifest should contain catalog entries.");
        TestAssert.True(manifest.PackageEntries.Count > 0, "Committed baseline manifest should contain package entries.");

        var entriesByKey = manifest.CatalogEntries.ToDictionary(entry => entry.ResourceKey, StringComparer.Ordinal);
        TestAssert.Equal(manifest.CatalogEntries.Count, entriesByKey.Count);

        foreach (var entry in manifest.CatalogEntries)
        {
            TestAssert.True(entry.BaselinePath.StartsWith("res://", StringComparison.Ordinal), "Committed baseline path must stay project-bundled: " + entry.ResourceKey);
            var resourceFile = Path.Combine(root, entry.BaselinePath["res://".Length..].Replace('/', Path.DirectorySeparatorChar));
            TestAssert.True(File.Exists(resourceFile), "Committed manifest baseline file should exist: " + entry.ResourceKey);

            var bytes = File.ReadAllBytes(resourceFile);
            TestAssert.Equal(Sha256Hex(bytes), entry.ContentHash);
            TestAssert.Equal(bytes.LongLength, entry.SizeBytes);

            foreach (var dependency in entry.Dependencies)
            {
                TestAssert.True(entriesByKey.ContainsKey(dependency), "Committed manifest dependency should resolve to another resource key: " + dependency);
            }
        }

        var entriesByPackage = manifest.CatalogEntries
            .GroupBy(entry => entry.PackageId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.OrderBy(entry => entry.ResourceKey, StringComparer.Ordinal).ToArray(), StringComparer.Ordinal);
        TestAssert.Equal(entriesByPackage.Count, manifest.PackageEntries.Count);

        foreach (var package in manifest.PackageEntries)
        {
            TestAssert.True(package.Baseline, "Committed manifest packages should be baseline packages: " + package.PackageId);
            TestAssert.True(entriesByPackage.TryGetValue(package.PackageId, out var packageEntries), "Package entry should map to catalog entries: " + package.PackageId);
            TestAssert.Equal(packageEntries!.Length, package.ResourceCount);
            TestAssert.Equal(packageEntries.Sum(entry => entry.SizeBytes), package.SizeBytes);
            TestAssert.Equal(PackageHash(packageEntries), package.ContentHash);
        }

        using var buildInfo = JsonDocument.Parse(ReadRepositoryText(BuildInfoRelativePath));
        var current = new FrameworkVersionInfo(
            buildInfo.RootElement.GetProperty("framework_version").GetString()!,
            buildInfo.RootElement.GetProperty("app_version").GetString()!,
            buildInfo.RootElement.GetProperty("build_id").GetString()!,
            buildInfo.RootElement.GetProperty("config_build_id").GetString()!,
            buildInfo.RootElement.GetProperty("resource_manifest_version").GetString()!,
            buildInfo.RootElement.GetProperty("channel").GetString()!,
            buildInfo.RootElement.GetProperty("environment").GetString()!,
            buildInfo.RootElement.GetProperty("platform").GetString()!,
            VersionBuildMode.Development,
            buildInfo.RootElement.GetProperty("build_number").GetInt32());
        var compatibility = VersionResourceManifestCompatibility.Check(
            current,
            new VersionResourceManifestInfo(
                manifest.ManifestFormatVersion,
                manifest.AppVersion,
                manifest.ResourceManifestVersion,
                manifest.BuildId,
                manifest.ConfigBuildId,
                manifest.Channel,
                manifest.Platform,
                manifest.MinimumAppVersion));
        TestAssert.True(compatibility.Succeeded, "Committed baseline manifest should remain compatible with committed build-info identity.");
    }

    public static void RepeatedGenerationReportsUnchangedForIdenticalManifest()
    {
        using var temp = new TempProject();
        SeedBaselineFiles(temp.Root);
        var generator = new ResourceManifestGenerator();
        var profile = Profile();
        var options = Options(temp.Root);
        var entries = Entries();

        var first = generator.Generate(profile, options, entries);
        var firstText = File.ReadAllText(OutputPath(temp.Root));
        var second = generator.Generate(profile, options, entries);
        var secondText = File.ReadAllText(OutputPath(temp.Root));

        TestAssert.Equal(ResourceManifestGenerationStatus.Generated, first.Status);
        TestAssert.Equal(ResourceManifestGenerationStatus.Unchanged, second.Status);
        TestAssert.True(!second.Changed, "Second identical generation should not rewrite the manifest.");
        TestAssert.Equal(firstText, secondText);
        TestAssert.Equal(firstText, second.Json);
    }

    public static void InvalidCatalogInputsBlockManifestWrite()
    {
        using var temp = new TempProject();
        SeedBaselineFiles(temp.Root);
        var entries = Entries()
            .Concat(
            [
                new ResourceManifestCatalogEntryDefinition
                {
                    ResourceKey = "scene.default.main_menu",
                    LogicalType = "scene",
                    BaselinePath = "res://addons/game_framework_project_default/scenes/default/Missing.tscn",
                    ExpectedType = "PackedScene",
                    LoadMode = "deferred_synchronous",
                    CachePolicy = "scene_transition",
                    PackageId = "project_default"
                },
                new ResourceManifestCatalogEntryDefinition
                {
                    ResourceKey = "ui.bad.remote",
                    LogicalType = "ui",
                    BaselinePath = "https://cdn.example.invalid/ui.bytes",
                    ExpectedType = "Control",
                    LoadMode = "deferred_synchronous",
                    CachePolicy = "session",
                    PackageId = "remote_patch"
                },
                new ResourceManifestCatalogEntryDefinition
                {
                    ResourceKey = "config.bad.type",
                    LogicalType = "datatable",
                    BaselinePath = "res://addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes",
                    ExpectedType = "Bytes",
                    LoadMode = "synchronous",
                    CachePolicy = "permanent",
                    PackageId = "project_default"
                }
            ]);

        var result = new ResourceManifestGenerator().Generate(Profile(), Options(temp.Root), entries);

        TestAssert.Equal(ResourceManifestGenerationStatus.InvalidCatalog, result.Status);
        TestAssert.True(!File.Exists(OutputPath(temp.Root)), "Invalid catalog input must not write baseline manifest.");
        RequireIssue(result, "gf.build.resource_manifest.duplicate_resource_key");
        RequireIssue(result, "gf.build.resource_manifest.baseline_path_missing");
        RequireIssue(result, "gf.build.resource_manifest.baseline_path_unsafe");
        RequireIssue(result, "gf.build.resource_manifest.logical_type_invalid");
    }

    public static void UnsafeOutputPathIsRejectedBeforeWrite()
    {
        using var temp = new TempProject();
        SeedBaselineFiles(temp.Root);
        foreach (var outputPath in new[]
        {
            "../escape/resource-manifest.json",
            "/tmp/resource-manifest.json",
            "addons/game_framework/generated/resource/../../../../escape.json",
            "addons/game_framework/generated/version/resource-manifest.json"
        })
        {
            var result = new ResourceManifestGenerator().Generate(
                Profile(),
                new ResourceManifestGenerationOptions
                {
                    RepositoryRoot = temp.Root,
                    OutputPath = outputPath,
                    ConfigBuildId = "config-20260707"
                },
                Entries());

            TestAssert.Equal(ResourceManifestGenerationStatus.UnsafeOutputPath, result.Status);
            TestAssert.True(!result.Changed, "Unsafe output paths should not write.");
            RequireIssue(result, "gf.build.resource_manifest.unsafe_output_path");
        }
    }

    public static void GeneratedManifestIsCompatibleWithGfVersion()
    {
        using var temp = new TempProject();
        SeedBaselineFiles(temp.Root);
        var result = Generate(temp.Root);
        var manifest = result.Manifest!;
        var current = new FrameworkVersionInfo(
            "0.2.0-framework",
            manifest.AppVersion,
            manifest.BuildId,
            manifest.ConfigBuildId,
            manifest.ResourceManifestVersion,
            manifest.Channel,
            "local",
            manifest.Platform,
            VersionBuildMode.Development,
            20260707);
        var compatibility = VersionResourceManifestCompatibility.Check(
            current,
            new VersionResourceManifestInfo(
                manifest.ManifestFormatVersion,
                manifest.AppVersion,
                manifest.ResourceManifestVersion,
                manifest.BuildId,
                manifest.ConfigBuildId,
                manifest.Channel,
                manifest.Platform,
                manifest.MinimumAppVersion));

        TestAssert.True(result.Succeeded, "GF-BUILD should generate the manifest before GF-VERSION checks it.");
        TestAssert.True(compatibility.Succeeded, "Generated baseline manifest identity should be accepted by GF-VERSION.");
    }

    public static void GeneratorStaysToolingOnlyAndDefersPatchActivation()
    {
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Services", "ResourceManifestGenerator.cs"));
        var manifestModel = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Models", "BaselineResourceManifest.cs"));
        var catalogModel = File.ReadAllText(Path.Combine(root, "src", "GameFrameworkManager.Core", "Models", "ResourceManifestCatalogEntry.cs"));

        foreach (var forbidden in new[]
        {
            "Godot",
            "SceneTree",
            "Export",
            "HttpClient",
            "WebSocket",
            "Download",
            "IResourceService",
            "ResourceService",
            "VersionService",
            "GameFrameworkAtGodot.Core"
        })
        {
            TestAssert.True(!source.Contains(forbidden, StringComparison.Ordinal), "Resource manifest generator should remain tooling-only: " + forbidden);
        }

        foreach (var fieldName in new[]
        {
            "manifest_format_version",
            "app_version",
            "resource_manifest_version",
            "build_id",
            "config_build_id",
            "channel",
            "platform",
            "catalog_entries",
            "package_entries",
            "resource_key",
            "baseline_path",
            "content_hash"
        })
        {
            TestAssert.True(
                manifestModel.Contains(fieldName, StringComparison.Ordinal) ||
                catalogModel.Contains(fieldName, StringComparison.Ordinal),
                "Generated manifest models should declare baseline manifest field: " + fieldName);
        }
    }

    public static void EvidenceDocumentsBaselineManifestScope()
    {
        var evidence = ReadRepositoryText(EvidenceRelativePath);
        var story = ReadRepositoryText(StoryRelativePath);
        var epic = ReadRepositoryText(EpicRelativePath);

        RequireContains(evidence, "GF-BUILD Resource Manifest Baseline Evidence", "Evidence should declare Story 004 scope.");
        RequireContains(evidence, ResourceManifestGenerationOptions.DefaultOutputPath, "Evidence should record the generated baseline manifest path.");
        RequireContains(evidence, "manifest_format_version", "Evidence should list required identity fields.");
        RequireContains(evidence, "catalog_entries", "Evidence should list catalog entries.");
        RequireContains(evidence, "package_entries", "Evidence should list package entries.");
        RequireContains(evidence, "committed baseline manifest", "Evidence should document committed artifact drift coverage.");
        RequireContains(evidence, "missing baseline path", "Evidence should document missing baseline path coverage.");
        RequireContains(evidence, "GF-VERSION compatibility", "Evidence should record GF-VERSION handoff.");
        RequireContains(evidence, "Deferred patch boundary", "Evidence should explicitly defer patch activation.");
        RequireContains(story, "registered eight checks", "Story should document the expanded ResourceManifest test registration.");
        RequireContains(story, "committed manifest integrity coverage", "Story should document committed manifest integrity coverage.");
        RequireContains(story, "status: \"Complete\"", "Story should stay complete after story-done closes it.");
        RequireContains(epic, "| 004 | [Resource Manifest Baseline Generation](story-004-resource-manifest-baseline-generation.md) | Integration | Complete |", "Epic should track Story 004 as complete after story-done.");
    }

    private static ResourceManifestGenerationResult Generate(string root)
    {
        return new ResourceManifestGenerator().Generate(Profile(), Options(root), Entries());
    }

    private static BuildProfile Profile()
    {
        return new BuildProfile
        {
            ProfileId = "local-dev",
            TargetPlatform = "editor",
            Channel = "dev",
            Environment = "local",
            BuildMode = "development",
            IncludeProjectDefault = true,
            SelectedOptionalPackages = ["fairygui"],
            SelectedPlatformSdkPackages = [],
            AppVersion = "1.2.3",
            BuildNumber = "20260707",
            ResourceManifestVersion = "res-20260707"
        };
    }

    private static ResourceManifestGenerationOptions Options(string root)
    {
        return new ResourceManifestGenerationOptions
        {
            RepositoryRoot = root,
            ConfigBuildId = "config-20260707",
            DefaultPackageId = "base"
        };
    }

    private static IReadOnlyList<ResourceManifestCatalogEntryDefinition> Entries()
    {
        return
        [
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "scene.default.loading",
                LogicalType = "scene",
                BaselinePath = "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                ExpectedType = "PackedScene",
                LoadMode = "deferred_synchronous",
                CachePolicy = "scene_transition",
                Source = "built_in",
                PackageId = "project_default",
                RequiredForBoot = true
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "scene.default.main_menu",
                LogicalType = "scene",
                BaselinePath = "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                ExpectedType = "PackedScene",
                LoadMode = "deferred_synchronous",
                CachePolicy = "scene_transition",
                Source = "built_in",
                PackageId = "project_default",
                Dependencies = ["ui.default.home"],
                RequiredForBoot = true
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "ui.default.home",
                LogicalType = "ui",
                BaselinePath = "res://addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes",
                ExpectedType = "Bytes",
                LoadMode = "deferred_synchronous",
                CachePolicy = "session",
                Source = "editor_authored",
                PackageId = "fairygui_template"
            },
            new ResourceManifestCatalogEntryDefinition
            {
                ResourceKey = "config.project_default.startup",
                LogicalType = "config",
                BaselinePath = "res://addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes",
                ExpectedType = "Bytes",
                LoadMode = "synchronous",
                CachePolicy = "permanent",
                Source = "generated_config",
                PackageId = "project_default",
                RequiredForBoot = true
            }
        ];
    }

    private static void SeedBaselineFiles(string root)
    {
        Write(root, "addons/game_framework_project_default/scenes/default/Loading.tscn", "[gd_scene format=3]\n[node name=\"Loading\" type=\"Control\"]\n");
        Write(root, "addons/game_framework_project_default/scenes/default/MainMenu.tscn", "[gd_scene format=3]\n[node name=\"MainMenu\" type=\"Control\"]\n");
        Write(root, "addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes", "fairygui-home");
        Write(root, "addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes", "startup-config");
    }

    private static void Write(string root, string relativePath, string text)
    {
        var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string OutputPath(string root)
    {
        return Path.Combine(root, ResourceManifestGenerationOptions.DefaultOutputPath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void RequireIssue(ResourceManifestGenerationResult result, string code)
    {
        TestAssert.True(result.Issues.Any(issue => issue.Code == code), "Expected resource manifest issue: " + code);
    }

    private static string ReadRepositoryText(string relativePath)
    {
        return File.ReadAllText(Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string text, string expected, string message)
    {
        TestAssert.True(text.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static string PackageHash(IReadOnlyList<ResourceManifestCatalogEntry> entries)
    {
        var identityBuilder = new StringBuilder();
        foreach (var entry in entries)
        {
            identityBuilder
                .Append(entry.ResourceKey)
                .Append('|')
                .Append(entry.BaselinePath)
                .Append('|')
                .Append(entry.ContentHash)
                .Append('\n');
        }

        return Sha256Hex(Encoding.UTF8.GetBytes(identityBuilder.ToString()));
    }

    private static string Sha256Hex(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
