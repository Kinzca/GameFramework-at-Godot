namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable section ids used by GF-DEBUG read models.
/// </summary>
public static class RuntimeDebugPanelSectionIds
{
    /// <summary>Boot and root lifecycle section.</summary>
    public const string Boot = "boot";

    /// <summary>Aggregated health section.</summary>
    public const string Health = "health";

    /// <summary>Diagnostics and recent records section.</summary>
    public const string Diagnostics = "diagnostics";

    /// <summary>Console-style recent diagnostics section.</summary>
    public const string Console = "console";

    /// <summary>Service registry section.</summary>
    public const string Services = "services";

    /// <summary>Procedure state section.</summary>
    public const string Procedure = "procedure";

    /// <summary>Scene service section.</summary>
    public const string Scene = "scene";

    /// <summary>Resource service section.</summary>
    public const string Resource = "resource";

    /// <summary>Config service section.</summary>
    public const string Config = "config";

    /// <summary>Settings service section.</summary>
    public const string Settings = "settings";

    /// <summary>Save service section.</summary>
    public const string Save = "save";

    /// <summary>Entity and actor lifecycle section.</summary>
    public const string Entity = "entity";

    /// <summary>UI service section.</summary>
    public const string Ui = "ui";

    /// <summary>Localization section.</summary>
    public const string Localization = "localization";

    /// <summary>Audio service section.</summary>
    public const string Audio = "audio";

    /// <summary>Input service section.</summary>
    public const string Input = "input";

    /// <summary>Camera service section.</summary>
    public const string Camera = "camera";

    /// <summary>Timer service section.</summary>
    public const string Timer = "timer";

    /// <summary>FPS, memory, and managed profiler summary section.</summary>
    public const string Profiler = "profiler";

    /// <summary>Object pool service section.</summary>
    public const string Pool = "pool";

    /// <summary>Version service section.</summary>
    public const string Version = "version";

    /// <summary>Build and release metadata section.</summary>
    public const string Build = "build";

    /// <summary>Network boundary section.</summary>
    public const string Network = "network";

    private static readonly IReadOnlyList<string> AllSectionIds =
        Array.AsReadOnly(
        [
            Boot,
            Health,
            Diagnostics,
            Console,
            Services,
            Procedure,
            Scene,
            Resource,
            Config,
            Settings,
            Save,
            Entity,
            Ui,
            Localization,
            Audio,
            Input,
            Camera,
            Timer,
            Profiler,
            Pool,
            Version,
            Build,
            Network
        ]);

    /// <summary>Gets every stable section id in default display order.</summary>
    public static IReadOnlyList<string> All => AllSectionIds;
}
