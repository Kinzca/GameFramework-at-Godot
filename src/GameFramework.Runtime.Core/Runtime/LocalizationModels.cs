namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Text direction metadata used by localization callers that need layout hints.
/// </summary>
public enum TextDirection
{
    /// <summary>Use the caller or platform default direction.</summary>
    Auto = 0,

    /// <summary>Left-to-right text direction.</summary>
    LeftToRight = 1,

    /// <summary>Right-to-left text direction.</summary>
    RightToLeft = 2
}

/// <summary>
/// Minimal plural categories supported by the Core localization contract.
/// </summary>
public enum PluralCategory
{
    /// <summary>Zero plural category.</summary>
    Zero = 0,

    /// <summary>One plural category.</summary>
    One = 1,

    /// <summary>Two plural category.</summary>
    Two = 2,

    /// <summary>Few plural category.</summary>
    Few = 3,

    /// <summary>Many plural category.</summary>
    Many = 4,

    /// <summary>Fallback plural category that every pluralized key should provide.</summary>
    Other = 5
}

/// <summary>
/// Status returned by a localization text lookup.
/// </summary>
public enum LocalizationLookupStatus
{
    /// <summary>The text was resolved from the current locale.</summary>
    Found = 0,

    /// <summary>The text was resolved through a fallback locale.</summary>
    Fallback = 1,

    /// <summary>The text used the entry default text fallback.</summary>
    DefaultText = 2,

    /// <summary>No text value or default text was available.</summary>
    Missing = 3,

    /// <summary>The lookup input was invalid.</summary>
    InvalidKey = 4
}

/// <summary>
/// Status returned by a locale change request.
/// </summary>
public enum LocaleChangeStatus
{
    /// <summary>The requested locale was applied.</summary>
    Succeeded = 0,

    /// <summary>The requested locale was applied but settings persistence failed.</summary>
    PersistenceFailed = 1,

    /// <summary>The requested locale is malformed or unsupported.</summary>
    Rejected = 2
}

/// <summary>
/// Severity used by localization validation issues.
/// </summary>
public enum LocalizationValidationSeverity
{
    /// <summary>Informational validation issue.</summary>
    Info = 0,

    /// <summary>Non-blocking validation warning.</summary>
    Warning = 1,

    /// <summary>Validation error that should be fixed before release.</summary>
    Error = 2
}

/// <summary>
/// Describes one supported localization locale.
/// </summary>
public sealed record LocaleDescriptor
{
    /// <summary>Creates a locale descriptor.</summary>
    public LocaleDescriptor(
        string localeId,
        string displayNameTextKey,
        TextDirection textDirection = TextDirection.Auto,
        bool enabled = true,
        IReadOnlyList<string>? fallbackLocaleIds = null)
    {
        LocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(localeId);
        DisplayNameTextKey = LocalizationValidation.NormalizeTextKeyOrThrow(displayNameTextKey);
        TextDirection = textDirection;
        Enabled = enabled;
        FallbackLocaleIds = Array.AsReadOnly(
            (fallbackLocaleIds ?? [])
            .Select(LocalizationValidation.NormalizeLocaleIdOrThrow)
            .Distinct(StringComparer.Ordinal)
            .ToArray());
    }

    /// <summary>Gets the normalized locale id.</summary>
    public string LocaleId { get; }

    /// <summary>Gets the stable text key used to display the locale name.</summary>
    public string DisplayNameTextKey { get; }

    /// <summary>Gets the text direction hint.</summary>
    public TextDirection TextDirection { get; }

    /// <summary>Gets whether the locale can be selected at runtime.</summary>
    public bool Enabled { get; }

    /// <summary>Gets explicit fallback locale ids in priority order.</summary>
    public IReadOnlyList<string> FallbackLocaleIds { get; }
}

/// <summary>
/// Plain named arguments for localized text formatting.
/// </summary>
public sealed record LocalizationArgs
{
    /// <summary>Gets an empty argument set.</summary>
    public static LocalizationArgs Empty { get; } = new((IReadOnlyDictionary<string, object?>?)null);

    /// <summary>Creates a localization argument set.</summary>
    public LocalizationArgs(IReadOnlyDictionary<string, object?>? values)
    {
        if (values is null || values.Count == 0)
        {
            Values = new Dictionary<string, object?>(StringComparer.Ordinal);
            return;
        }

        var copy = new SortedDictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (key, value) in values)
        {
            if (!LocalizationValidation.IsValidArgumentName(key))
            {
                throw new ArgumentException($"Localization argument name is invalid: {key}", nameof(values));
            }

            if (!SettingsValidation.TryNormalizePlainValue(value, out var normalizedValue, out var diagnostic))
            {
                throw new ArgumentException(diagnostic!.Message, nameof(values));
            }

            copy[key.Trim()] = normalizedValue;
        }

