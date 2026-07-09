namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable plain localization catalog used by the Core localization service.
/// </summary>
public sealed class LocalizationCatalog
{
    private readonly IReadOnlyDictionary<string, LocaleDescriptor> _locales;
    private readonly IReadOnlyDictionary<(string TextKey, string Context), LocalizationTextEntry> _entries;
    private readonly IReadOnlyDictionary<(string LocaleId, string TextKey, string Context, PluralCategory? Plural), string> _values;

    /// <summary>Creates a localization catalog.</summary>
    public LocalizationCatalog(
        string defaultLocaleId,
        IReadOnlyList<LocaleDescriptor>? locales = null,
        IReadOnlyList<LocalizationTextEntry>? entries = null,
        IReadOnlyList<LocalizationTextValue>? values = null)
    {
        DefaultLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(defaultLocaleId);

        var localeMap = new Dictionary<string, LocaleDescriptor>(StringComparer.Ordinal);
        foreach (var locale in locales ?? [])
        {
            localeMap[locale.LocaleId] = locale;
        }

        if (!localeMap.ContainsKey(DefaultLocaleId))
        {
            localeMap[DefaultLocaleId] = new LocaleDescriptor(
                DefaultLocaleId,
                $"locale.{DefaultLocaleId.ToLowerInvariant().Replace('_', '.')}");
        }

        var entryMap = new Dictionary<(string TextKey, string Context), LocalizationTextEntry>();
        foreach (var entry in entries ?? [])
        {
            entryMap[(entry.TextKey, entry.Context ?? string.Empty)] = entry;
        }

        var valueMap = new Dictionary<(string LocaleId, string TextKey, string Context, PluralCategory? Plural), string>();
        foreach (var value in values ?? [])
        {
            valueMap[(value.LocaleId, value.TextKey, value.Context ?? string.Empty, value.PluralCategory)] = value.Value;
            entryMap.TryAdd(
                (value.TextKey, value.Context ?? string.Empty),
                new LocalizationTextEntry(value.TextKey, value.Context));
        }

        _locales = localeMap;
        _entries = entryMap;
        _values = valueMap;
    }

    /// <summary>Creates an empty catalog with one default locale.</summary>
    public static LocalizationCatalog Empty(string defaultLocaleId = "en")
    {
        return new LocalizationCatalog(defaultLocaleId);
    }

    /// <summary>Gets the default locale id.</summary>
    public string DefaultLocaleId { get; }

    /// <summary>Gets supported locale descriptors.</summary>
    public IReadOnlyList<LocaleDescriptor> SupportedLocales => _locales.Values
        .OrderBy(locale => locale.LocaleId, StringComparer.Ordinal)
        .ToArray();

    /// <summary>Gets text entry count.</summary>
    public int TextEntryCount => _entries.Count;

    /// <summary>Gets text value count.</summary>
    public int TextValueCount => _values.Count;

    /// <summary>Returns whether the locale exists and can be selected.</summary>
    public bool IsSupportedLocale(string localeId)
    {
        var normalized = LocalizationValidation.NormalizeLocaleIdOrThrow(localeId);
        return _locales.TryGetValue(normalized, out var locale) && locale.Enabled;
    }

    /// <summary>Resolves localized text with deterministic fallback.</summary>
    public LocalizationLookupResult ResolveText(
        string textKey,
        string localeId,
        PluralCategory? pluralCategory = null,
        string? context = null)
    {
        var normalizedKey = LocalizationValidation.NormalizeTextKeyOrThrow(textKey);
        var normalizedLocale = LocalizationValidation.NormalizeLocaleIdOrThrow(localeId);
        var normalizedContext = LocalizationValidation.NormalizeContext(context) ?? string.Empty;
        var placeholder = $"[missing:{normalizedKey}]";

        if (!_locales.TryGetValue(normalizedLocale, out var requestedLocale) || !requestedLocale.Enabled)
        {
            normalizedLocale = DefaultLocaleId;
        }

        foreach (var candidateLocale in FallbackChain(normalizedLocale))
        {
            if (TryReadValue(candidateLocale, normalizedKey, normalizedContext, pluralCategory, out var value))
            {
                return new LocalizationLookupResult(
                    candidateLocale == normalizedLocale ? LocalizationLookupStatus.Found : LocalizationLookupStatus.Fallback,
                    normalizedKey,
                    normalizedLocale,
                    candidateLocale,
                    value,
                    normalizedContext,
                    pluralCategory);
            }
        }

        if (_entries.TryGetValue((normalizedKey, normalizedContext), out var entry) &&
            entry.AllowDefaultTextFallback &&
            !string.IsNullOrWhiteSpace(entry.DefaultText))
        {
            return new LocalizationLookupResult(
                LocalizationLookupStatus.DefaultText,
                normalizedKey,
                normalizedLocale,
                DefaultLocaleId,
                entry.DefaultText,
                normalizedContext,
                pluralCategory);
        }

        return new LocalizationLookupResult(
            LocalizationLookupStatus.Missing,
            normalizedKey,
            normalizedLocale,
            normalizedLocale,
            placeholder,
            normalizedContext,
            pluralCategory);
    }

