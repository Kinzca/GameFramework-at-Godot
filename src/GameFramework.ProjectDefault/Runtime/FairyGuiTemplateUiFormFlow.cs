using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default binding status for migrated FairyGUI template UIForms.
/// </summary>
public enum FairyGuiTemplateUiFormBindingStatus
{
    /// <summary>The host applied the binding successfully.</summary>
    Bound,

    /// <summary>The generated binding member could not be found on the concrete UIForm.</summary>
    MissingMember,

    /// <summary>The requested navigation button or target UIForm could not be bound.</summary>
    MissingNavigationTarget,

    /// <summary>The UIForm could not be opened before binding.</summary>
    OpenFailed,

    /// <summary>The binding host rejected the operation for another reason.</summary>
    Failed
}

/// <summary>
/// Plain result returned by Project Default FairyGUI template binding.
/// </summary>
public sealed record FairyGuiTemplateUiFormBindingResult
{
    /// <summary>Creates a binding result.</summary>
    public FairyGuiTemplateUiFormBindingResult(
        FairyGuiTemplateUiFormBindingStatus status,
        string? errorCode,
        string message,
        string? memberName = null,
        UiOpenResult? openResult = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Binding status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status == FairyGuiTemplateUiFormBindingStatus.Bound && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful binding results cannot include an error code.", nameof(errorCode));
        }

        if (status != FairyGuiTemplateUiFormBindingStatus.Bound && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed binding results must include an error code.", nameof(errorCode));
        }

        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        MemberName = string.IsNullOrWhiteSpace(memberName) ? null : memberName.Trim();
        OpenResult = openResult;
    }

    /// <summary>Gets whether the binding succeeded.</summary>
    public bool Succeeded => Status == FairyGuiTemplateUiFormBindingStatus.Bound;

    /// <summary>Gets the binding status.</summary>
    public FairyGuiTemplateUiFormBindingStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when binding failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the readable binding message.</summary>
    public string Message { get; }

    /// <summary>Gets the generated member or button involved in the result.</summary>
    public string? MemberName { get; }

    /// <summary>Gets the UI open result that produced the handle used for binding, when an open was attempted.</summary>
    public UiOpenResult? OpenResult { get; }

    /// <summary>Gets the opened UI handle used for binding, when available.</summary>
    public UiHandle? Handle => OpenResult?.Handle;

    /// <summary>Creates a successful binding result.</summary>
    public static FairyGuiTemplateUiFormBindingResult Bound(string message = "FairyGUI template UIForm binding applied.")
    {
        return new FairyGuiTemplateUiFormBindingResult(
            FairyGuiTemplateUiFormBindingStatus.Bound,
            errorCode: null,
            message);
    }

    /// <summary>Creates a missing-member binding result.</summary>
    public static FairyGuiTemplateUiFormBindingResult MissingMember(string memberName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberName);
        return new FairyGuiTemplateUiFormBindingResult(
            FairyGuiTemplateUiFormBindingStatus.MissingMember,
            "gf.ui.fairygui.uiform.binding_member_missing",
            $"FairyGUI template binding member `{memberName.Trim()}` is missing.",
            memberName);
    }

    /// <summary>Creates a missing-navigation binding result.</summary>
    public static FairyGuiTemplateUiFormBindingResult MissingNavigationTarget(string memberName, string targetUiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(memberName);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetUiKey);
        return new FairyGuiTemplateUiFormBindingResult(
            FairyGuiTemplateUiFormBindingStatus.MissingNavigationTarget,
            "gf.ui.fairygui.uiform.navigation_target_missing",
            $"FairyGUI template navigation `{memberName.Trim()}` could not target `{targetUiKey.Trim()}`.",
            memberName);
    }

    /// <summary>Creates an open-failed binding result.</summary>
    public static FairyGuiTemplateUiFormBindingResult OpenFailed(string errorCode, string message)
    {
        return new FairyGuiTemplateUiFormBindingResult(
            FairyGuiTemplateUiFormBindingStatus.OpenFailed,
            errorCode,
            message);
    }

    /// <summary>Creates a generic failed binding result.</summary>
    public static FairyGuiTemplateUiFormBindingResult Failed(string errorCode, string message, string? memberName = null)
    {
        return new FairyGuiTemplateUiFormBindingResult(
            FairyGuiTemplateUiFormBindingStatus.Failed,
            errorCode,
            message,
            memberName);
    }

    /// <summary>Creates a copy that preserves this binding result and attaches the open result that produced it.</summary>
    public FairyGuiTemplateUiFormBindingResult WithOpenResult(UiOpenResult openResult)
    {
        ArgumentNullException.ThrowIfNull(openResult);
        return new FairyGuiTemplateUiFormBindingResult(
            Status,
            ErrorCode,
            Message,
            MemberName,
            openResult);
    }
}