        Values = copy;
    }

    /// <summary>Gets plain JSON-style formatting values keyed by argument name.</summary>
    public IReadOnlyDictionary<string, object?> Values { get; }
}

/// <summary>
/// Describes a stable text entry and its default fallback behavior.
/// </summary>
public sealed record LocalizationTextEntry
{
    /// <summary>Creates a text entry descriptor.</summary>
    public LocalizationTextEntry(
        string textKey,
        string? context = null,
        string? defaultText = null,
        bool allowDefaultTextFallback = true)
    {
        TextKey = LocalizationValidation.NormalizeTextKeyOrThrow(textKey);
        Context = LocalizationValidation.NormalizeContext(context);
        DefaultText = string.IsNullOrWhiteSpace(defaultText) ? null : defaultText.Trim();
        AllowDefaultTextFallback = allowDefaultTextFallback;
    }

    /// <summary>Gets the stable text key.</summary>
    public string TextKey { get; }

    /// <summary>Gets the optional disambiguation context.</summary>
    public string? Context { get; }

    /// <summary>Gets the default text fallback when configured.</summary>
    public string? DefaultText { get; }

    /// <summary>Gets whether default text may be used when no locale value is found.</summary>
    public bool AllowDefaultTextFallback { get; }
}

/// <summary>
/// Describes one localized text value for a locale, key, and optional plural category.
/// </summary>
public sealed record LocalizationTextValue
{
    /// <summary>Creates a localized text value.</summary>
    public LocalizationTextValue(
        string textKey,
        string localeId,
        string value,
        PluralCategory? pluralCategory = null,
        string? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        TextKey = LocalizationValidation.NormalizeTextKeyOrThrow(textKey);
        LocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(localeId);
        Value = value.Trim();
        PluralCategory = pluralCategory;
        Context = LocalizationValidation.NormalizeContext(context);
    }

    /// <summary>Gets the stable text key.</summary>
    public string TextKey { get; }

    /// <summary>Gets the normalized locale id.</summary>
    public string LocaleId { get; }

    /// <summary>Gets the localized value.</summary>
    public string Value { get; }

    /// <summary>Gets the plural category when this value is plural-specific.</summary>
    public PluralCategory? PluralCategory { get; }

    /// <summary>Gets the optional disambiguation context.</summary>
    public string? Context { get; }
}

/// <summary>
/// Result produced by a localization lookup.
/// </summary>
public sealed record LocalizationLookupResult
{
    /// <summary>Creates a localization lookup result.</summary>
    public LocalizationLookupResult(
        LocalizationLookupStatus status,
        string textKey,
        string requestedLocaleId,
        string appliedLocaleId,
        string value,
        string? context = null,
        PluralCategory? pluralCategory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        Status = status;
        TextKey = LocalizationValidation.NormalizeTextKeyOrThrow(textKey);
        RequestedLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(requestedLocaleId);
        AppliedLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(appliedLocaleId);
        Value = value;
        Context = LocalizationValidation.NormalizeContext(context);
        PluralCategory = pluralCategory;
    }

    /// <summary>Gets whether the lookup resolved a localized or default value.</summary>
    public bool Succeeded => Status is LocalizationLookupStatus.Found or LocalizationLookupStatus.Fallback or LocalizationLookupStatus.DefaultText;

    /// <summary>Gets the lookup status.</summary>
    public LocalizationLookupStatus Status { get; init; }

    /// <summary>Gets the normalized text key.</summary>
    public string TextKey { get; init; }

    /// <summary>Gets the locale requested by the caller.</summary>
    public string RequestedLocaleId { get; init; }

    /// <summary>Gets the locale or fallback source that supplied the value.</summary>
    public string AppliedLocaleId { get; init; }

    /// <summary>Gets the returned text value or missing-key placeholder.</summary>
    public string Value { get; init; }

    /// <summary>Gets the optional disambiguation context.</summary>
    public string? Context { get; init; }

    /// <summary>Gets the requested plural category when applicable.</summary>
    public PluralCategory? PluralCategory { get; init; }
}

/// <summary>
/// Options for changing the active locale.
/// </summary>
public sealed record LocaleChangeOptions
{
    /// <summary>Gets default locale change options.</summary>
    public static LocaleChangeOptions Default { get; } = new();

    /// <summary>Creates locale change options.</summary>
    public LocaleChangeOptions(bool persist = true)
    {
        Persist = persist;
    }

    /// <summary>Gets whether the selected locale should be written through settings.</summary>
    public bool Persist { get; init; }
}