    /// <summary>Validates catalog shape and fallback references.</summary>
    public LocalizationValidationReport Validate()
    {
        var issues = new List<LocalizationValidationIssue>();

        if (!_locales.TryGetValue(DefaultLocaleId, out var defaultLocale) || !defaultLocale.Enabled)
        {
            issues.Add(Issue(
                LocalizationValidationSeverity.Error,
                "gf.localization.catalog.default_locale_missing",
                "Default locale is missing or disabled.",
                ("default_locale", DefaultLocaleId)));
        }

        foreach (var locale in _locales.Values)
        {
            foreach (var fallback in locale.FallbackLocaleIds)
            {
                if (!_locales.ContainsKey(fallback))
                {
                    issues.Add(Issue(
                        LocalizationValidationSeverity.Warning,
                        "gf.localization.catalog.fallback_missing",
                        "Locale fallback target is missing.",
                        ("locale", locale.LocaleId),
                        ("fallback", fallback)));
                }
            }
        }

        foreach (var entry in _entries.Values)
        {
            if (!_values.ContainsKey((DefaultLocaleId, entry.TextKey, entry.Context ?? string.Empty, null)) &&
                string.IsNullOrWhiteSpace(entry.DefaultText))
            {
                issues.Add(Issue(
                    LocalizationValidationSeverity.Warning,
                    "gf.localization.catalog.default_text_missing",
                    "Text entry has no default-locale value or default text fallback.",
                    ("text_key", entry.TextKey)));
            }
        }

        foreach (var pluralGroup in _values.Keys
            .Where(key => key.Plural is not null)
            .GroupBy(key => (key.LocaleId, key.TextKey, key.Context)))
        {
            if (!pluralGroup.Any(key => key.Plural == PluralCategory.Other))
            {
                issues.Add(Issue(
                    LocalizationValidationSeverity.Warning,
                    "gf.localization.catalog.plural_other_missing",
                    "Pluralized text entry has no Other fallback value.",
                    ("locale", pluralGroup.Key.LocaleId),
                    ("text_key", pluralGroup.Key.TextKey)));
            }
        }

        return new LocalizationValidationReport(
            DefaultLocaleId,
            _locales.Count,
            _entries.Count,
            _values.Count,
            issues);
    }

    private bool TryReadValue(
        string localeId,
        string textKey,
        string context,
        PluralCategory? pluralCategory,
        out string value)
    {
        if (pluralCategory is not null &&
            _values.TryGetValue((localeId, textKey, context, pluralCategory), out value!))
        {
            return true;
        }

        if (pluralCategory is not null &&
            _values.TryGetValue((localeId, textKey, context, PluralCategory.Other), out value!))
        {
            return true;
        }

        return _values.TryGetValue((localeId, textKey, context, null), out value!);
    }

    private IEnumerable<string> FallbackChain(string localeId)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Queue<string>();
        pending.Enqueue(localeId);

        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            if (!visited.Add(current))
            {
                continue;
            }

            if (_locales.TryGetValue(current, out var descriptor) && descriptor.Enabled)
            {
                yield return current;

                foreach (var fallback in descriptor.FallbackLocaleIds)
                {
                    pending.Enqueue(fallback);
                }
            }

            var languageOnly = current.Contains('_', StringComparison.Ordinal)
                ? current[..current.IndexOf('_', StringComparison.Ordinal)]
                : string.Empty;
            if (!string.IsNullOrWhiteSpace(languageOnly) && _locales.ContainsKey(languageOnly))
            {
                pending.Enqueue(languageOnly);
            }

            if (!string.Equals(current, DefaultLocaleId, StringComparison.Ordinal))
            {
                pending.Enqueue(DefaultLocaleId);
            }
        }
    }

    private static LocalizationValidationIssue Issue(
        LocalizationValidationSeverity severity,
        string code,
        string message,
        params (string Key, string Value)[] context)
    {
        return new LocalizationValidationIssue(
            severity,
            code,
            message,
            context.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
    }
}
