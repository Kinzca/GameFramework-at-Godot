namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# in-memory implementation of the Core settings contract.
/// </summary>
public sealed class SettingsService : ISettingsService, IDiagnosticReporter
{
    /// <summary>Stable diagnostic code emitted when a persistence load throws unexpectedly.</summary>
    public const string LoadExceptionCode = "gf.settings.service.load_exception";

    /// <summary>Stable diagnostic code emitted when a persistence save throws unexpectedly.</summary>
    public const string SaveExceptionCode = "gf.settings.service.save_exception";

    private readonly object _sync = new();
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);
    private readonly ISettingsPersistenceStore? _persistenceStore;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private bool _initialized;
    private bool _loadedDefaults = true;
    private bool _reporterRegistered;
    private SettingsLoadResult? _lastLoadResult;
    private SettingsSaveResult? _lastSaveResult;

    /// <summary>Creates an in-memory settings service without an external persistence store.</summary>
    public SettingsService()
    {
    }

    /// <summary>Creates a settings service backed by a replaceable persistence store.</summary>
    public SettingsService(ISettingsPersistenceStore persistenceStore)
    {
        _persistenceStore = persistenceStore ?? throw new ArgumentNullException(nameof(persistenceStore));
    }

    /// <inheritdoc />
    public string ServiceName => "GF-SETTINGS";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public string ReporterId => "gf.settings.health";

    /// <inheritdoc />
    public string SystemId => "GF-SETTINGS";

    /// <inheritdoc />
    public async Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        RegisterReporter(context.Diagnostics);

        lock (_sync)
        {
            _initialized = true;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _initialized = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public T Get<T>(string key, T fallback)
    {
        var normalizedKey = ValidateKeyOrThrow(key);
        lock (_sync)
        {
            if (!_values.TryGetValue(normalizedKey, out var stored))
            {
                return fallback;
            }

            return TryConvertStoredValue(stored, out T value) ? value : fallback;
        }
    }

    /// <inheritdoc />
    public void Set<T>(string key, T value)
    {
        var normalizedKey = ValidateKeyOrThrow(key);
        var normalizedValue = ValidateValueOrThrow(value);

        lock (_sync)
        {
            _values[normalizedKey] = normalizedValue;
        }
    }

    /// <inheritdoc />
    public bool TryGet<T>(string key, out T value)
    {
        var normalizedKey = ValidateKeyOrThrow(key);
        lock (_sync)
        {
            if (!_values.TryGetValue(normalizedKey, out var stored))
            {
                value = default!;
                return false;
            }

            return TryConvertStoredValue(stored, out value);
        }
    }

    /// <inheritdoc />
    public Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_persistenceStore is null)
        {
            var result = SettingsLoadResult.Success(TimeSpan.Zero);
            CaptureLoad(result, loadedDefaults: true);
            return Task.FromResult(result);
        }

        return LoadFromStoreAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<SettingsSaveResult> SaveAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_persistenceStore is null)
        {
            var result = SettingsSaveResult.Success(TimeSpan.Zero);
            CaptureSave(result);
            return Task.FromResult(result);
        }

        return SaveToStoreAsync(cancellationToken);
    }

    /// <inheritdoc />
    public SettingsHealthSnapshot GetHealthSnapshot()
    {
        lock (_sync)
        {
            return new SettingsHealthSnapshot(
                _initialized,
                _persistenceStore is not null,
                _loadedDefaults,
                _lastLoadResult?.Status,
                _lastLoadResult?.ErrorCode,
                _lastSaveResult?.Status,
                _lastSaveResult?.ErrorCode,
                _values.Count);
        }
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var snapshot = GetHealthSnapshot();
        var diagnostics = CreateHealthDiagnostics(snapshot, context.CapturedAtUtc);
        var status = snapshot.Ready
            ? diagnostics.Count == 0 ? HealthStatus.Healthy : HealthStatus.Degraded
            : HealthStatus.Unknown;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            FormatHealthSummary(snapshot),
            diagnostics);
    }

    private async Task<SettingsLoadResult> LoadFromStoreAsync(CancellationToken cancellationToken)
    {
        try
        {
            var storeResult = await _persistenceStore!.LoadAsync(cancellationToken).ConfigureAwait(false);
            Report(storeResult.Result.Diagnostics);

            lock (_sync)
            {
                _values.Clear();
                if (storeResult.Succeeded)
                {
                    foreach (var (key, value) in storeResult.Values)
                    {
                        _values[key] = value;
                    }
                }
            }

            CaptureLoad(storeResult.Result, storeResult.MissingFile || !storeResult.Succeeded);
            return storeResult.Result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = CreateUnexpectedStoreDiagnostic(
                LoadExceptionCode,
                "Settings persistence load threw an exception; defaults remain active.",
                ex,
                "Fix settings load adapter",
                "Inspect the configured settings persistence store and rerun the Core settings integration tests.");
            var result = SettingsLoadResult.Failure(
                diagnostic.Message,
                diagnostic.Code,
                [diagnostic],
                TimeSpan.Zero);
            Report(diagnostic);
            CaptureLoad(result, loadedDefaults: true);
            return result;
        }
    }

    private async Task<SettingsSaveResult> SaveToStoreAsync(CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, object?> snapshot;
        lock (_sync)
        {
            snapshot = new Dictionary<string, object?>(_values, StringComparer.Ordinal);
        }

        try
        {
            var result = await _persistenceStore!.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
            Report(result.Diagnostics);
            CaptureSave(result);
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var diagnostic = CreateUnexpectedStoreDiagnostic(
                SaveExceptionCode,
                "Settings persistence save threw an exception.",
                ex,
                "Fix settings save adapter",
                "Inspect the configured settings persistence store and rerun the Core settings integration tests.");
            var result = SettingsSaveResult.Failure(
                diagnostic.Message,
                diagnostic.Code,
                [diagnostic],
                TimeSpan.Zero);
            Report(diagnostic);
            CaptureSave(result);
            return result;
        }
    }

    private string ValidateKeyOrThrow(string key)
    {
        var result = SettingsValidation.ValidateKey(key);
        if (result.Succeeded)
        {
            return result.NormalizedKey!;
        }

        var diagnostic = result.FirstDiagnostic!;
        Report(diagnostic);
        throw new ArgumentException(diagnostic.Message, nameof(key));
    }

    private object? ValidateValueOrThrow(object? value)
    {
        if (SettingsValidation.TryNormalizePlainValue(value, out var normalizedValue, out var diagnostic))
        {
            return normalizedValue;
        }

        Report(diagnostic!);
        throw new ArgumentException(diagnostic!.Message, nameof(value));
    }

    private void Report(SettingsValidationDiagnostic diagnostic)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            diagnostic.Severity,
            diagnostic.Code,
            "Settings diagnostic",
            diagnostic.Message,
            blocksBoot: false,
            diagnostic.Context,
            [diagnostic.SuggestedAction],
            ["ADR-0008", "ADR-0016"],
            ["TR-systems-index-009", "TR-game-concept-008"],
            diagnostic.Audience);
    }

    private void Report(IReadOnlyList<SettingsValidationDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics)
        {
            Report(diagnostic);
        }
    }

    private static bool TryConvertStoredValue<T>(object? stored, out T value)
    {
        if (stored is null)
        {
            if (default(T) is null)
            {
                value = default!;
                return true;
            }

            value = default!;
            return false;
        }

        if (stored is T typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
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

    private void CaptureLoad(SettingsLoadResult result, bool loadedDefaults)
    {
        lock (_sync)
        {
            _lastLoadResult = result;
            _loadedDefaults = loadedDefaults;
        }
    }

    private void CaptureSave(SettingsSaveResult result)
    {
        lock (_sync)
        {
            _lastSaveResult = result;
        }
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateHealthDiagnostics(
        SettingsHealthSnapshot snapshot,
        DateTimeOffset capturedAtUtc)
    {
        var diagnostics = new List<FrameworkDiagnosticRecord>();

        if (!snapshot.Ready)
        {
            diagnostics.Add(CreateHealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.settings.health.not_initialized",
                "Settings service is not initialized",
                "GF-SETTINGS has not completed lifecycle initialization.",
                capturedAtUtc,
                new Dictionary<string, string>
                {
                    ["ready"] = snapshot.Ready.ToString(),
                    ["loaded_defaults"] = snapshot.LoadedDefaults.ToString(),
                    ["last_load_status"] = FormatStatus(snapshot.LastLoadStatus),
                    ["last_save_status"] = FormatStatus(snapshot.LastSaveStatus)
                },
                "Initialize settings service",
                "Boot the framework root or initialize the service registry before reading settings."));
        }

        if (snapshot.LastLoadStatus == SettingsOperationStatus.Failed)
        {
            diagnostics.Add(CreateHealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.settings.health.load_failed",
                "Settings load failed",
                "GF-SETTINGS is using defaults because the last load failed.",
                capturedAtUtc,
                new Dictionary<string, string>
                {
                    ["ready"] = snapshot.Ready.ToString(),
                    ["loaded_defaults"] = snapshot.LoadedDefaults.ToString(),
                    ["last_load_status"] = FormatStatus(snapshot.LastLoadStatus),
                    ["last_load_error_code"] = snapshot.LastLoadErrorCode ?? "",
                    ["value_count"] = snapshot.ValueCount.ToString()
                },
                "Inspect settings load diagnostics",
                "Inspect recent GF-SETTINGS diagnostics and repair the persistence store or settings envelope."));
        }

        if (snapshot.LastSaveStatus == SettingsOperationStatus.Failed)
        {
            diagnostics.Add(CreateHealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.settings.health.save_failed",
                "Settings save failed",
                "GF-SETTINGS kept the in-memory state but the last save failed.",
                capturedAtUtc,
                new Dictionary<string, string>
                {
                    ["ready"] = snapshot.Ready.ToString(),
                    ["loaded_defaults"] = snapshot.LoadedDefaults.ToString(),
                    ["last_save_status"] = FormatStatus(snapshot.LastSaveStatus),
                    ["last_save_error_code"] = snapshot.LastSaveErrorCode ?? "",
                    ["value_count"] = snapshot.ValueCount.ToString()
                },
                "Inspect settings save diagnostics",
                "Inspect recent GF-SETTINGS diagnostics and verify the persistence store is writable."));
        }

        return diagnostics;
    }

    private static FrameworkDiagnosticRecord CreateHealthDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        DateTimeOffset capturedAtUtc,
        IReadOnlyDictionary<string, string> context,
        string actionLabel,
        string actionDescription)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-SETTINGS",
            title,
            message,
            [
                new FrameworkDiagnosticAction(
                    actionLabel,
                    actionDescription,
                    command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                    documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md")
            ],
            context,
            ["ADR-0008", "ADR-0016", "ADR-0019"],
            ["TR-systems-index-009", "TR-game-concept-008"],
            capturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static SettingsValidationDiagnostic CreateUnexpectedStoreDiagnostic(
        string code,
        string message,
        Exception exception,
        string actionLabel,
        string actionDescription)
    {
        return new SettingsValidationDiagnostic(
            code,
            message,
            FrameworkDiagnosticSeverity.Error,
            FrameworkDiagnosticAudience.Developer,
            new FrameworkDiagnosticAction(
                actionLabel,
                actionDescription,
                command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                documentPath: "ccgs-data/project-docs/architecture/adr-0008-settings-save-load-persistence-boundary.md"),
            new Dictionary<string, string>
            {
                ["exception_type"] = exception.GetType().Name
            });
    }

    private static string FormatHealthSummary(SettingsHealthSnapshot snapshot)
    {
        return "ready=" + snapshot.Ready +
            "; loaded_defaults=" + snapshot.LoadedDefaults +
            "; last_load=" + FormatStatus(snapshot.LastLoadStatus) +
            "; last_save=" + FormatStatus(snapshot.LastSaveStatus) +
            "; persistence_store=" + snapshot.UsesPersistenceStore +
            "; value_count=" + snapshot.ValueCount;
    }

    private static string FormatStatus(SettingsOperationStatus? status)
    {
        return status?.ToString() ?? "NotRun";
    }
}
