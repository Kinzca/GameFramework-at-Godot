namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Stores the Project Default startup settings selected by the config Procedure.
/// </summary>
public interface IDefaultStartupSettingsState
{
    /// <summary>Gets whether generated startup settings have been recorded.</summary>
    bool HasSettings { get; }

    /// <summary>Gets the most recent generated startup settings, or null before config has run.</summary>
    DefaultStartupSettings? Current { get; }

    /// <summary>Records generated startup settings for later Project Default phases.</summary>
    void Store(DefaultStartupSettings settings);

    /// <summary>Clears recorded startup settings.</summary>
    void Clear();
}
