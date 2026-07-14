using System.Globalization;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# Core localization service backed by an injected plain catalog.
/// </summary>
public sealed class LocalizationService : ILocalizationService, IDiagnosticReporter
{
    /// <summary>Stable diagnostic code for invalid persisted locale settings.</summary>
    public const string InvalidPersistedLocaleCode = "gf.localization.locale.invalid_persisted";

    /// <summary>Stable diagnostic code for rejected locale switch requests.</summary>
    public const string LocaleRejectedCode = "gf.localization.locale.rejected";

    /// <summary>Stable diagnostic code for settings persistence failures.</summary>
    public const string PersistenceFailedCode = "gf.localization.locale.persistence_failed";

    /// <summary>Stable diagnostic code for missing text lookups.</summary>
    public const string MissingTextCode = "gf.localization.text.missing";

    /// <summary>Stable diagnostic code for missing formatting arguments.</summary>
    public const string MissingArgumentCode = "gf.localization.format.missing_argument";

    private readonly object _sync = new();
    private readonly SemaphoreSlim _localeChangeGate = new(1, 1);
    private LocalizationCatalog _catalog;
    private readonly Func<IConfigService, LocalizationCatalog>? _catalogFactory;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private ISettingsService? _settingsService;
    private IEventBus? _eventBus;
    private string _currentLocaleId;
    private bool _ready;
    private bool _pseudoLocalizationEnabled;
    private bool _reporterRegistered;
    private int _missingTextCount;
    private LocaleChangeResult? _lastLocaleChangeResult;
    private bool _localePersistencePending;

    /// <summary>Creates a localization service with an empty English catalog.</summary>
    public LocalizationService()
        : this(LocalizationCatalog.Empty())
    {
    }