/// <summary>
/// Navigation result for Project Default FairyGUI template UIForms.
/// </summary>
public enum FairyGuiTemplateUiFormNavigationStatus
{
    /// <summary>The navigation chain closed/opened the target and bound its required controls.</summary>
    Completed,

    /// <summary>The source form could not be closed.</summary>
    CloseFailed,

    /// <summary>The target form could not be opened.</summary>
    OpenFailed,

    /// <summary>The target form opened but required binding did not complete.</summary>
    BindingFailed
}

/// <summary>
/// Plain navigation result for Home/Guide template UIForms.
/// </summary>
public sealed record FairyGuiTemplateUiFormNavigationResult
{
    /// <summary>Creates a navigation result.</summary>
    public FairyGuiTemplateUiFormNavigationResult(
        FairyGuiTemplateUiFormNavigationStatus status,
        string sourceUiKey,
        string targetUiKey,
        string? errorCode,
        string message,
        UiOpenResult? openResult = null,
        UiCloseResult? closeResult = null,
        IReadOnlyList<FairyGuiTemplateUiFormBindingResult>? bindingResults = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Navigation status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourceUiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetUiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (status == FairyGuiTemplateUiFormNavigationStatus.Completed && !string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Successful navigation cannot include an error code.", nameof(errorCode));
        }

        if (status != FairyGuiTemplateUiFormNavigationStatus.Completed && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed navigation must include an error code.", nameof(errorCode));
        }

        SourceUiKey = UiKey.Require(sourceUiKey);
        TargetUiKey = UiKey.Require(targetUiKey);
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        OpenResult = openResult;
        CloseResult = closeResult;
        BindingResults = Array.AsReadOnly((bindingResults ?? []).ToArray());
    }

    /// <summary>Gets whether navigation completed.</summary>
    public bool Succeeded => Status == FairyGuiTemplateUiFormNavigationStatus.Completed;

    /// <summary>Gets the navigation status.</summary>
    public FairyGuiTemplateUiFormNavigationStatus Status { get; }

    /// <summary>Gets the source UI key.</summary>
    public string SourceUiKey { get; }

    /// <summary>Gets the target UI key.</summary>
    public string TargetUiKey { get; }

    /// <summary>Gets the stable diagnostic code on failure.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the readable navigation message.</summary>
    public string Message { get; }

    /// <summary>Gets the target open result, when attempted.</summary>
    public UiOpenResult? OpenResult { get; }

    /// <summary>Gets the source close result, when attempted.</summary>
    public UiCloseResult? CloseResult { get; }

    /// <summary>Gets binding results produced after the target opened.</summary>
    public IReadOnlyList<FairyGuiTemplateUiFormBindingResult> BindingResults { get; }
}

/// <summary>
/// Loading status passed to the generated Loading UIForm binding.
/// </summary>
public sealed record FairyGuiTemplateLoadingStatus
{
    /// <summary>Creates a loading status snapshot.</summary>
    public FairyGuiTemplateLoadingStatus(int progressPercent, string statusText)
    {
        ProgressPercent = Math.Clamp(progressPercent, 0, 100);
        StatusText = string.IsNullOrWhiteSpace(statusText) ? string.Empty : statusText.Trim();
    }

    /// <summary>Gets the clamped 0-100 loading percent.</summary>
    public int ProgressPercent { get; }

    /// <summary>Gets adapter-local status text. It is not written over unrelated template copy.</summary>
    public string StatusText { get; }

    /// <summary>Gets the numeric percent text used by the template's percent field.</summary>
    public string PercentText => ProgressPercent.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%";
}

/// <summary>
/// Binding request for the Loading template UIForm.
/// </summary>
public sealed record FairyGuiTemplateLoadingBindingRequest(
    UiHandle Handle,
    string TitleTextMemberName,
    string LoadingTextMemberName,
    string ProgressBarMemberName,
    string PercentTextMemberName,
    string TitleText,
    string LoadingText,
    FairyGuiTemplateLoadingStatus Status);

/// <summary>
/// Binding request for localized Home template text fields and button titles.
/// </summary>
public sealed record FairyGuiTemplateHomeTextBindingRequest(
    UiHandle Handle,
    string TitleTextMemberName,
    string SubtitleTextMemberName,
    string LearnButtonMemberName,
    string LanguageButtonMemberName,
    FairyGuiTemplateHomeTextSnapshot Text);

/// <summary>
/// Binding request for the Home locale switch button.
/// </summary>
public sealed record FairyGuiTemplateLanguageSwitchBindingRequest(
    UiHandle Handle,
    string LanguageButtonMemberName,
    Func<CancellationToken, Task> SwitchLocaleAsync);

/// <summary>
/// Binding request for template navigation buttons.
/// </summary>
public sealed record FairyGuiTemplateNavigationBindingRequest(
    UiHandle Handle,
    string ButtonMemberName,
    string TargetUiKey,
    Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>> NavigateAsync);

