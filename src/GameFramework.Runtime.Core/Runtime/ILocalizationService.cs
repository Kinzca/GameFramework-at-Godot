namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned localization text lookup, locale state, and fallback contract.
/// </summary>
public interface ILocalizationService : IFrameworkService
{
    /// <summary>Gets the active locale id.</summary>
    string CurrentLocaleId { get; }

    /// <summary>Gets the default fallback locale id.</summary>
    string DefaultLocaleId { get; }

    /// <summary>Gets whether pseudo localization is enabled for QA-oriented local runs.</summary>
    bool IsPseudoLocalizationEnabled { get; }

    /// <summary>Gets supported locale descriptors.</summary>
    IReadOnlyList<LocaleDescriptor> SupportedLocales { get; }

    /// <summary>Resolves text for the active locale and returns a deterministic placeholder when missing.</summary>
    string Text(string textKey, LocalizationArgs? args = null, string? context = null);

    /// <summary>Attempts to resolve text for the active locale.</summary>
    bool TryText(string textKey, out string value, LocalizationArgs? args = null, string? context = null);

    /// <summary>Resolves text and returns lookup metadata for diagnostics and tests.</summary>
    LocalizationLookupResult ResolveText(string textKey, LocalizationArgs? args = null, string? context = null);

    /// <summary>Resolves a pluralized text value for the active locale.</summary>
    string Plural(string textKey, long count, LocalizationArgs? args = null, string? context = null);

    /// <summary>Changes the active locale.</summary>
    Task<LocaleChangeResult> SetLocaleAsync(string localeId, LocaleChangeOptions? options, CancellationToken cancellationToken);

    /// <summary>Enables or disables pseudo localization for the current process only.</summary>
    void SetPseudoLocalizationEnabled(bool enabled);

    /// <summary>Validates the active localization catalog.</summary>
    LocalizationValidationReport Validate();

    /// <summary>Gets a read-only health snapshot for diagnostics and debug tooling.</summary>
    LocalizationHealthSnapshot GetHealthSnapshot();
}
