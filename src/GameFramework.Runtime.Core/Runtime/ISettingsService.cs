namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned mutable user settings boundary.
/// </summary>
public interface ISettingsService : IFrameworkService
{
    /// <summary>Gets a setting value or returns the caller-provided fallback when the key is missing or incompatible.</summary>
    T Get<T>(string key, T fallback);

    /// <summary>Stores a plain JSON-serializable setting value under a stable framework key.</summary>
    void Set<T>(string key, T value);

    /// <summary>Attempts to read a setting value as the requested type.</summary>
    bool TryGet<T>(string key, out T value);

    /// <summary>Loads settings through the configured persistence boundary.</summary>
    Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Saves settings through the configured persistence boundary.</summary>
    Task<SettingsSaveResult> SaveAsync(CancellationToken cancellationToken);

    /// <summary>Gets a read-only health snapshot for diagnostics and tooling.</summary>
    SettingsHealthSnapshot GetHealthSnapshot();
}