/// <summary>
/// One framework guide section bound into the migrated Guide template body.
/// </summary>
public sealed record FairyGuiTemplateGuideSection(
    string NavigationButtonMemberName,
    string NavigationTitle,
    string MainContentTitle,
    string MainContentBody,
    string RightInfoTitle,
    string RightInfoBody);

/// <summary>
/// Binding request for the Guide template UIForm body fields.
/// </summary>
public sealed record FairyGuiTemplateGuideContentBindingRequest(
    UiHandle Handle,
    string BackButtonMemberName,
    string BackButtonText,
    string LeftNavigationMemberName,
    string MainContentMemberName,
    string RightInfoMemberName,
    string MainContentTitleMemberName,
    string MainContentBodyMemberName,
    string RightInfoTitleMemberName,
    string RightInfoBodyMemberName,
    IReadOnlyList<FairyGuiTemplateGuideSection> Sections);

/// <summary>
/// Project Default seam used by the concrete FairyGUI host to bind generated members.
/// </summary>
public interface IFairyGuiTemplateUiFormBindingHost
{
    /// <summary>Binds Loading progress and numeric percent fields.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
        FairyGuiTemplateLoadingBindingRequest request,
        CancellationToken cancellationToken);

    /// <summary>Binds localized Home text fields and button titles.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
        FairyGuiTemplateHomeTextBindingRequest request,
        CancellationToken cancellationToken);

    /// <summary>Binds Home navigation to Guide.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken);

    /// <summary>Binds Home locale switch action.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
        FairyGuiTemplateLanguageSwitchBindingRequest request,
        CancellationToken cancellationToken);

    /// <summary>Binds Guide body/readme fields.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
        FairyGuiTemplateGuideContentBindingRequest request,
        CancellationToken cancellationToken);

    /// <summary>Binds Guide back navigation to Home.</summary>
    Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken);
}

/// <summary>
/// Adapter-local controller that wires generated FairyGUI template bindings to Core UI lifecycle calls.
/// </summary>
public sealed class FairyGuiTemplateUiFormFlow
{
    private readonly IUiService _uiService;
    private readonly IFairyGuiTemplateUiFormBindingHost _bindingHost;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly DefaultTemplateLocalizationCatalog _localizationCatalog;
    private readonly IReadOnlyList<FairyGuiTemplateGuideSection>? _guideSectionsOverride;
    private readonly Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? _homeToGuideNavigation;
    private readonly Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? _guideToHomeNavigation;
    private readonly IEventBus? _eventBus;
    private readonly IDefaultUiThreadDispatcher _uiThreadDispatcher;
    private readonly object _localeRefreshSync = new();
    private IEventSubscription? _localeChangedSubscription;
    private IEventSubscription? _homeClosedSubscription;
    private UiHandle? _visibleHomeHandle;
    private Task _lastLocaleRefreshTask = Task.CompletedTask;
    private int _homeLocaleGeneration;

    /// <summary>Creates a template UIForm flow controller.</summary>
    public FairyGuiTemplateUiFormFlow(
        IUiService uiService,
        IFairyGuiTemplateUiFormBindingHost bindingHost,
        IFrameworkDiagnostics? diagnostics = null,
        IReadOnlyList<FairyGuiTemplateGuideSection>? guideSections = null,
        DefaultTemplateLocalizationCatalog? localizationCatalog = null,
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? homeToGuideNavigation = null,
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>>? guideToHomeNavigation = null,
        IEventBus? eventBus = null,
        IDefaultUiThreadDispatcher? uiThreadDispatcher = null)
    {
        _uiService = uiService ?? throw new ArgumentNullException(nameof(uiService));
        _bindingHost = bindingHost ?? throw new ArgumentNullException(nameof(bindingHost));
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _localizationCatalog = localizationCatalog ?? new DefaultTemplateLocalizationCatalog(configService: null);
        _guideSectionsOverride = guideSections is null ? null : Array.AsReadOnly(guideSections.ToArray());
        _homeToGuideNavigation = homeToGuideNavigation;
        _guideToHomeNavigation = guideToHomeNavigation;
        _eventBus = eventBus;
        if (eventBus is not null && uiThreadDispatcher is null)
        {
            throw new ArgumentNullException(
                nameof(uiThreadDispatcher),
                "A UI-thread dispatcher is required when locale events can refresh FairyGUI bindings.");
        }

        _uiThreadDispatcher = uiThreadDispatcher ?? new ImmediateDefaultUiThreadDispatcher();
    }

