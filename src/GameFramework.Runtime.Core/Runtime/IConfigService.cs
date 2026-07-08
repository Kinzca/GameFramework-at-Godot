using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned runtime entry point for generated configuration data.
/// </summary>
public interface IConfigService : IFrameworkService
{
    /// <summary>Gets whether a generated configuration snapshot is loaded and available for runtime reads.</summary>
    bool IsLoaded { get; }

    /// <summary>Gets metadata for the active generated configuration snapshot.</summary>
    ConfigSnapshotInfo SnapshotInfo { get; }

    /// <summary>Gets a generated table by its table wrapper type.</summary>
    TTable GetTable<TTable>()
        where TTable : class;

    /// <summary>Attempts to get a generated table by its table wrapper type.</summary>
    bool TryGetTable<TTable>([MaybeNullWhen(false)] out TTable table)
        where TTable : class;

    /// <summary>Gets a generated row by stable table key and row key.</summary>
    TRow GetRow<TRow>(string tableKey, string rowKey)
        where TRow : class;

    /// <summary>Attempts to get a generated row by stable table key and row key.</summary>
    bool TryGetRow<TRow>(string tableKey, string rowKey, [MaybeNullWhen(false)] out TRow row)
        where TRow : class;

    /// <summary>Reloads generated configuration into a new validated snapshot.</summary>
    Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken);

    /// <summary>Validates the active generated configuration snapshot.</summary>
    ConfigValidationReport Validate();
}
