using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain load result returned by a settings persistence store.
/// </summary>
public sealed record SettingsStoreLoadResult
{
    /// <summary>Creates a settings store load result.</summary>
    public SettingsStoreLoadResult(
        SettingsLoadResult result,
        IReadOnlyDictionary<string, object?>? values = null,
        int? formatVersion = null,
        string? frameworkVersion = null,
        string? configBuildId = null,
        DateTimeOffset? updatedAtUtc = null,
        bool missingFile = false)
    {
        ArgumentNullException.ThrowIfNull(result);

        Result = result;
        Values = values is null || values.Count == 0
            ? ReadOnlyDictionary<string, object?>.Empty
            : new ReadOnlyDictionary<string, object?>(
                values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
        FormatVersion = formatVersion;
        FrameworkVersion = string.IsNullOrWhiteSpace(frameworkVersion) ? null : frameworkVersion.Trim();
        ConfigBuildId = string.IsNullOrWhiteSpace(configBuildId) ? null : configBuildId.Trim();
        UpdatedAtUtc = updatedAtUtc?.ToUniversalTime();
        MissingFile = missingFile;
    }

    /// <summary>Gets whether the underlying load operation succeeded.</summary>
    public bool Succeeded => Result.Succeeded;

    /// <summary>Gets the operation result returned to settings callers.</summary>
    public SettingsLoadResult Result { get; }

    /// <summary>Gets loaded plain settings values keyed by stable settings keys.</summary>
    public IReadOnlyDictionary<string, object?> Values { get; }

    /// <summary>Gets the loaded settings envelope format version when one was present.</summary>
    public int? FormatVersion { get; }

    /// <summary>Gets the loaded framework version metadata when one was present.</summary>
    public string? FrameworkVersion { get; }

    /// <summary>Gets the loaded config build id metadata when one was present.</summary>
    public string? ConfigBuildId { get; }

    /// <summary>Gets the loaded UTC update timestamp when one was present.</summary>
    public DateTimeOffset? UpdatedAtUtc { get; }

    /// <summary>Gets whether the store loaded defaults because the settings file was missing.</summary>
    public bool MissingFile { get; }
}