    /// <summary>Gets the default generated-binding descriptors for Loading, Home, and Guide.</summary>
    public static IReadOnlyList<FairyGuiUiFormDescriptor> CreateDefaultDescriptors()
    {
        return Array.AsReadOnly(
        [
            new FairyGuiUiFormDescriptor(
                FrameworkLoadingBinding.UiKey,
                UiLayer.Loading,
                FrameworkLoadingBinding.UiKey,
                FrameworkLoadingBinding.PackageName,
                FrameworkLoadingBinding.ComponentName,
                nameof(FrameworkLoadingBinding)),
            new FairyGuiUiFormDescriptor(
                FrameworkHomeBinding.UiKey,
                UiLayer.Screen,
                FrameworkHomeBinding.UiKey,
                FrameworkHomeBinding.PackageName,
                FrameworkHomeBinding.ComponentName,
                nameof(FrameworkHomeBinding)),
            new FairyGuiUiFormDescriptor(
                FrameworkGuideBinding.UiKey,
                UiLayer.Screen,
                FrameworkGuideBinding.UiKey,
                FrameworkGuideBinding.PackageName,
                FrameworkGuideBinding.ComponentName,
                nameof(FrameworkGuideBinding))
        ]);
    }

    /// <summary>Gets the default guide/readme sections for the Godot framework template.</summary>
    public static IReadOnlyList<FairyGuiTemplateGuideSection> CreateDefaultGuideSections()
    {
        return Array.AsReadOnly(
        [
            new FairyGuiTemplateGuideSection(
                FrameworkGuideBinding.NavigationButton1Name,
                "启动闭环",
                "从 CoreBootstrap 到 MainMenu",
                "Godot 项目入口是 CoreBootstrap 与 GameFrameworkRoot Autoload。Root 先启动 Core，再由 ProjectDefault 扩展注册默认流程：Loading、配置读取、资源解析、场景切换和 UI adapter。",
                "当前章节",
                "先确认入口、Autoload、Default Flow 三层都在工作，再替换具体场景或 UI。"),
            new FairyGuiTemplateGuideSection(
                FrameworkGuideBinding.NavigationButton2Name,
                "服务注册",
                "核心服务怎样组合",
                "ServiceRegistry 管理 Diagnostics、EventBus、Procedure、Config、Resource、Scene、UI 等服务。Core 只保留纯 C# 合同，FairyGUI 位于 ProjectDefault adapter 边界后面。",
                "使用方式",
                "新增框架能力时先注册服务合同，再用 ProjectDefault 或 Optional adapter 接入 Godot/FairyGUI 运行时。"),
            new FairyGuiTemplateGuideSection(
                FrameworkGuideBinding.NavigationButton3Name,
                "配置资源",
                "Luban 与 ResourceKey",
                "Luban 生成 DefaultStartupConfig，提供启动场景和 UI key。运行时通过 GF-RESOURCE 解析 key、加载资源、缓存和输出诊断，不让流程代码直接依赖 raw 路径。",
                "修改入口",
                "要换启动页或主界面，优先改配置表和资源目录，再让 Procedure 继续按 key 驱动。"),
            new FairyGuiTemplateGuideSection(
                FrameworkGuideBinding.NavigationButton4Name,
                "UIForm",
                "打开、关闭与绑定",
                "UIForm 通过 IUiService 打开/关闭。生成绑定只在 ProjectDefault 层描述成员名，具体 FairyGUI 节点由 host 处理，Core 不暴露 FairyGUI 类型。",
                "导航规则",
                "Home 的按钮进入 Guide；Guide 的 backBtn 返回 Home。导航走 UIForm lifecycle，不写进 Procedure 或原始 FairyGUI 回调。"),
            new FairyGuiTemplateGuideSection(
                FrameworkGuideBinding.NavigationButton5Name,
                "扩展边界",
                "继续扩展框架",
                "后续输入、音频、相机、本地化、资源版本和构建发布都应保持相同边界：Core 负责合同和诊断，ProjectDefault 负责默认实现，插件能力通过 adapter 替换。",
                "下一步",
                "先完成默认模板闭环，再进入生产 UIForm、Localization refresh、完整 HUD 与发布门禁。")
        ]);
    }

    /// <summary>Opens Loading and binds progress/percent members through the generated binding names.</summary>
    public async Task<FairyGuiTemplateUiFormBindingResult> OpenLoadingAsync(
        FairyGuiTemplateLoadingStatus status,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(status);
        var opened = await _uiService
            .OpenAsync(FrameworkLoadingBinding.UiKey, new UiOpenOptions(UiLayer.Loading), cancellationToken)
            ;
        if (opened.Handle is null)
        {
            var failed = FairyGuiTemplateUiFormBindingResult.OpenFailed(
                opened.ErrorCode ?? "gf.ui.fairygui.uiform.loading_open_failed",
                opened.Message).WithOpenResult(opened);
            EmitBindingDiagnostic(
                failed,
                FrameworkLoadingBinding.UiKey,
                UiLayer.Loading,
                "FairyGUI Loading UIForm open failed");
            return failed;
        }

        var request = new FairyGuiTemplateLoadingBindingRequest(
            opened.Handle,
            FrameworkLoadingBinding.TitleTextName,
            FrameworkLoadingBinding.LoadingTextName,
            FrameworkLoadingBinding.ProgressBarName,
            FrameworkLoadingBinding.PercentTextName,
            _localizationCatalog.Translate(DefaultTemplateLocalizationKeys.LoadingTitle),
            _localizationCatalog.Translate(DefaultTemplateLocalizationKeys.LoadingStatus),
            status);
        var binding = await BindAndDiagnoseAsync(
            () => _bindingHost.BindLoadingAsync(request, cancellationToken),
            FrameworkLoadingBinding.UiKey,
            UiLayer.Loading,
            "FairyGUI Loading binding failed",
            cancellationToken);
        return binding.WithOpenResult(opened);
    }

