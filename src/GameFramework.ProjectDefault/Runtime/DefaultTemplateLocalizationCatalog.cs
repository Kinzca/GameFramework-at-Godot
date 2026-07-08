using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Stable text keys used by the Project Default FairyGUI template.
/// </summary>
public static class DefaultTemplateLocalizationKeys
{
    /// <summary>Loading title text key.</summary>
    public const string LoadingTitle = "ui.loading.title";

    /// <summary>Loading status text key.</summary>
    public const string LoadingStatus = "ui.loading.status";

    /// <summary>Home title text key.</summary>
    public const string HomeTitle = "ui.home.title";

    /// <summary>Home subtitle text key.</summary>
    public const string HomeSubtitle = "ui.home.subtitle";

    /// <summary>Home primary guide button text key.</summary>
    public const string HomeLearnButton = "ui.home.learn_button";

    /// <summary>Home locale switch button text key.</summary>
    public const string HomeLanguageButton = "ui.home.language_button";

    /// <summary>Guide back button text key.</summary>
    public const string GuideBackButton = "ui.guide.back_button";
}

/// <summary>
/// Localized Home text snapshot used by the FairyGUI template binding host.
/// </summary>
public sealed record FairyGuiTemplateHomeTextSnapshot(
    string TitleText,
    string SubtitleText,
    string LearnButtonText,
    string LanguageButtonText,
    string LocaleKey);

/// <summary>
/// Project Default localization facade backed by generated Luban l10n tables.
/// </summary>
public sealed class DefaultTemplateLocalizationCatalog
{
    /// <summary>Default Simplified Chinese locale key.</summary>
    public const string ChineseLocaleKey = "locale.zh_cn";

    /// <summary>Default English locale key.</summary>
    public const string EnglishLocaleKey = "locale.en";

    /// <summary>Default Traditional Chinese locale key.</summary>
    public const string TraditionalChineseLocaleKey = "locale.zh_tw";

    /// <summary>Default Japanese locale key.</summary>
    public const string JapaneseLocaleKey = "locale.ja_jp";

    private const string ChineseTableKey = "l10n_localize_cn";
    private const string EnglishTableKey = "l10n_localize_en";
    private const string TraditionalChineseTableKey = "l10n_localize_tw";
    private const string JapaneseTableKey = "l10n_localize_jp";

    private static readonly IReadOnlyList<string> LocaleCycle = Array.AsReadOnly(
    [
        ChineseLocaleKey,
        TraditionalChineseLocaleKey,
        EnglishLocaleKey,
        JapaneseLocaleKey
    ]);

    private static readonly IReadOnlyDictionary<(string LocaleKey, string TextKey), string> BuiltInFallbacks =
        CreateBuiltInFallbacks();

    private readonly IConfigService? _configService;

    /// <summary>Creates a template localization catalog.</summary>
    public DefaultTemplateLocalizationCatalog(
        IConfigService? configService,
        string? initialLocaleKey = null)
    {
        _configService = configService;
        CurrentLocaleKey = NormalizeLocaleKey(initialLocaleKey);
    }

    /// <summary>Gets the current locale key.</summary>
    public string CurrentLocaleKey { get; private set; }

    /// <summary>Gets the supported locale keys in UI cycle order.</summary>
    public IReadOnlyList<string> SupportedLocaleKeys => LocaleCycle;

    /// <summary>Switches to the next supported locale and returns the selected locale key.</summary>
    public string CycleLocale()
    {
        var currentIndex = IndexOfLocale(CurrentLocaleKey);
        var nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % LocaleCycle.Count;
        CurrentLocaleKey = LocaleCycle[nextIndex];
        return CurrentLocaleKey;
    }

