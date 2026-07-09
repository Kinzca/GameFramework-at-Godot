using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Local JSON save-slot store for the approved Godot user-data save boundary.
/// </summary>
public sealed class LocalJsonSaveStore : ISavePersistenceStore
{
    /// <summary>Approved logical Godot save root for runtime save files.</summary>
    public const string GodotUserSaveRoot = "user://game_framework/saves/";

    /// <summary>Stable temporary directory name used for replace-oriented writes.</summary>
    public const string TempDirectoryName = "tmp";

    /// <summary>Stable save slot file prefix.</summary>
    public const string SlotFilePrefix = "slot-";

    /// <summary>Stable save slot file extension.</summary>
    public const string SlotFileExtension = ".json";

    /// <summary>Stable save slot backup suffix.</summary>
    public const string BackupFileSuffix = ".bak.json";

    /// <summary>Diagnostic code emitted when a save slot file is missing.</summary>
    public const string MissingSlotCode = "gf.save.store.missing_slot";

    /// <summary>Diagnostic code emitted when a save slot file contains invalid JSON.</summary>
    public const string InvalidJsonCode = "gf.save.store.invalid_json";

    /// <summary>Diagnostic code emitted when a save slot envelope shape is invalid.</summary>
    public const string InvalidEnvelopeCode = "gf.save.store.invalid_envelope";

    /// <summary>Diagnostic code emitted when a save slot format version is unsupported.</summary>
    public const string UnsupportedFormatVersionCode = "gf.save.store.unsupported_format_version";

    /// <summary>Diagnostic code emitted when an older known save slot format is migrated.</summary>
    public const string MigratedFormatVersionCode = "gf.save.store.migrated_format_version";

    /// <summary>Diagnostic code emitted when a corrupt target is recovered from a valid backup.</summary>
    public const string RecoveredFromBackupCode = "gf.save.store.recovered_from_backup";

    /// <summary>Diagnostic code emitted when the store cannot read or write save files.</summary>
    public const string IoFailureCode = "gf.save.store.io_failure";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _storageRoot;
    private readonly string _tempRoot;
    private readonly string _diagnosticRoot;
    private readonly string _frameworkVersion;
    private readonly string? _configBuildId;

    /// <summary>Creates a local JSON save store rooted in an explicit filesystem directory.</summary>
    public LocalJsonSaveStore(
        string storageRoot,
        string frameworkVersion = "0.1.0",
        string? configBuildId = null,
        string diagnosticRoot = "[test-save-root]")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(frameworkVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticRoot);

        if (storageRoot.Contains("://", StringComparison.Ordinal))
        {
            throw new ArgumentException("LocalJsonSaveStore expects an injected filesystem path, not an engine URI.", nameof(storageRoot));
        }