    /// <summary>Opens Home and binds the generated Home navigation button to Guide.</summary>
    public async Task<FairyGuiTemplateUiFormBindingResult> OpenHomeAsync(CancellationToken cancellationToken)
    {
        var opened = await _uiService
            .OpenAsync(FrameworkHomeBinding.UiKey, new UiOpenOptions(UiLayer.Screen), cancellationToken)
            ;
        if (opened.Handle is null)
        {
            var failed = FairyGuiTemplateUiFormBindingResult.OpenFailed(
                opened.ErrorCode ?? "gf.ui.fairygui.uiform.home_open_failed",
                opened.Message).WithOpenResult(opened);
            EmitBindingDiagnostic(
                failed,
                FrameworkHomeBinding.UiKey,
                UiLayer.Screen,
                "FairyGUI Home UIForm open failed");
            return failed;
        }

        var text = await BindAndDiagnoseAsync(
            () => _bindingHost.BindHomeTextAsync(CreateHomeTextRequest(opened.Handle), cancellationToken),
            FrameworkHomeBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Home localized text binding failed",
            cancellationToken);
        var request = new FairyGuiTemplateNavigationBindingRequest(
            opened.Handle,
            FrameworkHomeBinding.LearnButtonName,
            FrameworkGuideBinding.UiKey,
            _homeToGuideNavigation ?? NavigateHomeToGuideAsync);
        var navigation = await BindAndDiagnoseAsync(
            () => _bindingHost.BindHomeNavigationAsync(request, cancellationToken),
            FrameworkHomeBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Home navigation binding failed",
            cancellationToken);
        var language = await BindAndDiagnoseAsync(
            () => _bindingHost.BindHomeLanguageSwitchAsync(
                new FairyGuiTemplateLanguageSwitchBindingRequest(
                    opened.Handle,
                    FrameworkHomeBinding.LanguageButtonName,
                    ct => SwitchLocaleAndRefreshHomeAsync(opened.Handle, ct)),
                cancellationToken),
            FrameworkHomeBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Home language switch binding failed",
            cancellationToken);
        var result = FirstBindingFailureOrBound(
            [text, navigation, language],
            "FairyGUI Home text, navigation, and locale switch binding applied.")
            .WithOpenResult(opened);
        if (result.Succeeded)
        {
            ActivateHomeLocaleRefresh(opened.Handle);
        }

        return result;
    }

    /// <summary>Opens Guide and binds content plus the generated back button.</summary>
    public Task<FairyGuiTemplateUiFormNavigationResult> OpenGuideAsync(CancellationToken cancellationToken)
    {
        return OpenGuideFromSourceAsync(FrameworkHomeBinding.UiKey, closeHomeFirst: true, cancellationToken);
    }

    /// <summary>Opens Guide and binds it without closing Home first; callers own source-screen close and route commit ordering.</summary>
    public Task<FairyGuiTemplateUiFormNavigationResult> OpenGuideWithoutClosingHomeAsync(CancellationToken cancellationToken)
    {
        return OpenGuideFromSourceAsync(FrameworkHomeBinding.UiKey, closeHomeFirst: false, cancellationToken);
    }

    /// <summary>Navigates from Home to Guide through Core UI lifecycle calls.</summary>
    public async Task<FairyGuiTemplateUiFormNavigationResult> NavigateHomeToGuideAsync(CancellationToken cancellationToken)
    {
        var close = await CloseIfOpenAsync(
            FrameworkHomeBinding.UiKey,
            reason: "home-to-guide",
            cancellationToken);
        if (IsBlockingCloseFailure(close))
        {
            return NavigationCloseFailed(
                FrameworkHomeBinding.UiKey,
                FrameworkGuideBinding.UiKey,
                close!,
                "FairyGUI Home close failed before Guide navigation");
        }

        return await OpenGuideFromSourceAsync(
            FrameworkHomeBinding.UiKey,
            closeHomeFirst: false,
            cancellationToken);
    }

