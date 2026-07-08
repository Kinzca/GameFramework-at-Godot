using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain metadata for the active generated configuration snapshot.
/// </summary>
public sealed record ConfigSnapshotInfo
{
    /// <summary>Gets an unloaded placeholder snapshot for contract-level consumers.</summary>
    public static ConfigSnapshotInfo Empty { get; } = new(
        "unloaded",
        "unloaded",
        DateTimeOffset.UnixEpoch,
        Array.Empty<ConfigTableDescriptor>());

    /// <summary>Creates a generated configuration snapshot metadata record.</summary>
    public ConfigSnapshotInfo(
        string schemaVersion,
        string buildId,
        DateTimeOffset loadedAt,
        IReadOnlyList<ConfigTableDescriptor>? tableDescriptors = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(buildId);

        var descriptors = tableDescriptors is null || tableDescriptors.Count == 0
            ? Array.Empty<ConfigTableDescriptor>()
            : tableDescriptors.ToArray();
        if (descriptors.Any(descriptor => descriptor is null))
        {
            throw new ArgumentException("Config snapshot table descriptors cannot contain null entries.", nameof(tableDescriptors));
        }

        SchemaVersion = schemaVersion.Trim();
        BuildId = buildId.Trim();
        LoadedAt = loadedAt;
        TableDescriptors = Array.AsReadOnly(descriptors);
        TableRowCounts = new ReadOnlyDictionary<string, int>(
            descriptors.ToDictionary(
                descriptor => descriptor.TableKey,
                descriptor => descriptor.RowCount,
                StringComparer.Ordinal));
    }

    /// <summary>Gets the generated schema version attached to this snapshot.</summary>
    public string SchemaVersion { get; }

    /// <summary>Gets the generated build id or equivalent generation identity.</summary>
    public string BuildId { get; }

    /// <summary>Gets the UTC time when this snapshot was loaded.</summary>
    public DateTimeOffset LoadedAt { get; }

    /// <summary>Gets descriptors for generated tables in deterministic order.</summary>
    public IReadOnlyList<ConfigTableDescriptor> TableDescriptors { get; }

    /// <summary>Gets a table-key to row-count summary for diagnostics and events.</summary>
    public IReadOnlyDictionary<string, int> TableRowCounts { get; }
}
