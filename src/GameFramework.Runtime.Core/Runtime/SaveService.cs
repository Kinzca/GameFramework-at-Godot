using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core save-slot service that coordinates registered providers through a replaceable store.
/// </summary>
public sealed class SaveService : ISaveService, IDiagnosticReporter
{
    /// <summary>Stable diagnostic code for duplicate provider registration.</summary>
    public const string DuplicateProviderCode = "gf.save.provider.duplicate";

    /// <summary>Stable diagnostic code for provider capture failure.</summary>
    public const string ProviderCaptureFailedCode = "gf.save.provider.capture_failed";

    /// <summary>Stable diagnostic code for provider restore failure.</summary>
    public const string ProviderRestoreFailedCode = "gf.save.provider.restore_failed";

    /// <summary>Stable diagnostic code for unknown module payloads.</summary>
    public const string UnknownModulePayloadCode = "gf.save.slot.unknown_module";

    /// <summary>Stable diagnostic code for store exceptions.</summary>
    public const string StoreExceptionCode = "gf.save.store.exception";

    private readonly object _sync = new();
    private readonly ISavePersistenceStore _store;
    private readonly Dictionary<string, ISaveDataProvider> _providers = new(StringComparer.Ordinal);
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private bool _ready;
    private bool _reporterRegistered;
    private int _knownSlotCount;
    private SaveOperationStatus? _lastListStatus;
    private SaveOperationStatus? _lastWriteStatus;
    private SaveOperationStatus? _lastLoadStatus;
    private SaveOperationStatus? _lastDeleteStatus;
    private string? _lastErrorCode;

    /// <summary>Creates an in-memory save service.</summary>
    public SaveService()
        : this(new InMemorySaveStore())
    {
    }