    /// <summary>Navigates from Guide back to Home through Core UI lifecycle calls.</summary>
    public async Task<FairyGuiTemplateUiFormNavigationResult> NavigateGuideToHomeAsync(CancellationToken cancellationToken)
    {
        var close = await CloseIfOpenAsync(
            FrameworkGuideBinding.UiKey,
            reason: "guide-to-home",
            cancellationToken);
        if (IsBlockingCloseFailure(close))
        {
            return NavigationCloseFailed(
                FrameworkGuideBinding.UiKey,
                FrameworkHomeBinding.UiKey,
                close!,
                "FairyGUI Guide close failed before Home navigation");
        }

        var binding = await OpenHomeAsync(cancellationToken);
        if (!binding.Succeeded)
        {
            return NavigationBindingFailed(
                FrameworkGuideBinding.UiKey,
                FrameworkHomeBinding.UiKey,
                binding.OpenResult,
                close,
                [binding],
                "FairyGUI Home binding failed after Guide back navigation");
        }

        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.Completed,
            FrameworkGuideBinding.UiKey,
            FrameworkHomeBinding.UiKey,
            errorCode: null,
            "FairyGUI Guide back navigation opened Home.",
            binding.OpenResult,
            close,
            bindingResults: [binding]);
    }

    private async Task<FairyGuiTemplateUiFormNavigationResult> OpenGuideFromSourceAsync(
        string sourceUiKey,
        bool closeHomeFirst,
        CancellationToken cancellationToken)
    {
        UiCloseResult? close = null;
        if (closeHomeFirst)
        {
            close = await CloseIfOpenAsync(
                FrameworkHomeBinding.UiKey,
                reason: "home-to-guide",
                cancellationToken);
            if (IsBlockingCloseFailure(close))
            {
                return NavigationCloseFailed(
                    sourceUiKey,
                    FrameworkGuideBinding.UiKey,
                    close!,
                    "FairyGUI Home close failed before Guide open");
            }
        }

        var opened = await _uiService
            .OpenAsync(FrameworkGuideBinding.UiKey, new UiOpenOptions(UiLayer.Screen), cancellationToken)
            ;
        if (opened.Handle is null)
        {
            EmitNavigationDiagnostic(
                opened.ErrorCode ?? "gf.ui.fairygui.uiform.guide_open_failed",
                sourceUiKey,
                FrameworkGuideBinding.UiKey,
                UiLayer.Screen,
                "FairyGUI Guide UIForm open failed",
                opened.Message);
            return new FairyGuiTemplateUiFormNavigationResult(
                FairyGuiTemplateUiFormNavigationStatus.OpenFailed,
                sourceUiKey,
                FrameworkGuideBinding.UiKey,
                opened.ErrorCode ?? "gf.ui.fairygui.uiform.guide_open_failed",
                opened.Message,
                opened,
                close);
        }

        var content = await BindAndDiagnoseAsync(
            () => _bindingHost.BindGuideContentAsync(CreateGuideContentRequest(opened.Handle), cancellationToken),
            FrameworkGuideBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Guide content binding failed",
            cancellationToken);
        var back = await BindAndDiagnoseAsync(
            () => _bindingHost.BindGuideBackNavigationAsync(
                new FairyGuiTemplateNavigationBindingRequest(
                    opened.Handle,
                    FrameworkGuideBinding.BackButtonName,
                    FrameworkHomeBinding.UiKey,
                    _guideToHomeNavigation ?? NavigateGuideToHomeAsync),
                cancellationToken),
            FrameworkGuideBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Guide back navigation binding failed",
            cancellationToken);

        if (!content.Succeeded || !back.Succeeded)
        {
            var rollbackClose = await CloseIfOpenAsync(
                FrameworkGuideBinding.UiKey,
                reason: "guide-binding-failed",
                cancellationToken);
            var restoreHome = closeHomeFirst
                ? await OpenHomeAsync(cancellationToken)
                : FairyGuiTemplateUiFormBindingResult.Bound(
                    "FairyGUI Home remained open after Guide binding rollback.");

            var bindingResults = new[] { content, back, restoreHome };
            return NavigationBindingFailed(
                sourceUiKey,
                FrameworkGuideBinding.UiKey,
                opened,
                IsBlockingCloseFailure(rollbackClose) ? rollbackClose : close,
                bindingResults,
                "FairyGUI Guide binding failed after open");
        }

        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.Completed,
            sourceUiKey,
            FrameworkGuideBinding.UiKey,
            errorCode: null,
            "FairyGUI Home navigation opened Guide and bound Guide back navigation.",
            opened,
            close,
            [content, back]);
    }

    private FairyGuiTemplateGuideContentBindingRequest CreateGuideContentRequest(UiHandle handle)
    {
        return new FairyGuiTemplateGuideContentBindingRequest(
            handle,
            FrameworkGuideBinding.BackButtonName,
            _localizationCatalog.Translate(DefaultTemplateLocalizationKeys.GuideBackButton),
            FrameworkGuideBinding.LeftNavigationName,
            FrameworkGuideBinding.MainContentName,
            FrameworkGuideBinding.RightInfoName,
            FrameworkGuideBinding.MainContentTitleName,
            FrameworkGuideBinding.MainContentBodyName,
            FrameworkGuideBinding.RightInfoTitleName,
            FrameworkGuideBinding.RightInfoBodyName,
            GetGuideSections());
    }

    private FairyGuiTemplateHomeTextBindingRequest CreateHomeTextRequest(UiHandle handle)
    {
        return new FairyGuiTemplateHomeTextBindingRequest(
            handle,
            FrameworkHomeBinding.TitleTextName,
            FrameworkHomeBinding.SubtitleTextName,
            FrameworkHomeBinding.LearnButtonName,
            FrameworkHomeBinding.LanguageButtonName,
            _localizationCatalog.CreateHomeTextSnapshot());
    }

    private IReadOnlyList<FairyGuiTemplateGuideSection> GetGuideSections()
    {
        return _guideSectionsOverride ?? _localizationCatalog.CreateGuideSections();
    }

    private async Task SwitchLocaleAndRefreshHomeAsync(
        UiHandle handle,
        CancellationToken cancellationToken)
    {
        var localeChange = await _localizationCatalog
            .CycleLocaleAsync(cancellationToken);
        if (!localeChange.Succeeded)
        {
            _diagnostics.Warn(
                localeChange.ErrorCode ?? LocalizationService.LocaleRejectedCode,
                "FairyGUI Home locale refresh was skipped because GF-LOCALIZATION rejected the locale change.");
            return;
        }

        if (_eventBus is null)
        {
            await RefreshVisibleHomeTextAsync(handle);
            return;
        }

        Task refreshTask;
        lock (_localeRefreshSync)
        {
            refreshTask = _lastLocaleRefreshTask;
        }

        if (!refreshTask.IsCompleted)
        {
            await refreshTask;
        }
    }

    private void ActivateHomeLocaleRefresh(UiHandle handle)
    {
        DeactivateHomeLocaleRefresh();
        lock (_localeRefreshSync)
        {
            _visibleHomeHandle = handle;
        }

        if (_eventBus is null)
        {
            return;
        }

        _localeChangedSubscription = _eventBus.Subscribe<LocaleChangedEvent>(
            this,
            _ => QueueVisibleHomeLocaleRefresh(),
            new EventSubscriptionOptions(diagnosticName: "project-default-home-locale-refresh"));
        _homeClosedSubscription = _eventBus.Subscribe<UiClosedEvent>(
            this,
            closed =>
            {
                bool closesVisibleHome;
                lock (_localeRefreshSync)
                {
                    closesVisibleHome = _visibleHomeHandle is { } visible &&
                        closed.InstanceId == visible.InstanceId;
                }

                if (closesVisibleHome)
                {
                    DeactivateHomeLocaleRefresh();
                }
            },
            new EventSubscriptionOptions(diagnosticName: "project-default-home-close-cleanup"));
    }

    private void QueueVisibleHomeLocaleRefresh()
    {
        lock (_localeRefreshSync)
        {
            if (_visibleHomeHandle is not { } visibleHandle)
            {
                return;
            }

            var generation = _homeLocaleGeneration;
            var previousRefresh = _lastLocaleRefreshTask;
            _lastLocaleRefreshTask = RunQueuedHomeLocaleRefreshAsync(
                previousRefresh,
                visibleHandle,
                generation);
        }
    }

    private async Task RunQueuedHomeLocaleRefreshAsync(
        Task previousRefresh,
        UiHandle handle,
        int generation)
    {
        try
        {
            await previousRefresh;
            await _uiThreadDispatcher.DispatchAsync(
                () => RefreshHomeTextIfCurrentAsync(handle, generation));
        }
        catch (Exception ex)
        {
            _diagnostics.Warn(
                "gf.ui.fairygui.uiform.locale_refresh_exception",
                $"FairyGUI Home locale refresh failed with {ex.GetType().Name}.");
        }
    }

    private Task RefreshHomeTextIfCurrentAsync(UiHandle handle, int generation)
    {
        lock (_localeRefreshSync)
        {
            if (generation != _homeLocaleGeneration ||
                _visibleHomeHandle is not { } visibleHandle ||
                visibleHandle.InstanceId != handle.InstanceId)
            {
                return Task.CompletedTask;
            }
        }

        return _uiService.IsOpen(handle.UiKey)
            ? RefreshVisibleHomeTextAsync(handle)
            : Task.CompletedTask;
    }

    private async Task RefreshVisibleHomeTextAsync(UiHandle handle)
    {
        await BindAndDiagnoseAsync(
            () => _bindingHost.BindHomeTextAsync(CreateHomeTextRequest(handle), CancellationToken.None),
            FrameworkHomeBinding.UiKey,
            UiLayer.Screen,
            "FairyGUI Home localized text refresh failed",
            CancellationToken.None);
    }

    private void DeactivateHomeLocaleRefresh()
    {
        lock (_localeRefreshSync)
        {
            _homeLocaleGeneration++;
            _visibleHomeHandle = null;
        }

        _localeChangedSubscription?.Dispose();
        _localeChangedSubscription = null;
        _homeClosedSubscription?.Dispose();
        _homeClosedSubscription = null;
    }

    private static FairyGuiTemplateUiFormBindingResult FirstBindingFailureOrBound(
        IReadOnlyList<FairyGuiTemplateUiFormBindingResult> bindingResults,
        string successMessage)
    {
        ArgumentNullException.ThrowIfNull(bindingResults);
        return bindingResults.FirstOrDefault(result => !result.Succeeded) ??
            FairyGuiTemplateUiFormBindingResult.Bound(successMessage);
    }

    private async Task<FairyGuiTemplateUiFormBindingResult> BindAndDiagnoseAsync(
        Func<Task<FairyGuiTemplateUiFormBindingResult>> bind,
        string uiKey,
        UiLayer layer,
        string title,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        FairyGuiTemplateUiFormBindingResult result;
        try
        {
            result = await bind();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result = FairyGuiTemplateUiFormBindingResult.Failed(
                "gf.ui.fairygui.uiform.binding_exception",
                "FairyGUI template binding host threw: " + ex.GetType().Name);
        }

        if (!result.Succeeded)
        {
            EmitBindingDiagnostic(result, uiKey, layer, title);
        }

        return result;
    }

    private async Task<UiCloseResult?> CloseIfOpenAsync(
        string uiKey,
        string reason,
        CancellationToken cancellationToken)
    {
        if (!_uiService.IsOpen(uiKey))
        {
            return null;
        }

        var result = await _uiService
            .CloseByKeyAsync(uiKey, new UiCloseOptions(immediate: true, reason), cancellationToken)
            ;
        if (string.Equals(uiKey, FrameworkHomeBinding.UiKey, StringComparison.Ordinal) &&
            (result.Succeeded || result.Status == UiCloseStatus.NotOpen))
        {
            DeactivateHomeLocaleRefresh();
        }

        return result;
    }

    private static bool IsBlockingCloseFailure(UiCloseResult? result)
    {
        return result is not null && !result.Succeeded && result.Status != UiCloseStatus.NotOpen;
    }

    private FairyGuiTemplateUiFormNavigationResult NavigationCloseFailed(
        string sourceUiKey,
        string targetUiKey,
        UiCloseResult close,
        string title)
    {
        EmitNavigationDiagnostic(
            close.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_close_failed",
            sourceUiKey,
            targetUiKey,
            close.Handle?.Layer ?? UiLayer.Screen,
            title,
            close.Message);
        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.CloseFailed,
            sourceUiKey,
            targetUiKey,
            close.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_close_failed",
            close.Message,
            closeResult: close);
    }

    private FairyGuiTemplateUiFormNavigationResult NavigationBindingFailed(
        string sourceUiKey,
        string targetUiKey,
        UiOpenResult? openResult,
        UiCloseResult? closeResult,
        IReadOnlyList<FairyGuiTemplateUiFormBindingResult> bindingResults,
        string title)
    {
        var failed = bindingResults.First(result => !result.Succeeded);
        EmitNavigationDiagnostic(
            failed.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_binding_failed",
            sourceUiKey,
            targetUiKey,
            openResult?.Layer ?? UiLayer.Screen,
            title,
            failed.Message);
        return new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.BindingFailed,
            sourceUiKey,
            targetUiKey,
            failed.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_binding_failed",
            failed.Message,
            openResult,
            closeResult,
            bindingResults);
    }

    private void EmitBindingDiagnostic(
        FairyGuiTemplateUiFormBindingResult result,
        string uiKey,
        UiLayer layer,
        string title)
    {
        var context = new Dictionary<string, string>
        {
            ["ui_key"] = uiKey,
            ["layer"] = layer.ToString(),
            ["member"] = result.MemberName ?? "none",
            ["status"] = result.Status.ToString()
        };
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.ui.fairygui.uiform.binding_failed",
            title,
            result.Message,
            blocksBoot: false,
            context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Verify FairyGUI generated binding",
                    "Check the migrated FairyGUI package, generated binding metadata, and host binding implementation for the named member.",
                    command: null,
                    documentPath: "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-004-loading-home-guide-uiform-bindings-and-navigation.md")
            ],
            relatedAdrIds: ["ADR-0007", "ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-game-concept-005", "TR-systems-index-013", "TR-systems-index-017", "TR-systems-index-021"]);
    }

    private void EmitNavigationDiagnostic(
        string code,
        string sourceUiKey,
        string targetUiKey,
        UiLayer layer,
        string title,
        string message)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            code,
            title,
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["source_ui_key"] = sourceUiKey,
                ["target_ui_key"] = targetUiKey,
                ["layer"] = layer.ToString()
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Verify UIForm navigation binding",
                    "Confirm Home and Guide descriptors, generated binding names, and host callbacks are registered before switching Default Flow to UIForm.",
                    command: null,
                    documentPath: "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-004-loading-home-guide-uiform-bindings-and-navigation.md")
            ],
            relatedAdrIds: ["ADR-0007", "ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-game-concept-005", "TR-systems-index-013", "TR-systems-index-017", "TR-systems-index-021"]);
    }
}