/// <summary>
/// Result returned by a locale change request.
/// </summary>
public sealed record LocaleChangeResult
{
    /// <summary>Creates a locale change result.</summary>
    public LocaleChangeResult(
        LocaleChangeStatus status,
        string previousLocaleId,
        string requestedLocaleId,
        string currentLocaleId,
        bool persisted,
        string message,
        string? errorCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        PreviousLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(previousLocaleId);
        RequestedLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(requestedLocaleId);
        CurrentLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(currentLocaleId);
        Persisted = persisted;
        Message = message.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
    }

    /// <summary>Gets whether the requested locale is now active.</summary>
    public bool Succeeded => Status is LocaleChangeStatus.Succeeded or LocaleChangeStatus.PersistenceFailed;

    /// <summary>Gets the locale change status.</summary>
    public LocaleChangeStatus Status { get; }

    /// <summary>Gets the previously active locale id.</summary>
    public string PreviousLocaleId { get; }

    /// <summary>Gets the requested locale id.</summary>
    public string RequestedLocaleId { get; }

    /// <summary>Gets the current locale after the request.</summary>
    public string CurrentLocaleId { get; }

    /// <summary>Gets whether the locale was saved through settings.</summary>
    public bool Persisted { get; }

    /// <summary>Gets a human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the stable error code when the request was rejected or persistence failed.</summary>
    public string? ErrorCode { get; }
}

/// <summary>
/// Plain validation issue emitted by localization catalog validation.
/// </summary>
public sealed record LocalizationValidationIssue
{
    /// <summary>Creates a localization validation issue.</summary>
    public LocalizationValidationIssue(
        LocalizationValidationSeverity severity,
        string code,
        string message,
        IReadOnlyDictionary<string, string>? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Severity = severity;
        Code = code.Trim();
        Message = message.Trim();
        Context = context is null || context.Count == 0
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(context, StringComparer.Ordinal);
    }

    /// <summary>Gets issue severity.</summary>
    public LocalizationValidationSeverity Severity { get; }

    /// <summary>Gets the stable issue code.</summary>
    public string Code { get; }

    /// <summary>Gets the human-readable issue message.</summary>
    public string Message { get; }

    /// <summary>Gets plain diagnostic context.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }
}

/// <summary>
/// Plain validation report for the active localization catalog.
/// </summary>
public sealed record LocalizationValidationReport
{
    /// <summary>Creates a localization validation report.</summary>
    public LocalizationValidationReport(
        string defaultLocaleId,
        int localeCount,
        int textEntryCount,
        int textValueCount,
        IReadOnlyList<LocalizationValidationIssue>? issues = null)
    {
        DefaultLocaleId = LocalizationValidation.NormalizeLocaleIdOrThrow(defaultLocaleId);
        LocaleCount = localeCount;
        TextEntryCount = textEntryCount;
        TextValueCount = textValueCount;
        Issues = issues is null || issues.Count == 0
            ? Array.Empty<LocalizationValidationIssue>()
            : Array.AsReadOnly(issues.ToArray());
    }

    /// <summary>Gets whether the report has no error issues.</summary>
    public bool Succeeded => Issues.All(issue => issue.Severity != LocalizationValidationSeverity.Error);

    /// <summary>Gets the default locale id.</summary>
    public string DefaultLocaleId { get; }

    /// <summary>Gets the locale descriptor count.</summary>
    public int LocaleCount { get; }

    /// <summary>Gets the text entry count.</summary>
    public int TextEntryCount { get; }

    /// <summary>Gets the text value count.</summary>
    public int TextValueCount { get; }

    /// <summary>Gets validation issues.</summary>
    public IReadOnlyList<LocalizationValidationIssue> Issues { get; }
}

/// <summary>
/// Read-only localization health snapshot for diagnostics and debug tooling.
/// </summary>
public sealed record LocalizationHealthSnapshot(
    bool Ready,
    string CurrentLocaleId,
    string DefaultLocaleId,
    bool IsPseudoLocalizationEnabled,
    int SupportedLocaleCount,
    int TextEntryCount,
    int TextValueCount,
    int MissingTextCount,
    LocaleChangeStatus? LastLocaleChangeStatus,
    string? LastLocaleChangeErrorCode);

/// <summary>
/// Event published before a locale switch is applied.
/// </summary>
public readonly record struct LocaleChangingEvent(string PreviousLocaleId, string RequestedLocaleId);

/// <summary>
/// Event published after a locale switch is applied.
/// </summary>
public readonly record struct LocaleChangedEvent(string PreviousLocaleId, string CurrentLocaleId, bool Persisted);

/// <summary>
/// Event published when a locale switch is rejected.
/// </summary>
public readonly record struct LocaleChangeFailedEvent(string PreviousLocaleId, string RequestedLocaleId, string ErrorCode);

/// <summary>
/// Event published when a text lookup cannot resolve a value.
/// </summary>
public readonly record struct LocalizationMissingTextEvent(string TextKey, string LocaleId, string? Context, string FallbackResult);
