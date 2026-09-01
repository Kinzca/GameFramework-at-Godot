using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Stable bundled audio definitions used by the Project Default proof path.</summary>
public static class ProjectDefaultAudioCatalog
{
    /// <summary>Stable audio key played after the default Home UIForm opens.</summary>
    public const string UiReadyAudioKey = "audio.default.ui.ready";

    /// <summary>Stable GF-RESOURCE key for the bundled verification click.</summary>
    public const string UiReadyResourceKey = "audio.resource.ui.ready";

    /// <summary>Catalog-owned local resource path for the bundled verification click.</summary>
    public const string UiReadyResourcePath = "res://addons/game_framework_project_default/assets/audio/default_ui_ready.tres";

    /// <summary>Creates the Project Default audio mapping catalog.</summary>
    public static AudioResourceCatalog CreateAudioCatalog()
    {
        return new AudioResourceCatalog(
        [
            new AudioResourceDefinition(UiReadyAudioKey, UiReadyResourceKey, AudioGroup.Ui)
        ]);
    }

    /// <summary>Creates the GF-RESOURCE entry consumed by the audio adapter.</summary>
    public static ResourceCatalogEntry CreateResourceEntry()
    {
        return new ResourceCatalogEntry(
            UiReadyResourceKey,
            ResourceCatalogCategory.Audio,
            UiReadyResourcePath,
            AudioResourceDefinition.DefaultExpectedResourceType,
            ResourceLoadMode.Synchronous,
            ResourceCachePolicy.Session,
            ResourceCatalogSource.BuiltIn,
            "project-default-ui-ready-audio",
            "Project Default UI Ready Audio");
    }

    /// <summary>Adds the bundled audio entry to an existing runtime resource catalog.</summary>
    public static ResourceCatalog AddTo(ResourceCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return new ResourceCatalog(catalog.Entries.Concat([CreateResourceEntry()]));
    }
}
