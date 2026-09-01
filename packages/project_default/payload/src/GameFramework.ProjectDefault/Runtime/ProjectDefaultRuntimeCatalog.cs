using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Owns ready-to-use scene and resource entries that must disappear with Project Default.</summary>
public static class ProjectDefaultRuntimeCatalog
{
    /// <summary>Creates the Project Default scene-key catalog.</summary>
    public static SceneCatalog CreateSceneCatalog()
    {
        return new SceneCatalog(
        [
            new SceneCatalogEntry(
                DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
                "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                diagnosticName: "default-loading",
                displayName: "Default Loading"),
            new SceneCatalogEntry(
                DefaultStartupSettingsKeys.DefaultMainSceneKey,
                "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                diagnosticName: "default-main-menu",
                displayName: "Default Main Menu")
        ]);
    }

    /// <summary>Creates the Project Default bundled resource catalog.</summary>
    public static ResourceCatalog CreateResourceCatalog()
    {
        return new ResourceCatalog(
        [
            ResourceCatalogEntry.Scene(
                DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
                "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                diagnosticName: "default-loading",
                displayName: "Default Loading"),
            ResourceCatalogEntry.Scene(
                DefaultStartupSettingsKeys.DefaultMainSceneKey,
                "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn",
                diagnosticName: "default-main-menu",
                displayName: "Default Main Menu"),
            ResourceCatalogEntry.Ui(
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                diagnosticName: "default-loading-ui",
                displayName: "Default Loading UI")
        ]);
    }
}
