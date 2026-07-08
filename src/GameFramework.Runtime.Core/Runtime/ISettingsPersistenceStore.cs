namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Replaceable persistence boundary for mutable user settings.
/// </summary>
public interface ISettingsPersistenceStore
{
    /// <summary>Loads settings values from the configured persistence boundary.</summary>
    Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Saves validated plain settings values through the configured persistence boundary.</summary>
    Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken);
}