    /// <summary>Translates a text key for the current locale, falling back to Simplified Chinese and then the key.</summary>
    public string Translate(string textKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(textKey);
        var normalizedKey = textKey.Trim();
        if (TryReadGeneratedText(CurrentLocaleKey, normalizedKey, out var generatedText) ||
            TryReadFallbackText(CurrentLocaleKey, normalizedKey, out generatedText) ||
            TryReadGeneratedText(ChineseLocaleKey, normalizedKey, out generatedText) ||
            TryReadFallbackText(ChineseLocaleKey, normalizedKey, out generatedText))
        {
            return generatedText;
        }

        return normalizedKey;
    }

    /// <summary>Creates the localized Home text snapshot.</summary>
    public FairyGuiTemplateHomeTextSnapshot CreateHomeTextSnapshot()
    {
        return new FairyGuiTemplateHomeTextSnapshot(
            Translate(DefaultTemplateLocalizationKeys.HomeTitle),
            Translate(DefaultTemplateLocalizationKeys.HomeSubtitle),
            Translate(DefaultTemplateLocalizationKeys.HomeLearnButton),
            Translate(DefaultTemplateLocalizationKeys.HomeLanguageButton),
            CurrentLocaleKey);
    }

    /// <summary>Creates the localized framework guide sections.</summary>
    public IReadOnlyList<FairyGuiTemplateGuideSection> CreateGuideSections()
    {
        return Array.AsReadOnly(
        [
            GuideSection("boot", GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui.FrameworkGuideBinding.NavigationButton1Name),
            GuideSection("services", GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui.FrameworkGuideBinding.NavigationButton2Name),
            GuideSection("config", GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui.FrameworkGuideBinding.NavigationButton3Name),
            GuideSection("uiform", GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui.FrameworkGuideBinding.NavigationButton4Name),
            GuideSection("extension", GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui.FrameworkGuideBinding.NavigationButton5Name)
        ]);
    }

    private FairyGuiTemplateGuideSection GuideSection(string sectionId, string buttonMemberName)
    {
        var prefix = "ui.guide.section." + sectionId + ".";
        return new FairyGuiTemplateGuideSection(
            buttonMemberName,
            Translate(prefix + "nav"),
            Translate(prefix + "title"),
            Translate(prefix + "body"),
            Translate(prefix + "right_title"),
            Translate(prefix + "right_body"));
    }

    private bool TryReadGeneratedText(string localeKey, string textKey, out string text)
    {
        text = string.Empty;
        if (_configService is null || !_configService.IsLoaded)
        {
            return false;
        }

        var normalizedLocale = NormalizeLocaleKey(localeKey);
        switch (normalizedLocale)
        {
            case EnglishLocaleKey:
                if (_configService.TryGetRow<cfg.L10N.LocalizeConfig_EN>(EnglishTableKey, textKey, out var englishRow))
                {
                    text = englishRow.TextEn;
                    return !string.IsNullOrWhiteSpace(text);
                }

                return false;
            case JapaneseLocaleKey:
                if (_configService.TryGetRow<cfg.L10N.LocalizeConfig_JP>(JapaneseTableKey, textKey, out var japaneseRow))
                {
                    text = japaneseRow.TextJp;
                    return !string.IsNullOrWhiteSpace(text);
                }

                return false;
            case TraditionalChineseLocaleKey:
                if (_configService.TryGetRow<cfg.L10N.LocalizeConfig_TW>(TraditionalChineseTableKey, textKey, out var traditionalRow))
                {
                    text = traditionalRow.TextTw;
                    return !string.IsNullOrWhiteSpace(text);
                }

                return false;
            default:
                if (_configService.TryGetRow<cfg.L10N.LocalizeConfig_CN>(ChineseTableKey, textKey, out var chineseRow))
                {
                    text = chineseRow.TextCn;
                    return !string.IsNullOrWhiteSpace(text);
                }

                return false;
        }
    }

    private static bool TryReadFallbackText(string localeKey, string textKey, out string text)
    {
        if (BuiltInFallbacks.TryGetValue((NormalizeLocaleKey(localeKey), textKey), out var value))
        {
            text = value;
            return true;
        }

        text = string.Empty;
        return false;
    }