    /// <summary>Creates a save service backed by a replaceable persistence store.</summary>
    public SaveService(ISavePersistenceStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <inheritdoc />
    public string ServiceName => "GF-SAVE";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IConfigService), typeof(IResourceService)];

    /// <inheritdoc />
    public string ReporterId => "gf.save.health";

    /// <inheritdoc />
    public string SystemId => "GF-SAVE";

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.Get<IEventBus>();
        RegisterReporter(context.Diagnostics);

        lock (_sync)
        {
            _ready = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _ready = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public SaveHealthSnapshot GetHealthSnapshot()
    {
        lock (_sync)
        {
            return new SaveHealthSnapshot(
                _ready,
                UsesPersistenceStore: true,
                _providers.Count,
                _knownSlotCount,
                _lastListStatus,
                _lastWriteStatus,
                _lastLoadStatus,
                _lastDeleteStatus,
                _lastErrorCode);
        }
    }

    /// <inheritdoc />
    public void RegisterProvider(ISaveDataProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var moduleId = SaveValidation.NormalizeModuleIdOrThrow(provider.ModuleId);

        lock (_sync)
        {
            if (_providers.ContainsKey(moduleId))
            {
                Report(
                    FrameworkDiagnosticSeverity.Warning,
                    DuplicateProviderCode,
                    "Duplicate save provider",
                    "A save provider with the same module id is already registered.",
                    ("module_id", moduleId));
                throw new InvalidOperationException($"Save provider already registered: {moduleId}");
            }

            _providers.Add(moduleId, provider);
        }
    }

    /// <inheritdoc />
    public async Task<SaveSlotListResult> ListSlotsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();

        try
        {
            var slots = await _store.ListSlotsAsync(cancellationToken).ConfigureAwait(false);
            CaptureList(SaveOperationStatus.Succeeded, slots.Count, null);
            return new SaveSlotListResult(
                SaveOperationStatus.Succeeded,
                "Save slots listed.",
                null,
                Stopwatch.GetElapsedTime(started),
                slots);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = StoreException("Save slot listing threw an exception.", ex);
            CaptureList(SaveOperationStatus.StoreFailed, 0, diagnostic.Code);
            return new SaveSlotListResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [diagnostic]);
        }
    }

    /// <inheritdoc />
    public async Task<SaveSlotWriteResult> SaveSlotAsync(
        string slotId,
        SaveSlotWriteOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        if (!SaveValidation.TryNormalizeSlotId(slotId, out var normalizedSlotId))
        {
            var invalid = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.save.slot.invalid_id",
                "Invalid save slot id",
                "Save slot id must be a stable lowercase id without paths.",
                ("slot_id", Safe(slotId)));
            Report(invalid);
            CaptureWrite(SaveOperationStatus.InvalidSlotId, invalid.Code);
            return new SaveSlotWriteResult(
                SaveOperationStatus.InvalidSlotId,
                invalid.Message,
                invalid.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [invalid]);
        }

        var capture = await CaptureProvidersAsync(normalizedSlotId, cancellationToken).ConfigureAwait(false);
        if (capture.Diagnostics.Count > 0)
        {
            CaptureWrite(SaveOperationStatus.ProviderFailed, capture.Diagnostics[0].Code);
            return new SaveSlotWriteResult(
                SaveOperationStatus.ProviderFailed,
                "Save slot capture failed.",
                capture.Diagnostics[0].Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: capture.Diagnostics);
        }

        SaveStoreLoadResult existing;
        try
        {
            existing = await _store.LoadSlotAsync(normalizedSlotId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = StoreException("Save slot metadata load threw before write.", ex);
            CaptureWrite(SaveOperationStatus.StoreFailed, diagnostic.Code);
            return new SaveSlotWriteResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [diagnostic]);
        }

        if (existing.Status == SaveOperationStatus.StoreFailed)
        {
            Report(existing.Diagnostics);
            CaptureWrite(SaveOperationStatus.StoreFailed, existing.ErrorCode);
            return new SaveSlotWriteResult(
                SaveOperationStatus.StoreFailed,
                existing.Message,
                existing.ErrorCode,
                Stopwatch.GetElapsedTime(started),
                diagnostics: existing.Diagnostics);
        }

        var modules = MergeCapturedModulesWithPreservedPayloads(existing.Document, capture.Modules);
        var now = DateTimeOffset.UtcNow;
        var document = new SaveSlotDocument(
            normalizedSlotId,
            string.IsNullOrWhiteSpace(options?.DisplayName)
                ? existing.Document?.DisplayName ?? normalizedSlotId
                : options.DisplayName!,
            existing.Document?.CreatedAtUtc ?? now,
            now,
            modules,
            configBuildId: options?.ConfigBuildId);

        try
        {
            var storeResult = await _store.WriteSlotAsync(document, cancellationToken).ConfigureAwait(false);
            Report(storeResult.Diagnostics);
            CaptureWrite(storeResult.Status, storeResult.ErrorCode);
            _eventBus?.Publish(new SaveSlotWrittenEvent(normalizedSlotId, storeResult.Status, document.Modules.Count));
            return new SaveSlotWriteResult(
                storeResult.Status,
                storeResult.Message,
                storeResult.ErrorCode,
                Stopwatch.GetElapsedTime(started),
                storeResult.Slot,
                storeResult.Diagnostics);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = StoreException("Save slot write threw an exception.", ex);
            CaptureWrite(SaveOperationStatus.StoreFailed, diagnostic.Code);
            _eventBus?.Publish(new SaveSlotWrittenEvent(normalizedSlotId, SaveOperationStatus.StoreFailed, document.Modules.Count));
            return new SaveSlotWriteResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [diagnostic]);
        }
    }

    /// <inheritdoc />
    public async Task<SaveSlotLoadResult> LoadSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        if (!SaveValidation.TryNormalizeSlotId(slotId, out var normalizedSlotId))
        {
            var invalid = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.save.slot.invalid_id",
                "Invalid save slot id",
                "Save slot id must be a stable lowercase id without paths.",
                ("slot_id", Safe(slotId)));
            Report(invalid);
            CaptureLoad(SaveOperationStatus.InvalidSlotId, invalid.Code);
            return new SaveSlotLoadResult(
                SaveOperationStatus.InvalidSlotId,
                invalid.Message,
                invalid.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [invalid]);
        }

        SaveStoreLoadResult storeResult;
        try
        {
            storeResult = await _store.LoadSlotAsync(normalizedSlotId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = StoreException("Save slot load threw an exception.", ex);
            CaptureLoad(SaveOperationStatus.StoreFailed, diagnostic.Code);
            _eventBus?.Publish(new SaveSlotLoadFailedEvent(normalizedSlotId, SaveOperationStatus.StoreFailed, diagnostic.Code));
            return new SaveSlotLoadResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                diagnostics: [diagnostic]);
        }

        if (!storeResult.Succeeded || storeResult.Document is null)
        {
            Report(storeResult.Diagnostics);
            CaptureLoad(storeResult.Status, storeResult.ErrorCode);
            _eventBus?.Publish(new SaveSlotLoadFailedEvent(
                normalizedSlotId,
                storeResult.Status,
                storeResult.ErrorCode ?? "gf.save.slot.load_failed"));
            return new SaveSlotLoadResult(
                storeResult.Status,
                storeResult.Message,
                storeResult.ErrorCode,
                Stopwatch.GetElapsedTime(started),
                diagnostics: storeResult.Diagnostics);
        }

        Report(storeResult.Diagnostics);
        var restore = await RestoreProvidersAsync(storeResult.Document, cancellationToken).ConfigureAwait(false);
        var status = restore.Diagnostics.Count == 0 ? SaveOperationStatus.Succeeded : SaveOperationStatus.Partial;
        var errorCode = restore.Diagnostics.Count == 0 ? null : restore.Diagnostics[0].Code;
        var diagnostics = storeResult.Diagnostics.Concat(restore.Diagnostics).ToArray();
        CaptureLoad(status, errorCode);
        _eventBus?.Publish(new SaveSlotLoadedEvent(normalizedSlotId, status, restore.RestoredModuleIds.Count));
        Report(restore.Diagnostics);

        return new SaveSlotLoadResult(
            status,
            status == SaveOperationStatus.Succeeded ? "Save slot loaded." : "Save slot loaded with provider warnings.",
            errorCode,
            Stopwatch.GetElapsedTime(started),
            storeResult.Document,
            restore.RestoredModuleIds,
            restore.UnknownModuleIds,
            diagnostics);
    }

    /// <inheritdoc />
    public async Task<SaveSlotDeleteResult> DeleteSlotAsync(string slotId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var started = Stopwatch.GetTimestamp();
        if (!SaveValidation.TryNormalizeSlotId(slotId, out var normalizedSlotId))
        {
            var invalid = Diagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.save.slot.invalid_id",
                "Invalid save slot id",
                "Save slot id must be a stable lowercase id without paths.",
                ("slot_id", Safe(slotId)));
            Report(invalid);
            CaptureDelete(SaveOperationStatus.InvalidSlotId, invalid.Code);
            return new SaveSlotDeleteResult(
                SaveOperationStatus.InvalidSlotId,
                invalid.Message,
                invalid.Code,
                Stopwatch.GetElapsedTime(started),
                Deleted: false,
                Diagnostics: [invalid]);
        }

        try
        {
            var result = await _store.DeleteSlotAsync(normalizedSlotId, cancellationToken).ConfigureAwait(false);
            Report(result.Diagnostics);
            CaptureDelete(result.Status, result.ErrorCode);
            _eventBus?.Publish(new SaveSlotDeletedEvent(normalizedSlotId, result.Status, result.Deleted));
            return new SaveSlotDeleteResult(
                result.Status,
                result.Message,
                result.ErrorCode,
                Stopwatch.GetElapsedTime(started),
                result.Deleted,
                result.Diagnostics);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = StoreException("Save slot delete threw an exception.", ex);
            CaptureDelete(SaveOperationStatus.StoreFailed, diagnostic.Code);
            _eventBus?.Publish(new SaveSlotDeletedEvent(normalizedSlotId, SaveOperationStatus.StoreFailed, Deleted: false));
            return new SaveSlotDeleteResult(
                SaveOperationStatus.StoreFailed,
                diagnostic.Message,
                diagnostic.Code,
                Stopwatch.GetElapsedTime(started),
                Deleted: false,
                Diagnostics: [diagnostic]);
        }
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var snapshot = GetHealthSnapshot();
        var diagnostics = new List<FrameworkDiagnosticRecord>();

        if (!snapshot.Ready)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.save.health.not_initialized",
                "Save service is not initialized.",
                context.CapturedAtUtc));
        }

        if (snapshot.LastWriteStatus is SaveOperationStatus.ProviderFailed or SaveOperationStatus.StoreFailed ||
            snapshot.LastLoadStatus is SaveOperationStatus.ProviderFailed or SaveOperationStatus.StoreFailed or SaveOperationStatus.Partial ||
            snapshot.LastDeleteStatus == SaveOperationStatus.StoreFailed)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.save.health.last_operation_failed",
                "The last save operation failed or completed with provider issues.",
                context.CapturedAtUtc));
        }

        var status = !snapshot.Ready
            ? HealthStatus.Unknown
            : diagnostics.Count == 0 ? HealthStatus.Healthy : HealthStatus.Degraded;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"ready={snapshot.Ready}, providers={snapshot.ProviderCount}, slots={snapshot.KnownSlotCount}, last_error={snapshot.LastErrorCode ?? "none"}",
            diagnostics);
    }

    private async Task<(IReadOnlyDictionary<string, SavePayload> Modules, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics)> CaptureProvidersAsync(
        string slotId,
        CancellationToken cancellationToken)
    {
        ISaveDataProvider[] providers;
        lock (_sync)
        {
            providers = _providers.Values.OrderBy(provider => provider.ModuleId, StringComparer.Ordinal).ToArray();
        }

        var modules = new Dictionary<string, SavePayload>(StringComparer.Ordinal);
        var diagnostics = new List<FrameworkDiagnosticRecord>();
        var context = new SaveCaptureContext(slotId, DateTimeOffset.UtcNow);
        foreach (var provider in providers)
        {
            try
            {
                var payload = await provider.CaptureAsync(context, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(payload.ModuleId, provider.ModuleId, StringComparison.Ordinal))
                {
                    diagnostics.Add(Diagnostic(
                        FrameworkDiagnosticSeverity.Warning,
                        ProviderCaptureFailedCode,
                        "Save provider returned mismatched module id",
                        "Provider capture returned a payload for a different module id.",
                        ("provider_module_id", provider.ModuleId),
                        ("payload_module_id", payload.ModuleId)));
                    continue;
                }

                modules[payload.ModuleId] = payload;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                diagnostics.Add(Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    ProviderCaptureFailedCode,
                    "Save provider capture failed",
                    $"Save provider {provider.ModuleId} failed during capture: {ex.GetType().Name}.",
                    ("module_id", provider.ModuleId),
                    ("exception_type", ex.GetType().Name)));
            }
        }

        Report(diagnostics);
        return (modules, diagnostics);
    }

    private static IReadOnlyDictionary<string, SavePayload> MergeCapturedModulesWithPreservedPayloads(
        SaveSlotDocument? existingDocument,
        IReadOnlyDictionary<string, SavePayload> capturedModules)
    {
        var modules = existingDocument is null
            ? new Dictionary<string, SavePayload>(StringComparer.Ordinal)
            : new Dictionary<string, SavePayload>(existingDocument.Modules, StringComparer.Ordinal);

        foreach (var (moduleId, payload) in capturedModules)
        {
            modules[moduleId] = payload;
        }

        return modules;
    }

    private async Task<(IReadOnlyList<string> RestoredModuleIds, IReadOnlyList<string> UnknownModuleIds, IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics)> RestoreProvidersAsync(
        SaveSlotDocument document,
        CancellationToken cancellationToken)
    {
        Dictionary<string, ISaveDataProvider> providers;
        lock (_sync)
        {
            providers = new Dictionary<string, ISaveDataProvider>(_providers, StringComparer.Ordinal);
        }

        var restored = new List<string>();
        var unknown = new List<string>();
        var diagnostics = new List<FrameworkDiagnosticRecord>();
        var context = new SaveRestoreContext(document.SlotId, DateTimeOffset.UtcNow);

        foreach (var (moduleId, payload) in document.Modules.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!providers.TryGetValue(moduleId, out var provider))
            {
                unknown.Add(moduleId);
                diagnostics.Add(Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    UnknownModulePayloadCode,
                    "Save payload has no registered provider",
                    "The payload was preserved in the document but no provider is registered to restore it.",
                    ("slot_id", document.SlotId),
                    ("module_id", moduleId)));
                continue;
            }

            try
            {
                var result = await provider.RestoreAsync(payload, context, cancellationToken).ConfigureAwait(false);
                if (result.Succeeded)
                {
                    restored.Add(moduleId);
                    continue;
                }

                diagnostics.Add(Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    ProviderRestoreFailedCode,
                    "Save provider restore failed",
                    "Save provider restore returned a failure result.",
                    ("slot_id", document.SlotId),
                    ("module_id", moduleId),
                    ("error_code", result.ErrorCode ?? "")));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                diagnostics.Add(Diagnostic(
                    FrameworkDiagnosticSeverity.Warning,
                    ProviderRestoreFailedCode,
                    "Save provider restore threw an exception",
                    $"Save provider {moduleId} failed during restore: {ex.GetType().Name}.",
                    ("slot_id", document.SlotId),
                    ("module_id", moduleId),
                    ("exception_type", ex.GetType().Name)));
            }
        }

        return (restored, unknown, diagnostics);
    }

    private void CaptureList(SaveOperationStatus status, int slotCount, string? errorCode)
    {
        lock (_sync)
        {
            _lastListStatus = status;
            _knownSlotCount = slotCount;
            _lastErrorCode = errorCode;
        }
    }

    private void CaptureWrite(SaveOperationStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastWriteStatus = status;
            _lastErrorCode = errorCode;
        }
    }

    private void CaptureLoad(SaveOperationStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastLoadStatus = status;
            _lastErrorCode = errorCode;
        }
    }

    private void CaptureDelete(SaveOperationStatus status, string? errorCode)
    {
        lock (_sync)
        {
            _lastDeleteStatus = status;
            _lastErrorCode = errorCode;
        }
    }

    private void RegisterReporter(IFrameworkDiagnostics diagnostics)
    {
        if (_reporterRegistered || diagnostics is not IDiagnosticsService diagnosticsService)
        {
            return;
        }

        diagnosticsService.RegisterReporter(this);
        _reporterRegistered = true;
    }

    private FrameworkDiagnosticRecord StoreException(string message, Exception ex)
    {
        var diagnostic = Diagnostic(
            FrameworkDiagnosticSeverity.Warning,
            StoreExceptionCode,
            "Save store exception",
            $"{message} Exception type: {ex.GetType().Name}.",
            ("exception_type", ex.GetType().Name));
        Report(diagnostic);
        return diagnostic;
    }

    private void Report(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        params (string Key, string Value)[] context)
    {
        Report(Diagnostic(severity, code, title, message, context));
    }

    private void Report(FrameworkDiagnosticRecord diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            diagnostic.Title,
            diagnostic.Message,
            diagnostic.BlocksBoot,
            diagnostic.Context,
            diagnostic.Actions,
            diagnostic.RelatedAdrIds,
            diagnostic.RelatedTraceabilityIds,
            diagnostic.Audience);
    }

    private void Report(IReadOnlyList<FrameworkDiagnosticRecord> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Report(diagnostic);
        }
    }

    private static FrameworkDiagnosticRecord Diagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        params (string Key, string Value)[] context)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-SAVE",
            title,
            message,
            SaveActions(),
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            ["ADR-0008", "ADR-0016"],
            ["TR-systems-index-009", "TR-game-concept-008"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static FrameworkDiagnosticRecord HealthDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        DateTimeOffset capturedAtUtc)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-SAVE",
            "Save health diagnostic",
            message,
            SaveActions(),
            new Dictionary<string, string>(StringComparer.Ordinal),
            ["ADR-0008", "ADR-0016"],
            ["TR-systems-index-009", "TR-game-concept-008"],
            capturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> SaveActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect save service",
                "Verify save slot ids, provider module ids, provider payload versions, and store isolation.",
                command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md")
        ];
    }

    private static string Safe(string value)
    {
        return SettingsValidation.IsUnsafeDiagnosticContext(value) ? "[redacted]" : value;
    }
}
