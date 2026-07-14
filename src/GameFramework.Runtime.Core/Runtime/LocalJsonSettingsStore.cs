using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# JSON settings persistence store scoped to an injected local storage root.
/// </summary>
public sealed class LocalJsonSettingsStore : ISettingsPersistenceStore
{
    /// <summary>Approved logical Godot root for runtime settings files.</summary>
    public const string GodotUserSettingsRoot = "user://game_framework/";

    /// <summary>Current v1 settings envelope format version.</summary>
    public const int CurrentFormatVersion = 1;

    /// <summary>Stable file name used by the local JSON settings store.</summary>
    public const string SettingsFileName = "settings.json";

    /// <summary>Stable backup file name used for crash recovery.</summary>
    public const string BackupFileName = "settings.bak.json";

    /// <summary>Stable temporary directory name used for replace-oriented writes.</summary>
    public const string TempDirectoryName = "tmp";

    /// <summary>Diagnostic code emitted when a settings file is missing and defaults are used.</summary>
    public const string MissingFileCode = "gf.settings.store.missing_file";

    /// <summary>Diagnostic code emitted when a settings file is not valid JSON.</summary>
    public const string InvalidJsonCode = "gf.settings.store.invalid_json";

    /// <summary>Diagnostic code emitted when a settings envelope shape is invalid.</summary>
    public const string InvalidEnvelopeCode = "gf.settings.store.invalid_envelope";

    /// <summary>Diagnostic code emitted when a settings envelope version is unsupported.</summary>
    public const string UnsupportedFormatVersionCode = "gf.settings.store.unsupported_format_version";

    /// <summary>Diagnostic code emitted when the store cannot read or write settings.</summary>
    public const string IoFailureCode = "gf.settings.store.io_failure";

    /// <summary>Diagnostic code emitted when settings are recovered from the backup file.</summary>
    public const string RecoveredFromBackupCode = "gf.settings.store.recovered_from_backup";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _storageRoot;
    private readonly string _settingsPath;
    private readonly string _backupPath;
    private readonly string _tempRoot;
    private readonly string _diagnosticRoot;
    private readonly string _frameworkVersion;
    private readonly string? _configBuildId;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    /// <summary>Creates a local JSON settings store rooted in an explicit filesystem directory.</summary>
    public LocalJsonSettingsStore(
        string storageRoot,
        string frameworkVersion = "0.1.0",
        string? configBuildId = null,
        string diagnosticRoot = "[test-settings-root]")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(frameworkVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticRoot);

        if (storageRoot.Contains("://", StringComparison.Ordinal))
        {
            throw new ArgumentException("LocalJsonSettingsStore expects an injected filesystem path, not an engine URI.", nameof(storageRoot));
        }

