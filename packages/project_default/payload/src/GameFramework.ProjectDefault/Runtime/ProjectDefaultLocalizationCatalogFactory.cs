using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Builds the immutable Core localization catalog from the four generated Project Default Luban tables.
/// All generated data access remains behind <see cref="IConfigService"/>.
/// </summary>
public static class ProjectDefaultLocalizationCatalogFactory
{
    /// <summary>Generated Simplified Chinese table key.</summary>
    public const string ChineseTableKey = "l10n_localize_cn";

    /// <summary>Generated Traditional Chinese table key.</summary>
    public const string TraditionalChineseTableKey = "l10n_localize_tw";

    /// <summary>Generated English table key.</summary>
    public const string EnglishTableKey = "l10n_localize_en";

    /// <summary>Generated Japanese table key.</summary>
    public const string JapaneseTableKey = "l10n_localize_jp";

    /// <summary>Builds a canonical localization catalog from the active GF-CONFIG snapshot.</summary>
    public static LocalizationCatalog Create(IConfigService configService)
    {
        ArgumentNullException.ThrowIfNull(configService);
        if (!configService.IsLoaded)
        {
            throw new InvalidOperationException("GF-CONFIG must be loaded before Project Default localization catalog construction.");
        }

        var chinese = RequireTable<cfg.L10N.Localize_CN>(configService, ChineseTableKey);
        var traditionalChinese = RequireTable<cfg.L10N.Localize_TW>(configService, TraditionalChineseTableKey);
        var english = RequireTable<cfg.L10N.Localize_EN>(configService, EnglishTableKey);
        var japanese = RequireTable<cfg.L10N.Localize_JP>(configService, JapaneseTableKey);
        var startupConfig = configService.GetTable<cfg.ProjectDefault.StartupConfig>();
        var defaultLocaleId = MapStartupLocaleKey(startupConfig.LocaleKey);

        var locales = new[]
        {
            new LocaleDescriptor("zh_CN", DefaultTemplateLocalizationCatalog.ChineseLocaleKey),
            new LocaleDescriptor("zh_TW", DefaultTemplateLocalizationCatalog.TraditionalChineseLocaleKey, fallbackLocaleIds: ["zh_CN"]),
            new LocaleDescriptor("en", DefaultTemplateLocalizationCatalog.EnglishLocaleKey, fallbackLocaleIds: ["zh_CN"]),
            new LocaleDescriptor("ja_JP", DefaultTemplateLocalizationCatalog.JapaneseLocaleKey, fallbackLocaleIds: ["zh_CN"])
        };

        var entries = chinese.DataList.Select(row => row.Key)
            .Concat(traditionalChinese.DataList.Select(row => row.Key))
            .Concat(english.DataList.Select(row => row.Key))
            .Concat(japanese.DataList.Select(row => row.Key))
            .Distinct(StringComparer.Ordinal)
            .Where(textKey => LocalizationValidation.TryNormalizeTextKey(textKey, out _))
            .Select(textKey => new LocalizationTextEntry(textKey))
            .ToArray();
        var values = chinese.DataList
            .Where(row => LocalizationValidation.TryNormalizeTextKey(row.Key, out _))
            .Select(row => new LocalizationTextValue(row.Key, "zh_CN", row.TextCn))
            .Concat(traditionalChinese.DataList
                .Where(row => LocalizationValidation.TryNormalizeTextKey(row.Key, out _))
                .Select(row => new LocalizationTextValue(row.Key, "zh_TW", row.TextTw)))
            .Concat(english.DataList
                .Where(row => LocalizationValidation.TryNormalizeTextKey(row.Key, out _))
                .Select(row => new LocalizationTextValue(row.Key, "en", row.TextEn)))
            .Concat(japanese.DataList
                .Where(row => LocalizationValidation.TryNormalizeTextKey(row.Key, out _))
                .Select(row => new LocalizationTextValue(row.Key, "ja_JP", row.TextJp)))
            .ToArray();

        return new LocalizationCatalog(defaultLocaleId, locales, entries, values);
    }

    /// <summary>Maps one approved generated startup locale key to its canonical locale id.</summary>
    public static string MapStartupLocaleKey(string localeKey)
    {
        return localeKey?.Trim() switch
        {
            DefaultTemplateLocalizationCatalog.ChineseLocaleKey => "zh_CN",
            DefaultTemplateLocalizationCatalog.TraditionalChineseLocaleKey => "zh_TW",
            DefaultTemplateLocalizationCatalog.EnglishLocaleKey => "en",
            DefaultTemplateLocalizationCatalog.JapaneseLocaleKey => "ja_JP",
            _ => throw new InvalidOperationException(
                "Project Default startup locale key is not mapped to a supported canonical locale id.")
        };
    }

    private static TTable RequireTable<TTable>(IConfigService configService, string tableKey)
        where TTable : class
    {
        if (configService.TryGetTable<TTable>(out var table))
        {
            return table;
        }

        throw new InvalidOperationException($"Required generated localization table is missing: {tableKey}.");
    }
}