    private static int IndexOfLocale(string localeKey)
    {
        for (var index = 0; index < LocaleCycle.Count; index++)
        {
            if (string.Equals(LocaleCycle[index], localeKey, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static string NormalizeLocaleKey(string? localeKey)
    {
        var normalized = string.IsNullOrWhiteSpace(localeKey)
            ? ChineseLocaleKey
            : localeKey.Trim().ToLowerInvariant();
        return normalized switch
        {
            "locale.en_us" or "locale.en_gb" or "locale.english" => EnglishLocaleKey,
            "locale.jp" or "locale.ja" or "locale.japanese" => JapaneseLocaleKey,
            "tw" or "zh_tw" or "locale.zh_hant" or "locale.zh-hant" or "locale.tw" or "locale.traditional_chinese" => TraditionalChineseLocaleKey,
            EnglishLocaleKey or JapaneseLocaleKey or TraditionalChineseLocaleKey or ChineseLocaleKey => normalized,
            _ => ChineseLocaleKey
        };
    }

    private static IReadOnlyDictionary<(string LocaleKey, string TextKey), string> CreateBuiltInFallbacks()
    {
        var rows = new (string Key, string Cn, string En, string Tw, string Jp)[]
        {
            (DefaultTemplateLocalizationKeys.LoadingTitle, "Godot游戏框架", "Godot Game Framework", "Godot遊戲框架", "Godotゲームフレームワーク"),
            (DefaultTemplateLocalizationKeys.LoadingStatus, "框架初始化中", "Initializing framework", "框架初始化中", "フレームワーク初期化中"),
            (DefaultTemplateLocalizationKeys.HomeTitle, "Godot游戏框架", "Godot Game Framework", "Godot遊戲框架", "Godotゲームフレームワーク"),
            (DefaultTemplateLocalizationKeys.HomeSubtitle, "示例流程已准备就绪", "Sample flow is ready", "範例流程已準備完了", "サンプルフロー準備完了"),
            (DefaultTemplateLocalizationKeys.HomeLearnButton, "开始学习", "Start Guide", "開始學習", "ガイド開始"),
            (DefaultTemplateLocalizationKeys.HomeLanguageButton, "中", "EN", "繁", "日"),
            (DefaultTemplateLocalizationKeys.GuideBackButton, "返回", "Back", "返回", "戻る"),
            ("ui.guide.section.boot.nav", "启动闭环", "Boot Flow", "啟動閉環", "起動フロー"),
            ("ui.guide.section.boot.title", "从 BootScene 到 MainMenu", "From BootScene to MainMenu", "從 BootScene 到 MainMenu", "BootSceneからMainMenuへ"),
            ("ui.guide.section.boot.body", "Godot 项目入口是 BootScene 与 GameFrameworkRoot Autoload。Root 先启动 Core，再由 ProjectDefault 扩展注册默认流程：Loading、配置读取、资源解析、场景切换和 UI adapter。", "The Godot entry path is BootScene plus the GameFrameworkRoot Autoload. Root boots Core first, then ProjectDefault registers Loading, config reads, resource resolution, scene switching, and the UI adapter.", "Godot 專案入口是 BootScene 與 GameFrameworkRoot Autoload。Root 先啟動 Core，再由 ProjectDefault 擴充註冊 Loading、設定讀取、資源解析、場景切換與 UI adapter。", "Godotの入口はBootSceneとGameFrameworkRoot Autoloadです。RootがCoreを起動し、その後ProjectDefaultがLoading、設定読み込み、リソース解決、シーン切替、UI adapterを登録します。"),
            ("ui.guide.section.boot.right_title", "当前章节", "Current Step", "目前章節", "現在の項目"),
            ("ui.guide.section.boot.right_body", "先确认入口、Autoload、Default Flow 三层都在工作，再替换具体场景或 UI。", "Confirm Entry, Autoload, and Default Flow first; then replace concrete scenes or UI.", "先確認入口、Autoload、Default Flow 三層都在運作，再替換具體場景或 UI。", "Entry、Autoload、Default Flowの3層を先に確認し、その後で具体的なシーンやUIを差し替えます。"),
            ("ui.guide.section.services.nav", "服务注册", "Services", "服務註冊", "サービス"),
            ("ui.guide.section.services.title", "核心服务怎样组合", "How Core services fit together", "核心服務如何組合", "Coreサービスの組み合わせ"),
            ("ui.guide.section.services.body", "ServiceRegistry 管理 Diagnostics、EventBus、Procedure、Config、Resource、Scene、UI 等服务。Core 只保留纯 C# 合同，FairyGUI 位于 ProjectDefault adapter 边界后面。", "ServiceRegistry manages Diagnostics, EventBus, Procedure, Config, Resource, Scene, UI, and related services. Core keeps pure C# contracts; FairyGUI stays behind the ProjectDefault adapter boundary.", "ServiceRegistry 管理 Diagnostics、EventBus、Procedure、Config、Resource、Scene、UI 等服務。Core 只保留純 C# 合同，FairyGUI 位於 ProjectDefault adapter 邊界後。", "ServiceRegistryはDiagnostics、EventBus、Procedure、Config、Resource、Scene、UIなどを管理します。Coreは純粋なC#契約だけを持ち、FairyGUIはProjectDefault adapterの境界内にあります。"),
            ("ui.guide.section.services.right_title", "使用方式", "Usage", "使用方式", "使い方"),
            ("ui.guide.section.services.right_body", "新增框架能力时先注册服务合同，再用 ProjectDefault 或 Optional adapter 接入 Godot/FairyGUI 运行时。", "Add a service contract first, then connect Godot or FairyGUI through ProjectDefault or optional adapters.", "新增框架能力時先註冊服務合同，再用 ProjectDefault 或 Optional adapter 接入 Godot/FairyGUI 執行時。", "新しい機能はまずサービス契約として登録し、その後ProjectDefaultまたはOptional adapterでGodot/FairyGUI実行時へ接続します。"),
            ("ui.guide.section.config.nav", "配置资源", "Config & Resource", "設定資源", "設定とリソース"),
            ("ui.guide.section.config.title", "Luban 与 ResourceKey", "Luban and ResourceKey", "Luban 與 ResourceKey", "LubanとResourceKey"),
            ("ui.guide.section.config.body", "Luban 生成 DefaultStartupConfig，提供启动场景和 UI key。运行时通过 GF-RESOURCE 解析 key、加载资源、缓存和输出诊断，不让流程代码直接依赖 raw 路径。", "Luban generates DefaultStartupConfig with scene and UI keys. Runtime resolves keys, loads resources, caches them, and reports diagnostics through GF-RESOURCE instead of hard-coding raw paths.", "Luban 產生 DefaultStartupConfig，提供啟動場景與 UI key。執行時透過 GF-RESOURCE 解析 key、載入資源、快取並輸出診斷，不讓流程程式直接依賴 raw path。", "Lubanは起動シーンとUI keyを持つDefaultStartupConfigを生成します。実行時はGF-RESOURCEがkey解決、読み込み、キャッシュ、診断を行い、フローコードがraw pathへ直接依存しないようにします。"),
            ("ui.guide.section.config.right_title", "修改入口", "Where to change it", "修改入口", "変更場所"),
            ("ui.guide.section.config.right_body", "要换启动页或主界面，优先改配置表和资源目录，再让 Procedure 继续按 key 驱动。", "To replace startup or main screens, update config tables and resource catalog first, then let Procedure keep driving by key.", "要更換啟動頁或主界面，優先修改設定表與資源目錄，再讓 Procedure 繼續按 key 驅動。", "起動画面やメイン画面を変える場合は、先に設定表とリソースカタログを更新し、Procedureはkey駆動のままにします。"),
            ("ui.guide.section.uiform.nav", "UIForm", "UIForm", "UIForm", "UIForm"),
            ("ui.guide.section.uiform.title", "打开、关闭与绑定", "Open, close, and bind", "開啟、關閉與綁定", "開く、閉じる、バインド"),
            ("ui.guide.section.uiform.body", "UIForm 通过 IUiService 打开/关闭。生成绑定只在 ProjectDefault 层描述成员名，具体 FairyGUI 节点由 host 处理，Core 不暴露 FairyGUI 类型。", "UIForms open and close through IUiService. Generated bindings describe member names only in ProjectDefault; the host handles concrete FairyGUI nodes, and Core never exposes FairyGUI types.", "UIForm 透過 IUiService 開啟/關閉。產生的綁定只在 ProjectDefault 層描述成員名，具體 FairyGUI 節點由 host 處理，Core 不暴露 FairyGUI 型別。", "UIFormはIUiServiceで開閉します。生成バインドはProjectDefault層でメンバー名だけを表し、具体的なFairyGUIノードはhostが処理し、CoreはFairyGUI型を公開しません。"),
            ("ui.guide.section.uiform.right_title", "导航规则", "Navigation Rule", "導航規則", "ナビゲーション"),
            ("ui.guide.section.uiform.right_body", "Home 的按钮进入 Guide；Guide 的 backBtn 返回 Home。导航走 UIForm lifecycle，不写进 Procedure 或原始 FairyGUI 回调。", "Home opens Guide; Guide backBtn returns to Home. Navigation goes through UIForm lifecycle instead of Procedure or raw FairyGUI callbacks.", "Home 的按鈕進入 Guide；Guide 的 backBtn 返回 Home。導航走 UIForm lifecycle，不寫進 Procedure 或原始 FairyGUI callback。", "HomeのボタンでGuideへ移動し、GuideのbackBtnでHomeへ戻ります。遷移はProcedureや生のFairyGUI callbackではなくUIForm lifecycleを通ります。"),
            ("ui.guide.section.extension.nav", "扩展边界", "Extension Boundary", "擴充邊界", "拡張境界"),
            ("ui.guide.section.extension.title", "继续扩展框架", "Extend the framework safely", "繼續擴充框架", "安全に拡張する"),
            ("ui.guide.section.extension.body", "后续输入、音频、相机、本地化、资源版本和构建发布都应保持相同边界：Core 负责合同和诊断，ProjectDefault 负责默认实现，插件能力通过 adapter 替换。", "Input, audio, camera, localization, resource versioning, and build/release should keep the same boundary: Core owns contracts and diagnostics, ProjectDefault owns defaults, and plugins are replaceable through adapters.", "後續輸入、音訊、相機、本地化、資源版本與建置發布都應保持相同邊界：Core 負責合同與診斷，ProjectDefault 負責預設實作，插件能力透過 adapter 替換。", "入力、音声、カメラ、ローカライズ、リソースバージョン、ビルド/リリースも同じ境界を保ちます。Coreは契約と診断、ProjectDefaultは既定実装、プラグインはadapterで差し替えます。"),
            ("ui.guide.section.extension.right_title", "下一步", "Next Step", "下一步", "次の一歩"),
            ("ui.guide.section.extension.right_body", "先完成默认模板闭环，再进入生产 UIForm、Localization refresh 与发布门禁。", "Finish the default template loop first, then move into production UIForm, localization refresh, and release gates.", "先完成預設模板閉環，再進入正式 UIForm、Localization refresh 與發布門禁。", "まず既定テンプレートの一連の流れを完成させ、その後に本番UIForm、Localization refresh、リリースゲートへ進みます。")
        };

        var map = new Dictionary<(string LocaleKey, string TextKey), string>();
        foreach (var row in rows)
        {
            map[(ChineseLocaleKey, row.Key)] = row.Cn;
            map[(EnglishLocaleKey, row.Key)] = row.En;
            map[(TraditionalChineseLocaleKey, row.Key)] = row.Tw;
            map[(JapaneseLocaleKey, row.Key)] = row.Jp;
        }

        return map;
    }
}