        _storageRoot = Path.GetFullPath(storageRoot.Trim());
        RejectForbiddenStorageRoot(_storageRoot);
        _settingsPath = EnsureInside(_storageRoot, Path.Combine(_storageRoot, SettingsFileName));
        _backupPath = EnsureInside(_storageRoot, Path.Combine(_storageRoot, BackupFileName));
        _tempRoot = EnsureInside(_storageRoot, Path.Combine(_storageRoot, TempDirectoryName));
        _diagnosticRoot = SanitizeDiagnosticRoot(diagnosticRoot);
        _frameworkVersion = frameworkVersion.Trim();
        _configBuildId = string.IsNullOrWhiteSpace(configBuildId) ? null : configBuildId.Trim();
    }

    /// <summary>Creates a store using a caller-provided Godot user path globalizer.</summary>
    public static LocalJsonSettingsStore CreateForGodotUserData(
        Func<string, string> globalizePath,
        string frameworkVersion = "0.1.0",
        string? configBuildId = null)
    {
        ArgumentNullException.ThrowIfNull(globalizePath);
        return new LocalJsonSettingsStore(
            globalizePath(GodotUserSettingsRoot),
            frameworkVersion,
            configBuildId,
            GodotUserSettingsRoot);
    }

    /// <inheritdoc />
    public async Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private async Task<SettingsStoreLoadResult> LoadCoreAsync(CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        if (!File.Exists(_settingsPath))
        {
            var diagnostic = CreateStoreDiagnostic(
                MissingFileCode,
                "Settings file is missing; caller defaults will be used.",
                FrameworkDiagnosticSeverity.Warning,
                "Create settings file",
                "Call SaveAsync after defaults are selected to create the local settings file.");
            if (File.Exists(_backupPath))
            {
                var recovered = await TryReadSettingsFileAsync(_backupPath, started, cancellationToken).ConfigureAwait(false);
                if (recovered.Succeeded)
                {
                    return MarkRecoveredFromBackup(recovered, [diagnostic], started);
                }

                return recovered;
            }

            return new SettingsStoreLoadResult(
                new SettingsLoadResult(
                    SettingsOperationStatus.Succeeded,
                    "Settings file is missing; defaults loaded.",
                    null,
                    ElapsedSince(started),
                    [diagnostic]),
                missingFile: true);
        }

        var primary = await TryReadSettingsFileAsync(_settingsPath, started, cancellationToken).ConfigureAwait(false);
        if (primary.Succeeded || !File.Exists(_backupPath))
        {
            return primary;
        }

        var backup = await TryReadSettingsFileAsync(_backupPath, started, cancellationToken).ConfigureAwait(false);
        return backup.Succeeded
            ? MarkRecoveredFromBackup(backup, primary.Result.Diagnostics, started)
            : primary;
    }

    private async Task<SettingsStoreLoadResult> TryReadSettingsFileAsync(
        string path,
        long started,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            return ReadEnvelope(document.RootElement, ElapsedSince(started));
        }
        catch (FormatException)
        {
            return Failure(
                InvalidEnvelopeCode,
                "Settings file contains a JSON value outside the supported settings range; defaults loaded.",
                "Fix settings envelope",
                "Replace unsupported numeric values with finite JSON-compatible numbers.",
                ElapsedSince(started));
        }
        catch (JsonException)
        {
            return Failure(
                InvalidJsonCode,
                "Settings file contains invalid JSON; defaults loaded.",
                "Fix settings JSON",
                "Replace the invalid settings file with a valid v1 settings envelope or delete it to recreate defaults.",
                ElapsedSince(started));
        }
        catch (Exception ex) when (IsIoException(ex))
        {
            return Failure(
                IoFailureCode,
                "Settings file could not be read; defaults loaded.",
                "Check settings storage",
                "Verify the settings storage directory is readable and isolated from project source folders.",
                ElapsedSince(started));
        }
    }

    /// <inheritdoc />
    public async Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();
        await _ioGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SaveCoreAsync(values, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ioGate.Release();
        }
    }

    private async Task<SettingsSaveResult> SaveCoreAsync(
        IReadOnlyDictionary<string, object?> values,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        string? tempPath = null;

        if (!TryNormalizeValues(values, out var normalizedValues, out var diagnostic))
        {
            return SettingsSaveResult.Failure(
                diagnostic!.Message,
                diagnostic.Code,
                [diagnostic],
                ElapsedSince(started));
        }

        try
        {
            Directory.CreateDirectory(_storageRoot);
            Directory.CreateDirectory(_tempRoot);
            tempPath = EnsureInside(_storageRoot, Path.Combine(_tempRoot, $"settings-{Guid.NewGuid():N}.tmp"));

            var envelope = CreateEnvelope(normalizedValues);
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, envelope, JsonOptions, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_settingsPath))
            {
                if (File.Exists(_backupPath))
                {
                    File.Delete(_backupPath);
                }

                File.Move(_settingsPath, _backupPath);
            }

            File.Move(tempPath, _settingsPath);
            tempPath = null;
            return new SettingsSaveResult(
                SettingsOperationStatus.Succeeded,
                "Settings save completed.",
                null,
                ElapsedSince(started));
        }
        catch (Exception ex) when (IsIoException(ex))
        {
            TryRestorePrimaryFromBackup();
            var ioDiagnostic = CreateStoreDiagnostic(
                IoFailureCode,
                "Settings file could not be written.",
                FrameworkDiagnosticSeverity.Error,
                "Check settings storage",
                "Verify the settings storage directory is writable and isolated from project source folders.");
            return SettingsSaveResult.Failure(
                ioDiagnostic.Message,
                ioDiagnostic.Code,
                [ioDiagnostic],
                ElapsedSince(started));
        }
        finally
        {
            TryDeleteTempFile(tempPath);
        }
    }

    private SettingsStoreLoadResult MarkRecoveredFromBackup(
        SettingsStoreLoadResult backup,
        IReadOnlyList<SettingsValidationDiagnostic> precedingDiagnostics,
        long started)
    {
        var recovery = CreateStoreDiagnostic(
            RecoveredFromBackupCode,
            "Settings were recovered from the backup file.",
            FrameworkDiagnosticSeverity.Warning,
            "Inspect settings storage",
            "Verify the primary settings file and keep the backup until the next successful save.");
        var diagnostics = precedingDiagnostics.Concat(backup.Result.Diagnostics).Append(recovery).ToArray();
        return new SettingsStoreLoadResult(
            new SettingsLoadResult(
                SettingsOperationStatus.Succeeded,
                "Settings loaded from backup.",
                null,
                ElapsedSince(started),
                diagnostics),
            backup.Values,
            backup.FormatVersion,
            backup.FrameworkVersion,
            backup.ConfigBuildId,
            backup.UpdatedAtUtc);
    }

    private void TryRestorePrimaryFromBackup()
    {
        if (File.Exists(_settingsPath) || !File.Exists(_backupPath))
        {
            return;
        }

        try
        {
            File.Copy(_backupPath, _settingsPath, overwrite: false);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private SettingsStoreLoadResult ReadEnvelope(JsonElement root, TimeSpan elapsed)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Failure(
                InvalidEnvelopeCode,
                "Settings file root must be a JSON object; defaults loaded.",
                "Fix settings envelope",
                "Use the v1 settings envelope shape with format_version and values fields.",
                elapsed);
        }

        if (!root.TryGetProperty("format_version", out var formatElement) ||
            !formatElement.TryGetInt32(out var formatVersion))
        {
            return Failure(
                InvalidEnvelopeCode,
                "Settings file is missing a numeric format_version; defaults loaded.",
                "Fix settings envelope",
                "Add format_version: 1 to the settings envelope.",
                elapsed);
        }

        if (formatVersion != CurrentFormatVersion)
        {
            return Failure(
                UnsupportedFormatVersionCode,
                "Settings file format_version is unsupported; defaults loaded.",
                "Migrate settings file",
                "Use a supported v1 settings file or add a tested migration before loading this format.",
                elapsed,
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["format_version"] = formatVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
        }

        if (!root.TryGetProperty("values", out var valuesElement) || valuesElement.ValueKind != JsonValueKind.Object)
        {
            return Failure(
                InvalidEnvelopeCode,
                "Settings file values field must be a JSON object; defaults loaded.",
                "Fix settings values",
                "Store settings under a JSON object named values.",
                elapsed);
        }

        var values = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var member in valuesElement.EnumerateObject())
        {
            var keyResult = SettingsValidation.ValidateKey(member.Name);
            if (!keyResult.Succeeded)
            {
                return Failure(keyResult.FirstDiagnostic!, elapsed);
            }

            var parsedValue = ReadJsonValue(member.Value);
            if (!SettingsValidation.TryNormalizePlainValue(parsedValue, out var normalizedValue, out var valueDiagnostic))
            {
                return Failure(valueDiagnostic!, elapsed);
            }

            values[keyResult.NormalizedKey!] = normalizedValue;
        }

        return new SettingsStoreLoadResult(
            new SettingsLoadResult(
                SettingsOperationStatus.Succeeded,
                "Settings load completed.",
                null,
                elapsed),
            new ReadOnlyDictionary<string, object?>(values),
            formatVersion,
            ReadOptionalString(root, "framework_version"),
            ReadOptionalString(root, "config_build_id"),
            ReadOptionalTimestamp(root, "updated_at_utc"));
    }

    private SortedDictionary<string, object?> CreateEnvelope(IReadOnlyDictionary<string, object?> values)
    {
        var sortedValues = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            sortedValues[key] = value;
        }

        var envelope = new SortedDictionary<string, object?>(StringComparer.Ordinal)
        {
            ["config_build_id"] = _configBuildId,
            ["format_version"] = CurrentFormatVersion,
            ["framework_version"] = _frameworkVersion,
            ["updated_at_utc"] = DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            ["values"] = sortedValues
        };

        if (_configBuildId is null)
        {
            envelope.Remove("config_build_id");
        }

        return envelope;
    }

    private static bool TryNormalizeValues(
        IReadOnlyDictionary<string, object?> values,
        out IReadOnlyDictionary<string, object?> normalizedValues,
        out SettingsValidationDiagnostic? diagnostic)
    {
        var normalized = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            var keyResult = SettingsValidation.ValidateKey(key);
            if (!keyResult.Succeeded)
            {
                normalizedValues = ReadOnlyDictionary<string, object?>.Empty;
                diagnostic = keyResult.FirstDiagnostic;
                return false;
            }

            if (!SettingsValidation.TryNormalizePlainValue(value, out var normalizedValue, out diagnostic))
            {
                normalizedValues = ReadOnlyDictionary<string, object?>.Empty;
                return false;
            }

            normalized[keyResult.NormalizedKey!] = normalizedValue;
        }

        normalizedValues = new ReadOnlyDictionary<string, object?>(normalized);
        diagnostic = null;
        return true;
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

        throw new FormatException("Settings JSON number is outside the supported numeric range.");
    }

    private static string? ReadOptionalString(JsonElement root, string propertyName)
    {
        return root.TryGetProperty(propertyName, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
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

    private SettingsStoreLoadResult Failure(
        string code,
        string message,
        string actionLabel,
        string actionDescription,
        TimeSpan elapsed,
        IReadOnlyDictionary<string, string>? context = null)
    {
        var diagnostic = CreateStoreDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Error,
            actionLabel,
            actionDescription,
            context);
        return Failure(diagnostic, elapsed);
    }

    private static SettingsStoreLoadResult Failure(SettingsValidationDiagnostic diagnostic, TimeSpan elapsed)
    {
        return new SettingsStoreLoadResult(
            SettingsLoadResult.Failure(
                diagnostic.Message,
                diagnostic.Code,
                [diagnostic],
                elapsed));
    }

    private SettingsValidationDiagnostic CreateStoreDiagnostic(
        string code,
        string message,
        FrameworkDiagnosticSeverity severity,
        string actionLabel,
        string actionDescription,
        IReadOnlyDictionary<string, string>? context = null)
    {
        var diagnosticContext = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["settings_file"] = SettingsFileName,
            ["storage_root"] = _diagnosticRoot
        };

        if (context is not null)
        {
            foreach (var pair in context)
            {
                diagnosticContext[pair.Key] = pair.Value;
            }
        }

        return new SettingsValidationDiagnostic(
            code,
            message,
            severity,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction(actionLabel, actionDescription),
            diagnosticContext);
    }

    private static string SanitizeDiagnosticRoot(string diagnosticRoot)
    {
        var trimmed = diagnosticRoot.Trim();
        return trimmed.StartsWith("user://", StringComparison.Ordinal)
            ? trimmed
            : "[test-settings-root]";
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
            throw new ArgumentException("Settings storage paths must stay inside the configured storage root.");
        }

        return normalizedCandidate;
    }

    private static void RejectForbiddenStorageRoot(string storageRoot)
    {
        foreach (var segment in storageRoot.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (IsForbiddenStorageSegment(segment))
            {
                throw new ArgumentException("Settings storage root cannot target project, import, AI, or generated-data folders.", nameof(storageRoot));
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
                throw new ArgumentException("Settings storage root cannot live under the Godot project source tree.", nameof(storageRoot));
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }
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
