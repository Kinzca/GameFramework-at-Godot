namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Startup phases rendered by the Project Default loading/status placeholder.
/// </summary>
public enum DefaultLoadingStatusPhase
{
    /// <summary>The framework root is booting Core services.</summary>
    Booting,

    /// <summary>The Project Default flow is reading config and settings.</summary>
    ConfigSettings,

    /// <summary>The Project Default flow is requesting or waiting for scene loading.</summary>
    SceneLoading,

    /// <summary>The Project Default flow is entering the main procedure.</summary>
    EnteringMain,

    /// <summary>The default proof path can continue with reduced capability.</summary>
    Degraded,

    /// <summary>The default proof path hit an actionable error.</summary>
    Error
}
