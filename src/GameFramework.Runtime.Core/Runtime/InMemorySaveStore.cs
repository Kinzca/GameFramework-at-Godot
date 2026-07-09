using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// In-memory save persistence store used by Core boot, tests, and projects before a file store is injected.
/// </summary>
public sealed class InMemorySaveStore : ISavePersistenceStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, SaveSlotDocument> _documents = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IReadOnlyList<SaveSlotInfo>> ListSlotsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            return Task.FromResult<IReadOnlyList<SaveSlotInfo>>(
                _documents.Values
                    .Select(document => document.ToInfo())
                    .OrderByDescending(slot => slot.UpdatedAtUtc)
                    .ThenBy(slot => slot.SlotId, StringComparer.Ordinal)
                    .ToArray());
        }
    }

    /// <inheritdoc />
    public Task<SaveStoreLoadResult> LoadSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var normalized = SaveValidation.NormalizeSlotIdOrThrow(slotId);

        lock (_sync)
        {
            if (!_documents.TryGetValue(normalized, out var document))
            {
                return Task.FromResult(new SaveStoreLoadResult(
                    SaveOperationStatus.MissingSlot,
                    "Save slot is missing.",
                    "gf.save.store.missing_slot",
                    Stopwatch.GetElapsedTime(started)));
            }

            return Task.FromResult(new SaveStoreLoadResult(
                SaveOperationStatus.Succeeded,
                "Save slot loaded.",
                null,
                Stopwatch.GetElapsedTime(started),
                document));
        }
    }

    /// <inheritdoc />
    public Task<SaveStoreWriteResult> WriteSlotAsync(SaveSlotDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();

        lock (_sync)
        {
            _documents[document.SlotId] = document;
        }

        return Task.FromResult(new SaveStoreWriteResult(
            SaveOperationStatus.Succeeded,
            "Save slot written.",
            null,
            Stopwatch.GetElapsedTime(started),
            document.ToInfo()));
    }

    /// <inheritdoc />
    public Task<SaveStoreDeleteResult> DeleteSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var normalized = SaveValidation.NormalizeSlotIdOrThrow(slotId);

        bool deleted;
        lock (_sync)
        {
            deleted = _documents.Remove(normalized);
        }

        return Task.FromResult(new SaveStoreDeleteResult(
            deleted ? SaveOperationStatus.Succeeded : SaveOperationStatus.MissingSlot,
            deleted ? "Save slot deleted." : "Save slot is missing.",
            deleted ? null : "gf.save.store.missing_slot",
            Stopwatch.GetElapsedTime(started),
            deleted));
    }
}
