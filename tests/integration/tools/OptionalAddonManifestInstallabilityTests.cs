using GameFrameworkManager.Core.Services;

internal static class OptionalAddonManifestInstallabilityTests
{
    private const string ManifestRelativePath = "framework.addons.json";
    private const string As2pCommit = "c946d49845f0aed2f212d51c33b7bd542c6b5276";
    private const string ImportalityCommit = "8dc00fab9075ffa9f09d790b82324b11d74480cc";

    public static void As2pUsesPinnedInstallableGodotAddonSource()
    {
        var manifest = LoadManifest();
        var addon = manifest.Addons.Single(entry => entry.Id.Equals("as2p", StringComparison.OrdinalIgnoreCase));

        TestAssert.Equal("optional", addon.Category);
        TestAssert.Equal("asset_pipeline", addon.Kind);
        TestAssert.Equal("zip", addon.SourceKind);
        TestAssert.Equal(As2pCommit, addon.Version);
        TestAssert.Equal($"https://github.com/poohcom1/godot-animated-sprite-2-player/archive/{As2pCommit}.zip", addon.SourceUrl);
        TestAssert.Equal("https://github.com/poohcom1/godot-animated-sprite-2-player", addon.DocumentationUrl);
        TestAssert.Equal("addons/AS2P", addon.TargetPath);
        TestAssert.Equal("addons/AS2P", addon.ArchiveSubdir);
        TestAssert.Equal("AS2P", addon.PluginName);
        TestAssert.True(addon.EnablePlugin, "AS2P should declare editor plugin enablement intent.");
        TestAssert.True(addon.IsInstallable, "AS2P should be available to the panel as a pinned zip install candidate.");
        TestAssert.True(!addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase), "AS2P must not use a moving branch archive.");
    }

    public static void SceneManagerToolIsRemovedFromOptionalManifest()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = LoadManifest();
        var manifestText = File.ReadAllText(Path.Combine(root, ManifestRelativePath));

        TestAssert.True(!manifest.Addons.Any(entry => entry.Id.Equals("scene_manager_tool", StringComparison.OrdinalIgnoreCase)), "Scene Manager Tool should not appear in GameFramework optional panel manifest.");
        TestAssert.True(!manifestText.Contains("\"id\": \"scene_manager_tool\"", StringComparison.OrdinalIgnoreCase), "framework.addons.json should not keep a hidden Scene Manager Tool entry.");
        TestAssert.True(manifest.Addons.Any(entry => entry.Id.Equals("as2p", StringComparison.OrdinalIgnoreCase)), "AS2P should remain available after removing Scene Manager Tool.");
    }

    public static void ImportalityUsesPinnedInstallableGodotAddonSource()
    {
        var manifest = LoadManifest();
        var addon = manifest.Addons.Single(entry => entry.Id.Equals("importality", StringComparison.OrdinalIgnoreCase));

        TestAssert.Equal("optional", addon.Category);
        TestAssert.Equal("asset_pipeline", addon.Kind);
        TestAssert.Equal("zip", addon.SourceKind);
        TestAssert.Equal(ImportalityCommit, addon.Version);
        TestAssert.Equal($"https://github.com/nklbdev/godot-4-importality/archive/{ImportalityCommit}.zip", addon.SourceUrl);
        TestAssert.Equal("https://github.com/nklbdev/godot-4-importality", addon.DocumentationUrl);
        TestAssert.Equal("addons/nklbdev.importality", addon.TargetPath);
        TestAssert.Equal("addons/nklbdev.importality", addon.ArchiveSubdir);
        TestAssert.Equal("nklbdev.importality", addon.PluginName);
        TestAssert.True(addon.EnablePlugin, "Importality should declare editor plugin enablement intent.");
        TestAssert.True(addon.IsInstallable, "Importality should be available to the panel as a pinned zip install candidate.");
        TestAssert.True(!addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase), "Importality must not use a moving branch archive.");
    }

    private static GameFrameworkManager.Core.Models.AddonManifest LoadManifest()
    {
        var root = TestRepository.FindRepositoryRoot();
        return new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
    }
}