    /// <summary>Creates a localization service backed by the provided catalog.</summary>
    public LocalizationService(LocalizationCatalog catalog)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _currentLocaleId = catalog.DefaultLocaleId;
    }

    /// <summary>
    /// Creates a localization service whose immutable catalog is built after GF-CONFIG reaches Ready.
    /// This keeps generated table access behind <see cref="IConfigService"/> without loading config twice.
    /// </summary>
    public LocalizationService(Func<IConfigService, LocalizationCatalog> catalogFactory)
    {
        _catalogFactory = catalogFactory ?? throw new ArgumentNullException(nameof(catalogFactory));
        _catalog = LocalizationCatalog.Empty();
        _currentLocaleId = _catalog.DefaultLocaleId;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-LOCALIZATION";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices =>
    [
        typeof(IDiagnosticsService),
        typeof(IConfigService),
        typeof(ISettingsService),
        typeof(IEventBus)
    ];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public string ReporterId => "gf.localization.health";

    /// <inheritdoc />
    public string SystemId => "GF-LOCALIZATION";

    /// <inheritdoc />
    public string CurrentLocaleId
    {
        get
        {
            lock (_sync)
            {
                return _currentLocaleId;
            }
        }
    }

    /// <inheritdoc />
    public string DefaultLocaleId => _catalog.DefaultLocaleId;

    /// <inheritdoc />
    public bool IsPseudoLocalizationEnabled
    {
        get
        {
            lock (_sync)
            {
                return _pseudoLocalizationEnabled;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<LocaleDescriptor> SupportedLocales => _catalog.SupportedLocales;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        _diagnostics = context.Diagnostics;
        _settingsService = context.Services.Get<ISettingsService>();
        _eventBus = context.Services.Get<IEventBus>();
        if (_catalogFactory is not null)
        {
            _catalog = _catalogFactory(context.Services.Get<IConfigService>())
                ?? throw new InvalidOperationException("Localization catalog factory returned null.");
        }

        RegisterReporter(context.Diagnostics);
        ApplyInitialLocaleFromSettings();

        lock (_sync)
        {
            _ready = true;
        }

        ReportValidationIssues(_catalog.Validate());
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
    public string Text(string textKey, LocalizationArgs? args = null, string? context = null)
    {
        return ResolveText(textKey, args, context).Value;
    }

    /// <inheritdoc />
    public bool TryText(string textKey, out string value, LocalizationArgs? args = null, string? context = null)
    {
        var result = ResolveTextInternal(textKey, args, context, emitMissingDiagnostic: false);
        value = result.Value;
        return result.Succeeded;
    }

    /// <inheritdoc />
    public LocalizationLookupResult ResolveText(string textKey, LocalizationArgs? args = null, string? context = null)
    {
        return ResolveTextInternal(textKey, args, context, emitMissingDiagnostic: true);
    }

    /// <inheritdoc />
    public string Plural(string textKey, long count, LocalizationArgs? args = null, string? context = null)
    {
        var category = count == 1 ? PluralCategory.One : PluralCategory.Other;
        var mergedArgs = MergeCountArgument(args, count);
        return ResolveTextInternal(textKey, mergedArgs, context, emitMissingDiagnostic: true, category).Value;
    }

    /// <inheritdoc />
    public async Task<LocaleChangeResult> SetLocaleAsync(
        string localeId,
        LocaleChangeOptions? options,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _localeChangeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SetLocaleCoreAsync(localeId, options, cancellationToken);
        }
        finally
        {
            _localeChangeGate.Release();
        }
    }

    private async Task<LocaleChangeResult> SetLocaleCoreAsync(
        string localeId,
        LocaleChangeOptions? options,
        CancellationToken cancellationToken)
    {
        var previousLocale = CurrentLocaleId;
        string requestedLocale;

        if (!LocalizationValidation.TryNormalizeLocaleId(localeId, out requestedLocale) ||
            !_catalog.IsSupportedLocale(requestedLocale))
        {
            var rejected = new LocaleChangeResult(
                LocaleChangeStatus.Rejected,
                previousLocale,
                _catalog.DefaultLocaleId,
                previousLocale,
                persisted: false,
                "Locale change was rejected.",
                LocaleRejectedCode);
            CaptureLastChange(rejected);
            ReportLocaleRejected(localeId, previousLocale);
            _eventBus?.Publish(new LocaleChangeFailedEvent(previousLocale, "[invalid-locale]", LocaleRejectedCode));
            return rejected;
        }

        var effectiveOptions = options ?? LocaleChangeOptions.Default;
        if (string.Equals(previousLocale, requestedLocale, StringComparison.Ordinal))
        {
            if (effectiveOptions.Persist && IsLocalePersistencePending())
            {
                return await RetryLocalePersistenceAsync(requestedLocale, cancellationToken);
            }

            var unchanged = new LocaleChangeResult(
                LocaleChangeStatus.Succeeded,
                previousLocale,
                requestedLocale,
                previousLocale,
                persisted: false,
                "Requested locale is already active; no event or settings write was required.");
            CaptureLastChange(unchanged);
            return unchanged;
        }

        _eventBus?.Publish(new LocaleChangingEvent(previousLocale, requestedLocale));

        var persisted = false;
        var status = LocaleChangeStatus.Succeeded;
        string? errorCode = null;
        if (effectiveOptions.Persist && _settingsService is not null)
        {
            _settingsService.Set(LocalizationValidation.CurrentLocaleSettingsKey, requestedLocale);
            SettingsSaveResult saveResult;
            try
            {
                saveResult = await _settingsService.SaveAsync(cancellationToken);
            }
            catch
            {
                _settingsService.Set(LocalizationValidation.CurrentLocaleSettingsKey, previousLocale);
                _eventBus?.Publish(new LocaleChangeFailedEvent(
                    previousLocale,
                    requestedLocale,
                    PersistenceFailedCode));
                throw;
            }

            persisted = saveResult.Succeeded;
            SetLocalePersistencePending(!persisted);
            if (!saveResult.Succeeded)
            {
                status = LocaleChangeStatus.PersistenceFailed;
                errorCode = saveResult.ErrorCode ?? PersistenceFailedCode;
                ReportPersistenceFailure(requestedLocale, errorCode);
            }
        }

        lock (_sync)
        {
            _currentLocaleId = requestedLocale;
        }

        var result = new LocaleChangeResult(
            status,
            previousLocale,
            requestedLocale,
            requestedLocale,
            persisted,
            status == LocaleChangeStatus.Succeeded
                ? "Locale change completed."
                : "Locale change completed but settings persistence failed.",
            errorCode);
        CaptureLastChange(result);
        _eventBus?.Publish(new LocaleChangedEvent(previousLocale, requestedLocale, persisted));
        return result;
    }

    private async Task<LocaleChangeResult> RetryLocalePersistenceAsync(
        string localeId,
        CancellationToken cancellationToken)
    {
        _settingsService!.Set(LocalizationValidation.CurrentLocaleSettingsKey, localeId);
        var saveResult = await _settingsService.SaveAsync(cancellationToken);
        var persisted = saveResult.Succeeded;
        SetLocalePersistencePending(!persisted);
        var status = persisted ? LocaleChangeStatus.Succeeded : LocaleChangeStatus.PersistenceFailed;
        var errorCode = persisted ? null : saveResult.ErrorCode ?? PersistenceFailedCode;
        if (!persisted)
        {
            ReportPersistenceFailure(localeId, errorCode!);
        }

        var result = new LocaleChangeResult(
            status,
            localeId,
            localeId,
            localeId,
            persisted,
            persisted
                ? "Pending locale persistence completed without a locale change."
                : "Locale remains active but settings persistence is still pending.",
            errorCode);
        CaptureLastChange(result);
        return result;
    }

    private bool IsLocalePersistencePending()
    {
        lock (_sync)
        {
            return _localePersistencePending;
        }
    }

    private void SetLocalePersistencePending(bool pending)
    {
        lock (_sync)
        {
            _localePersistencePending = pending;
        }
    }

    /// <inheritdoc />
    public void SetPseudoLocalizationEnabled(bool enabled)
    {
        lock (_sync)
        {
            _pseudoLocalizationEnabled = enabled;
        }
    }

    /// <inheritdoc />
    public LocalizationValidationReport Validate()
    {
        return _catalog.Validate();
    }

    /// <inheritdoc />
    public LocalizationHealthSnapshot GetHealthSnapshot()
    {
        lock (_sync)
        {
            return new LocalizationHealthSnapshot(
                _ready,
                _currentLocaleId,
                _catalog.DefaultLocaleId,
                _pseudoLocalizationEnabled,
                _catalog.SupportedLocales.Count,
                _catalog.TextEntryCount,
                _catalog.TextValueCount,
                _missingTextCount,
                _lastLocaleChangeResult?.Status,
                _lastLocaleChangeResult?.ErrorCode);
        }
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var snapshot = GetHealthSnapshot();
        var validation = Validate();
        var diagnostics = CreateHealthDiagnostics(snapshot, validation, context.CapturedAtUtc);
        var status = !snapshot.Ready
            ? HealthStatus.Unknown
            : diagnostics.Any(record => record.Severity == FrameworkDiagnosticSeverity.Error)
                ? HealthStatus.Failed
                : diagnostics.Count == 0 ? HealthStatus.Healthy : HealthStatus.Degraded;

        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"ready={snapshot.Ready}, current_locale={snapshot.CurrentLocaleId}, locales={snapshot.SupportedLocaleCount}, text_values={snapshot.TextValueCount}, missing_text={snapshot.MissingTextCount}",
            diagnostics);
    }

    private void ApplyInitialLocaleFromSettings()
    {
        var configuredLocale = _settingsService?.Get(LocalizationValidation.CurrentLocaleSettingsKey, _catalog.DefaultLocaleId)
            ?? _catalog.DefaultLocaleId;

        if (LocalizationValidation.TryNormalizeLocaleId(configuredLocale, out var normalized) &&
            _catalog.IsSupportedLocale(normalized))
        {
            lock (_sync)
            {
                _currentLocaleId = normalized;
            }

            return;
        }

        ReportInvalidPersistedLocale(configuredLocale);
        lock (_sync)
        {
            _currentLocaleId = _catalog.DefaultLocaleId;
        }
    }

    private LocalizationLookupResult ResolveTextInternal(
        string textKey,
        LocalizationArgs? args,
        string? context,
        bool emitMissingDiagnostic,
        PluralCategory? pluralCategory = null)
    {
        var locale = CurrentLocaleId;
        var result = _catalog.ResolveText(textKey, locale, pluralCategory, context);
        var value = ApplyFormatting(result.Value, args ?? LocalizationArgs.Empty, result.TextKey, result.Context);

        if (IsPseudoLocalizationEnabled && result.Succeeded)
        {
            value = PseudoLocalize(value);
        }

        var formatted = result with { Value = value };
        if (formatted.Status == LocalizationLookupStatus.Missing && emitMissingDiagnostic)
        {
            CaptureMissingText();
            ReportMissingText(formatted);
            _eventBus?.Publish(new LocalizationMissingTextEvent(
                formatted.TextKey,
                formatted.RequestedLocaleId,
                formatted.Context,
                formatted.Value));
        }

        return formatted;
    }

    private string ApplyFormatting(
        string value,
        LocalizationArgs args,
        string textKey,
        string? context)
    {
        if (args.Values.Count == 0 || !value.Contains('{', StringComparison.Ordinal))
        {
            return value;
        }

        var formatted = value;
        foreach (var (key, argumentValue) in args.Values)
        {
            formatted = formatted.Replace(
                "{" + key + "}",
                Convert.ToString(argumentValue, CultureInfo.InvariantCulture) ?? string.Empty,
                StringComparison.Ordinal);
        }

        var unresolved = FindUnresolvedArguments(formatted).ToArray();
        foreach (var argument in unresolved)
        {
            ReportMissingArgument(textKey, context, argument);
        }

        return formatted;
    }

    private static IEnumerable<string> FindUnresolvedArguments(string value)
    {
        var cursor = 0;
        while (cursor < value.Length)
        {
            var start = value.IndexOf('{', cursor);
            if (start < 0)
            {
                yield break;
            }

            var end = value.IndexOf('}', start + 1);
            if (end < 0)
            {
                yield break;
            }

            var candidate = value[(start + 1)..end];
            if (LocalizationValidation.IsValidArgumentName(candidate))
            {
                yield return candidate;
            }

            cursor = end + 1;
        }
    }

    private static LocalizationArgs MergeCountArgument(LocalizationArgs? args, long count)
    {
        var values = args?.Values is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(args.Values, StringComparer.Ordinal);
        values["count"] = count;
        return new LocalizationArgs(values);
    }

    private static string PseudoLocalize(string value)
    {
        var chars = value.Select(character => character switch
        {
            'a' => 'a',
            'e' => 'e',
            'i' => 'i',
            'o' => 'o',
            'u' => 'u',
            'A' => 'A',
            'E' => 'E',
            'I' => 'I',
            'O' => 'O',
            'U' => 'U',
            _ => character
        });
        return "[!! " + new string(chars.ToArray()) + " !!]";
    }

    private void CaptureMissingText()
    {
        lock (_sync)
        {
            _missingTextCount++;
        }
    }

    private void CaptureLastChange(LocaleChangeResult result)
    {
        lock (_sync)
        {
            _lastLocaleChangeResult = result;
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

    private void ReportValidationIssues(LocalizationValidationReport report)
    {
        foreach (var issue in report.Issues)
        {
            FrameworkDiagnosticsEmitter.Emit(
                _diagnostics,
                issue.Severity == LocalizationValidationSeverity.Error
                    ? FrameworkDiagnosticSeverity.Error
                    : FrameworkDiagnosticSeverity.Warning,
                issue.Code,
                "Localization catalog validation issue",
                issue.Message,
                blocksBoot: false,
                issue.Context,
                LocalizationActions(),
                ["ADR-0015", "ADR-0016"],
                ["TR-systems-index-010", "TR-game-concept-008"]);
        }
    }

    private void ReportInvalidPersistedLocale(string localeId)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            InvalidPersistedLocaleCode,
            "Persisted locale is invalid",
            "The persisted locale.current value is malformed or unsupported; the default locale remains active.",
            blocksBoot: false,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["requested_locale"] = Safe(localeId),
                ["default_locale"] = _catalog.DefaultLocaleId
            },
            LocalizationActions(),
            ["ADR-0008", "ADR-0015", "ADR-0016"],
            ["TR-systems-index-009", "TR-systems-index-010"]);
    }

    private void ReportLocaleRejected(string requestedLocale, string previousLocale)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            LocaleRejectedCode,
            "Locale change rejected",
            "The requested locale is malformed, disabled, or unsupported.",
            blocksBoot: false,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["requested_locale"] = Safe(requestedLocale),
                ["previous_locale"] = previousLocale,
                ["default_locale"] = _catalog.DefaultLocaleId
            },
            LocalizationActions(),
            ["ADR-0015", "ADR-0016"],
            ["TR-systems-index-010"]);
    }

    private void ReportPersistenceFailure(string requestedLocale, string errorCode)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            PersistenceFailedCode,
            "Locale persistence failed",
            "The active locale changed, but GF-SETTINGS could not persist locale.current.",
            blocksBoot: false,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["requested_locale"] = requestedLocale,
                ["settings_error_code"] = errorCode
            },
            LocalizationActions(),
            ["ADR-0008", "ADR-0015", "ADR-0016"],
            ["TR-systems-index-009", "TR-systems-index-010"]);
    }

    private void ReportMissingText(LocalizationLookupResult result)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            MissingTextCode,
            "Localization text is missing",
            "A text lookup could not resolve a value in the active locale or fallback chain.",
            blocksBoot: false,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["text_key"] = result.TextKey,
                ["locale"] = result.RequestedLocaleId,
                ["context"] = result.Context ?? "",
                ["fallback_result"] = result.Value
            },
            LocalizationActions(),
            ["ADR-0015", "ADR-0016"],
            ["TR-systems-index-010"]);
    }

    private void ReportMissingArgument(string textKey, string? context, string argumentName)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            MissingArgumentCode,
            "Localization format argument is missing",
            "A localized text value contains a named placeholder that was not supplied by the caller.",
            blocksBoot: false,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["text_key"] = textKey,
                ["context"] = context ?? "",
                ["argument_name"] = argumentName
            },
            LocalizationActions(),
            ["ADR-0015", "ADR-0016"],
            ["TR-systems-index-010"]);
    }

    private static IReadOnlyList<FrameworkDiagnosticRecord> CreateHealthDiagnostics(
        LocalizationHealthSnapshot snapshot,
        LocalizationValidationReport validation,
        DateTimeOffset capturedAtUtc)
    {
        var diagnostics = new List<FrameworkDiagnosticRecord>();

        if (!snapshot.Ready)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.localization.health.not_initialized",
                "Localization service is not initialized.",
                capturedAtUtc));
        }

        if (!validation.Succeeded)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Error,
                "gf.localization.health.catalog_invalid",
                "Localization catalog has validation errors.",
                capturedAtUtc));
        }

        if (snapshot.MissingTextCount > 0)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.localization.health.missing_text",
                "Localization text lookups have missing-key fallbacks.",
                capturedAtUtc,
                ("missing_text_count", snapshot.MissingTextCount.ToString(CultureInfo.InvariantCulture))));
        }

        if (snapshot.LastLocaleChangeStatus == LocaleChangeStatus.PersistenceFailed)
        {
            diagnostics.Add(HealthDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.localization.health.persistence_failed",
                "The last locale change could not persist through settings.",
                capturedAtUtc,
                ("last_error_code", snapshot.LastLocaleChangeErrorCode ?? "")));
        }

        return diagnostics;
    }

    private static FrameworkDiagnosticRecord HealthDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        DateTimeOffset capturedAtUtc,
        params (string Key, string Value)[] context)
    {
        return new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-LOCALIZATION",
            "Localization health diagnostic",
            message,
            LocalizationActions(),
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            ["ADR-0015", "ADR-0016"],
            ["TR-systems-index-010", "TR-game-concept-008"],
            capturedAtUtc,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> LocalizationActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Inspect localization catalog",
                "Verify locale ids, fallback chains, text keys, formatting arguments, and locale.current settings.",
                command: "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build",
                documentPath: "ccgs-data/project-docs/architecture/adr-0015-localization-data-and-locale-strategy.md")
        ];
    }

    private static string Safe(string value)
    {
        return SettingsValidation.IsUnsafeDiagnosticContext(value) ? "[redacted]" : value;
    }
}