        _storageRoot = Path.GetFullPath(storageRoot.Trim());
        RejectForbiddenStorageRoot(_storageRoot);
        _tempRoot = EnsureInside(SaveBaseRoot(_storageRoot), Path.Combine(SaveBaseRoot(_storageRoot), TempDirectoryName));
        _diagnosticRoot = SanitizeDiagnosticRoot(diagnosticRoot);
        _frameworkVersion = frameworkVersion.Trim();
        _configBuildId = string.IsNullOrWhiteSpace(configBuildId) ? null : configBuildId.Trim();
    }

    /// <summary>Creates a store using a caller-provided Godot user path globalizer.</summary>
    public static LocalJsonSaveStore CreateForGodotUserData(
        Func<string, string> globalizePath,
        string frameworkVersion = "0.1.0",
        string? configBuildId = null)
    {
        ArgumentNullException.ThrowIfNull(globalizePath);
        var filesystemRoot = globalizePath(GodotUserSaveRoot);
        return new LocalJsonSaveStore(
            filesystemRoot,
            frameworkVersion,
            configBuildId,
            GodotUserSaveRoot);
    }

    /// <summary>Gets the deterministic save file name for a slot id.</summary>
    public static string GetSlotFileName(string slotId)
    {
        return SlotFilePrefix + SaveValidation.NormalizeSlotIdOrThrow(slotId) + SlotFileExtension;
    }

    /// <summary>Gets the deterministic backup file name for a slot id.</summary>
    public static string GetBackupFileName(string slotId)
    {
        return SlotFilePrefix + SaveValidation.NormalizeSlotIdOrThrow(slotId) + BackupFileSuffix;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SaveSlotInfo>> ListSlotsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Directory.Exists(_storageRoot))
        {
            return Array.Empty<SaveSlotInfo>();
        }

        var slots = new List<SaveSlotInfo>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var slotId in EnumerateCandidateSlotIds())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(slotId))
            {
                continue;
            }

            var result = await LoadSlotAsync(slotId, cancellationToken).ConfigureAwait(false);
            if (result.Succeeded && result.Document is not null)
            {
                slots.Add(result.Document.ToInfo());
            }
        }

        return slots
            .OrderByDescending(slot => slot.UpdatedAtUtc)
            .ThenBy(slot => slot.SlotId, StringComparer.Ordinal)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<SaveStoreLoadResult> LoadSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var normalized = SaveValidation.NormalizeSlotIdOrThrow(slotId);
        var targetPath = SlotPath(normalized);
        var backupPath = BackupPath(normalized);

        if (!File.Exists(targetPath))
        {
            var missing = MissingSlotDiagnostic(normalized);
            if (File.Exists(backupPath))
            {
                return await LoadFromBackupAsync(backupPath, normalized, started, [missing], cancellationToken).ConfigureAwait(false);
            }

            return MissingSlotResult(started, missing);
        }

        var target = await TryReadSlotAsync(targetPath, normalized, cancellationToken).ConfigureAwait(false);
        if (target.Document is not null)
        {
            return new SaveStoreLoadResult(
                SaveOperationStatus.Succeeded,
                target.Diagnostics.Count == 0 ? "Save slot loaded." : "Save slot loaded with store diagnostics.",
                null,
                ElapsedSince(started),
                target.Document,
                target.Diagnostics);
        }

        if (File.Exists(backupPath))
        {
            return await LoadFromBackupAsync(backupPath, normalized, started, target.Diagnostics, cancellationToken).ConfigureAwait(false);
        }

        return new SaveStoreLoadResult(
            SaveOperationStatus.StoreFailed,
            "Save slot could not be loaded.",
            target.Diagnostics.FirstOrDefault()?.Code ?? InvalidEnvelopeCode,
            ElapsedSince(started),
            Diagnostics: target.Diagnostics);
    }

    /// <inheritdoc />
    public async Task<SaveStoreWriteResult> WriteSlotAsync(SaveSlotDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        string? tempPath = null;
        var targetPath = SlotPath(document.SlotId);
        var backupPath = BackupPath(document.SlotId);

        try
        {
            Directory.CreateDirectory(_storageRoot);
            Directory.CreateDirectory(_tempRoot);
            tempPath = EnsureInside(_tempRoot, Path.Combine(_tempRoot, $"save-{document.SlotId}-{Guid.NewGuid():N}.tmp"));

            var envelope = CreateEnvelope(document);
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, envelope, JsonOptions, cancellationToken).ConfigureAwait(false);
            }

            if (File.Exists(targetPath))
            {
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Move(targetPath, backupPath);
            }

            File.Move(tempPath, targetPath);
            tempPath = null;
            return new SaveStoreWriteResult(
                SaveOperationStatus.Succeeded,
                "Save slot written.",
                null,
                ElapsedSince(started),
                document.ToInfo());
        }
        catch (Exception ex) when (IsIoException(ex))
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Error,
                IoFailureCode,
                "Save slot file could not be written.",
                ("slot_id", document.SlotId),
                ("save_root", _diagnosticRoot),
                ("slot_file", GetSlotFileName(document.SlotId)),
                ("exception_type", ex.GetType().Name));
            return new SaveStoreWriteResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                ElapsedSince(started),
                Diagnostics: [diagnostic]);
        }
        finally
        {
            TryDeleteTempFile(tempPath);
        }
    }

    /// <inheritdoc />
    public Task<SaveStoreDeleteResult> DeleteSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        var normalized = SaveValidation.NormalizeSlotIdOrThrow(slotId);
        var targetPath = SlotPath(normalized);
        var backupPath = BackupPath(normalized);

        try
        {
            var deleted = false;
            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
                deleted = true;
            }

            if (File.Exists(backupPath))
            {
                File.Delete(backupPath);
                deleted = true;
            }

            return Task.FromResult(new SaveStoreDeleteResult(
                deleted ? SaveOperationStatus.Succeeded : SaveOperationStatus.MissingSlot,
                deleted ? "Save slot deleted." : "Save slot is missing.",
                deleted ? null : MissingSlotCode,
                ElapsedSince(started),
                deleted));
        }
        catch (Exception ex) when (IsIoException(ex))
        {
            var diagnostic = Diagnostic(
                FrameworkDiagnosticSeverity.Error,
                IoFailureCode,
                "Save slot file could not be deleted.",
                ("slot_id", normalized),
                ("save_root", _diagnosticRoot),
                ("slot_file", GetSlotFileName(normalized)),
                ("exception_type", ex.GetType().Name));
            return Task.FromResult(new SaveStoreDeleteResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                ElapsedSince(started),
                Deleted: false,
                Diagnostics: [diagnostic]));
        }
    }

    private async Task<(SaveSlotDocument? Document, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics)> TryReadSlotAsync(
        string path,
        string expectedSlotId,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return ReadEnvelope(document.RootElement, expectedSlotId);
        }
        catch (FormatException)
        {
            return Failure(InvalidEnvelopeCode, "Save slot contains a JSON value outside the supported range.", expectedSlotId);
        }
        catch (JsonException)
        {
            return Failure(InvalidJsonCode, "Save slot contains invalid JSON.", expectedSlotId);
        }
        catch (Exception ex) when (IsIoException(ex))
        {
            return Failure(IoFailureCode, "Save slot file could not be read.", expectedSlotId, ("exception_type", ex.GetType().Name));
        }
        catch (ArgumentException)
        {
            return Failure(InvalidEnvelopeCode, "Save slot envelope contains invalid payload values.", expectedSlotId);
        }
    }

    private (SaveSlotDocument? Document, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics) ReadEnvelope(
        JsonElement root,
        string expectedSlotId)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Failure(InvalidEnvelopeCode, "Save slot root must be a JSON object.", expectedSlotId);
        }

        if (!root.TryGetProperty("format_version", out var formatElement) ||
            !formatElement.TryGetInt32(out var formatVersion))
        {
            return Failure(InvalidEnvelopeCode, "Save slot is missing a numeric format_version.", expectedSlotId);
        }

        if (formatVersion > SaveSlotDocument.CurrentFormatVersion)
        {
            return Failure(
                UnsupportedFormatVersionCode,
                "Save slot format_version is newer than this framework supports.",
                expectedSlotId,
                ("format_version", formatVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        if (formatVersion == 0)
        {
            return ReadVersionZeroEnvelope(root, expectedSlotId);
        }

        if (formatVersion != SaveSlotDocument.CurrentFormatVersion)
        {
            return Failure(
                UnsupportedFormatVersionCode,
                "Save slot format_version is unsupported.",
                expectedSlotId,
                ("format_version", formatVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        if (!TryReadRequiredString(root, "slot_id", out var slotId) ||
            !string.Equals(slotId, expectedSlotId, StringComparison.Ordinal))
        {
            return Failure(InvalidEnvelopeCode, "Save slot id is missing or does not match the requested slot.", expectedSlotId);
        }

        if (!TryReadRequiredString(root, "display_name", out var displayName) ||
            !TryReadRequiredTimestamp(root, "created_at_utc", out var createdAtUtc) ||
            !TryReadRequiredTimestamp(root, "updated_at_utc", out var updatedAtUtc))
        {
            return Failure(InvalidEnvelopeCode, "Save slot metadata is incomplete.", expectedSlotId);
        }

        var modules = ReadModules(root, allowMissing: false);
        if (modules is null)
        {
            return Failure(InvalidEnvelopeCode, "Save slot modules field is invalid.", expectedSlotId);
        }

        var saveDocument = new SaveSlotDocument(
            slotId!,
            displayName!,
            createdAtUtc,
            updatedAtUtc,
            modules,
            frameworkVersion: ReadOptionalString(root, "framework_version") ?? _frameworkVersion,
            configBuildId: ReadOptionalString(root, "config_build_id"));

        return (saveDocument, Array.Empty<FrameworkDiagnosticRecord>());
    }

    private (SaveSlotDocument? Document, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics) ReadVersionZeroEnvelope(
        JsonElement root,
        string expectedSlotId)
    {
        var displayName = ReadOptionalString(root, "display_name") ?? expectedSlotId;
        var now = DateTimeOffset.UtcNow;
        var modules = ReadModules(root, allowMissing: true);
        if (modules is null)
        {
            return Failure(InvalidEnvelopeCode, "Save slot v0 modules field is invalid.", expectedSlotId);
        }

        var migrated = new SaveSlotDocument(
            expectedSlotId,
            displayName,
            ReadOptionalTimestamp(root, "created_at_utc") ?? now,
            ReadOptionalTimestamp(root, "updated_at_utc") ?? now,
            modules,
            frameworkVersion: _frameworkVersion,
            configBuildId: ReadOptionalString(root, "config_build_id") ?? _configBuildId);
        var diagnostic = Diagnostic(
            FrameworkDiagnosticSeverity.Info,
            MigratedFormatVersionCode,
            "Save slot migrated from v0 envelope.",
            ("slot_id", expectedSlotId),
            ("save_root", _diagnosticRoot),
            ("from_format_version", "0"),
            ("to_format_version", SaveSlotDocument.CurrentFormatVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return (migrated, [diagnostic]);
    }

    private IReadOnlyDictionary<string, SavePayload>? ReadModules(JsonElement root, bool allowMissing)
    {
        if (!root.TryGetProperty("modules", out var modulesElement))
        {
            return allowMissing ? new Dictionary<string, SavePayload>(StringComparer.Ordinal) : null;
        }

        if (modulesElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var modules = new SortedDictionary<string, SavePayload>(StringComparer.Ordinal);
        foreach (var moduleMember in modulesElement.EnumerateObject())
        {
            if (moduleMember.Value.ValueKind != JsonValueKind.Object ||
                !moduleMember.Value.TryGetProperty("payload_version", out var payloadVersionElement) ||
                !payloadVersionElement.TryGetInt32(out var payloadVersion))
            {
                return null;
            }

            var values = new SortedDictionary<string, object?>(StringComparer.Ordinal);
            if (moduleMember.Value.TryGetProperty("values", out var valuesElement))
            {
                if (valuesElement.ValueKind != JsonValueKind.Object)
                {
                    return null;
                }

                foreach (var valueMember in valuesElement.EnumerateObject())
                {
                    values[valueMember.Name] = ReadJsonValue(valueMember.Value);
                }
            }

            modules[moduleMember.Name] = new SavePayload(moduleMember.Name, payloadVersion, values);
        }

        return new ReadOnlyDictionary<string, SavePayload>(modules);
    }

    private async Task<SaveStoreLoadResult> LoadFromBackupAsync(
        string backupPath,
        string slotId,
        long started,
        IReadOnlyList<FrameworkDiagnosticRecord> targetDiagnostics,
        CancellationToken cancellationToken)
    {
        var backup = await TryReadSlotAsync(backupPath, slotId, cancellationToken).ConfigureAwait(false);
        if (backup.Document is not null)
        {
            var recovered = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                RecoveredFromBackupCode,
                "Save slot recovered from backup.",
                ("slot_id", slotId),
                ("save_root", _diagnosticRoot),
                ("slot_file", GetSlotFileName(slotId)),
                ("backup_file", GetBackupFileName(slotId)));
            return new SaveStoreLoadResult(
                SaveOperationStatus.Succeeded,
                "Save slot recovered from backup.",
                null,
                ElapsedSince(started),
                backup.Document,
                targetDiagnostics.Concat(backup.Diagnostics).Append(recovered).ToArray());
        }

        return new SaveStoreLoadResult(
            SaveOperationStatus.StoreFailed,
            "Save slot and backup could not be loaded.",
            targetDiagnostics.FirstOrDefault()?.Code ?? backup.Diagnostics.FirstOrDefault()?.Code ?? InvalidEnvelopeCode,
            ElapsedSince(started),
            Diagnostics: targetDiagnostics.Concat(backup.Diagnostics).ToArray());
    }

    private SaveStoreLoadResult MissingSlotResult(long started, FrameworkDiagnosticRecord missing)
    {
        return new SaveStoreLoadResult(
            SaveOperationStatus.MissingSlot,
            "Save slot is missing.",
            missing.Code,
            ElapsedSince(started),
            Diagnostics: [missing]);
    }

    private FrameworkDiagnosticRecord MissingSlotDiagnostic(string slotId)
    {
        return Diagnostic(
            FrameworkDiagnosticSeverity.Warning,
            MissingSlotCode,
            "Save slot file is missing.",
            ("slot_id", slotId),
            ("save_root", _diagnosticRoot),
            ("slot_file", GetSlotFileName(slotId)));
    }

    private SortedDictionary<string, object?> CreateEnvelope(SaveSlotDocument document)
    {
        var modules = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (moduleId, payload) in document.Modules.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            modules[moduleId] = new SortedDictionary<string, object?>(StringComparer.Ordinal)
            {
                ["module_id"] = payload.ModuleId,
                ["payload_version"] = payload.PayloadVersion,
                ["values"] = SortPlainValues(payload.Values)
            };
        }

        var envelope = new SortedDictionary<string, object?>(StringComparer.Ordinal)
        {
            ["config_build_id"] = document.ConfigBuildId ?? _configBuildId,
            ["created_at_utc"] = document.CreatedAtUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            ["display_name"] = document.DisplayName,
            ["format_version"] = SaveSlotDocument.CurrentFormatVersion,
            ["framework_version"] = _frameworkVersion,
            ["modules"] = modules,
            ["slot_id"] = document.SlotId,
            ["updated_at_utc"] = document.UpdatedAtUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
        };

        if (envelope["config_build_id"] is null)
        {
            envelope.Remove("config_build_id");
        }

        return envelope;
    }

    private static SortedDictionary<string, object?> SortPlainValues(IReadOnlyDictionary<string, object?> values)
    {
        var sorted = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            sorted[key] = SortPlainValue(value);
        }

        return sorted;
    }

    private static object? SortPlainValue(object? value)
    {
        return value switch
        {
            IReadOnlyDictionary<string, object?> dictionary => SortPlainValues(dictionary),
            IReadOnlyList<object?> list => list.Select(SortPlainValue).ToArray(),
            _ => value
        };
    }

    private static object? ReadJsonValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => ReadJsonObject(element),
            JsonValueKind.Array => ReadJsonArray(element),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => ReadJsonNumber(element),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => null
        };
    }

    private static IReadOnlyDictionary<string, object?> ReadJsonObject(JsonElement element)
    {
        var values = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var member in element.EnumerateObject())
        {
            values[member.Name] = ReadJsonValue(member.Value);
        }

        return new ReadOnlyDictionary<string, object?>(values);
    }

    private static IReadOnlyList<object?> ReadJsonArray(JsonElement element)
    {
        var values = new List<object?>();
        foreach (var item in element.EnumerateArray())
        {
            values.Add(ReadJsonValue(item));
        }

        return Array.AsReadOnly(values.ToArray());
    }

    private static object ReadJsonNumber(JsonElement element)
    {
        if (element.TryGetInt32(out var intValue))
        {
            return intValue;
        }

        if (element.TryGetInt64(out var longValue))
        {
            return longValue;
        }

        if (element.TryGetDouble(out var doubleValue) && double.IsFinite(doubleValue))
        {
            return doubleValue;
        }

        throw new FormatException("Save JSON number is outside the supported numeric range.");
    }

    private static bool TryReadRequiredString(JsonElement root, string propertyName, out string? value)
    {
        value = ReadOptionalString(root, propertyName);
        return !string.IsNullOrWhiteSpace(value);
    }

    private static string? ReadOptionalString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
    }

    private static bool TryReadRequiredTimestamp(JsonElement root, string propertyName, out DateTimeOffset timestamp)
    {
        var value = ReadOptionalTimestamp(root, propertyName);
        timestamp = value ?? default;
        return value is not null;
    }

    private static DateTimeOffset? ReadOptionalTimestamp(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            element.GetString(),
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal,
            out var timestamp)
            ? timestamp.ToUniversalTime()
            : null;
    }

    private (SaveSlotDocument? Document, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics) Failure(
        string code,
        string message,
        string slotId,
        params (string Key, string Value)[] context)
    {
        var mergedContext = new List<(string Key, string Value)>
        {
            ("slot_id", slotId),
            ("save_root", _diagnosticRoot)
        };
        mergedContext.AddRange(context);
        return (null, [Diagnostic(FrameworkDiagnosticSeverity.Error, code, message, mergedContext.ToArray())]);
    }

    private FrameworkDiagnosticRecord Diagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        params (string Key, string Value)[] context)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-SAVE",
            "Save file store diagnostic",
            message,
            [
                new FrameworkDiagnosticAction(
                    "Inspect save file store",
                    "Verify save slot id, local save root, temp write flow, backup recovery, and migration policy.",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md")
            ],
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            ["ADR-0008", "ADR-0016"],
            ["TR-systems-index-009"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private string SlotPath(string slotId)
    {
        return EnsureInside(_storageRoot, Path.Combine(_storageRoot, GetSlotFileName(slotId)));
    }

    private string BackupPath(string slotId)
    {
        return EnsureInside(_storageRoot, Path.Combine(_storageRoot, GetBackupFileName(slotId)));
    }

    private IEnumerable<string> EnumerateCandidateSlotIds()
    {
        foreach (var filePath in Directory.EnumerateFiles(_storageRoot, SlotFilePrefix + "*" + SlotFileExtension))
        {
            var slotId = filePath.EndsWith(BackupFileSuffix, StringComparison.Ordinal)
                ? SlotIdFromBackupFileName(filePath)
                : SlotIdFromFileName(filePath);
            if (slotId is not null)
            {
                yield return slotId;
            }
        }
    }

    private static string? SlotIdFromFileName(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        if (!fileName.StartsWith(SlotFilePrefix, StringComparison.Ordinal) ||
            !fileName.EndsWith(SlotFileExtension, StringComparison.Ordinal) ||
            fileName.EndsWith(BackupFileSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        var slotId = fileName[SlotFilePrefix.Length..^SlotFileExtension.Length];
        return SaveValidation.TryNormalizeSlotId(slotId, out var normalized) ? normalized : null;
    }

    private static string? SlotIdFromBackupFileName(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        if (!fileName.StartsWith(SlotFilePrefix, StringComparison.Ordinal) ||
            !fileName.EndsWith(BackupFileSuffix, StringComparison.Ordinal))
        {
            return null;
        }

        var slotId = fileName[SlotFilePrefix.Length..^BackupFileSuffix.Length];
        return SaveValidation.TryNormalizeSlotId(slotId, out var normalized) ? normalized : null;
    }

    private static string SaveBaseRoot(string storageRoot)
    {
        var directory = new DirectoryInfo(storageRoot);
        return directory.Name.Equals("saves", StringComparison.OrdinalIgnoreCase) && directory.Parent is not null
            ? directory.Parent.FullName
            : storageRoot;
    }

    private static string EnsureInside(string root, string candidate)
    {
        var normalizedRoot = Path.GetFullPath(root);
        var normalizedCandidate = Path.GetFullPath(candidate);
        var rootWithSeparator = normalizedRoot.EndsWith(Path.DirectorySeparatorChar)
            ? normalizedRoot
            : normalizedRoot + Path.DirectorySeparatorChar;

        if (!normalizedCandidate.Equals(normalizedRoot, StringComparison.Ordinal) &&
            !normalizedCandidate.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            throw new ArgumentException("Save storage paths must stay inside the configured storage root.");
        }

        return normalizedCandidate;
    }

    private static void RejectForbiddenStorageRoot(string storageRoot)
    {
        foreach (var segment in storageRoot.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (IsForbiddenStorageSegment(segment))
            {
                throw new ArgumentException("Save storage root cannot target project, import, AI, or generated-data folders.", nameof(storageRoot));
            }
        }

        RejectProjectSourceStorageRoot(storageRoot);
    }

    private static bool IsForbiddenStorageSegment(string segment)
    {
        return segment.Equals(".godot", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals("ccgs-data", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".ccgs-core", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".ccgs-upstream", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".agents", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".claude", StringComparison.OrdinalIgnoreCase) ||
            segment.Equals(".codex", StringComparison.OrdinalIgnoreCase);
    }

    private static void RejectProjectSourceStorageRoot(string storageRoot)
    {
        var current = Path.GetFullPath(storageRoot);
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (File.Exists(Path.Combine(current, "project.godot")))
            {
                throw new ArgumentException("Save storage root cannot live under the Godot project source tree.", nameof(storageRoot));
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }
    }

    private static string SanitizeDiagnosticRoot(string diagnosticRoot)
    {
        var trimmed = diagnosticRoot.Trim();
        return trimmed.StartsWith("user://", StringComparison.Ordinal) ? trimmed : "[test-save-root]";
    }

    private static TimeSpan ElapsedSince(long started)
    {
        return Stopwatch.GetElapsedTime(started);
    }

    private static bool IsIoException(Exception exception)
    {
        return exception is IOException or UnauthorizedAccessException or System.Security.SecurityException;
    }

    private static void TryDeleteTempFile(string? tempPath)
    {
        if (string.IsNullOrWhiteSpace(tempPath) || !File.Exists(tempPath))
        {
            return;
        }

        try
        {
            File.Delete(tempPath);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
