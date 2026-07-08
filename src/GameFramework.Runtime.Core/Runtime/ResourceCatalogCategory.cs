namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain resource catalog category used to group framework-owned resource keys.
/// </summary>
public enum ResourceCatalogCategory
{
    /// <summary>A generic framework resource with no specialized runtime contract yet.</summary>
    Generic,

    /// <summary>A scene resource consumed through the scene service boundary.</summary>
    Scene,

    /// <summary>A UI resource consumed by a UI adapter boundary.</summary>
    Ui,

    /// <summary>A generated or packaged config-adjacent resource.</summary>
    Config,

    /// <summary>An audio resource consumed by a future audio adapter boundary.</summary>
    Audio,

    /// <summary>A reusable prefab or instantiated object resource.</summary>
    Prefab
}
