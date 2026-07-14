using FairyGUI;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Optional FairyGUI host capability for binding Project Default template text and progress state.
/// </summary>
public interface IFairyGuiRuntimeContentHost
{
    /// <summary>Binds template-owned text, progress, and teaching content after a surface opens.</summary>
    FairyGuiRuntimeContentBindingResult BindContent(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle);
}

/// <summary>Outcome of Project Default FairyGUI template content binding.</summary>
public enum FairyGuiRuntimeContentBindingStatus
{
    /// <summary>Content was bound to the opened FairyGUI surface.</summary>
    Bound,

    /// <summary>The opened FairyGUI surface does not have Project Default template content.</summary>
    NotApplicable,

    /// <summary>The host could not find the requested FairyGUI instance.</summary>
    UnknownInstance,

    /// <summary>The host found the instance but could not bind required content.</summary>
    Failed
}

/// <summary>Plain result returned by FairyGUI template content binding.</summary>
public sealed record FairyGuiRuntimeContentBindingResult
{
    private FairyGuiRuntimeContentBindingResult(
        FairyGuiRuntimeContentBindingStatus status,
        string? errorCode,
        string message)
    {
        Status = status;
        ErrorCode = errorCode;
        Message = message;
    }

    /// <summary>Gets the binding status.</summary>
    public FairyGuiRuntimeContentBindingStatus Status { get; }

    /// <summary>Gets the stable error code when binding failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the readable binding message.</summary>
    public string Message { get; }

    /// <summary>Gets whether the host can keep the opened UI surface.</summary>
    public bool Succeeded => Status is FairyGuiRuntimeContentBindingStatus.Bound or FairyGuiRuntimeContentBindingStatus.NotApplicable;

    /// <summary>Creates a successful binding result.</summary>
    public static FairyGuiRuntimeContentBindingResult Bound()
    {
        return new FairyGuiRuntimeContentBindingResult(
            FairyGuiRuntimeContentBindingStatus.Bound,
            errorCode: null,
            "FairyGUI template content was bound.");
    }

    /// <summary>Creates a result for packages without Project Default content binding.</summary>
    public static FairyGuiRuntimeContentBindingResult NotApplicable(string packageName)
    {
        return new FairyGuiRuntimeContentBindingResult(
            FairyGuiRuntimeContentBindingStatus.NotApplicable,
            errorCode: null,
            $"FairyGUI package '{packageName}' has no Project Default content binding.");
    }

    /// <summary>Creates an unknown instance result.</summary>
    public static FairyGuiRuntimeContentBindingResult UnknownInstance()
    {
        return new FairyGuiRuntimeContentBindingResult(
            FairyGuiRuntimeContentBindingStatus.UnknownInstance,
            "gf.ui.fairygui.content_unknown_instance",
            "FairyGUI template content binding could not find the opened instance.");
    }

    /// <summary>Creates a failed binding result.</summary>
    public static FairyGuiRuntimeContentBindingResult Failed(string errorCode, string message)
    {
        return new FairyGuiRuntimeContentBindingResult(
            FairyGuiRuntimeContentBindingStatus.Failed,
            errorCode,
            message);
    }
}

/// <summary>One Guide chapter shown by the Project Default FairyGUI teaching template.</summary>
public sealed record FairyGuiRuntimeGuideChapter(string NavigationTitle, string ContentTitle, string Body);

/// <summary>
/// Binds migrated FairyGUI template controls to Godot GameFramework-specific walkthrough content.
/// </summary>
public static class FairyGuiRuntimeTemplateContentBinding
{
    /// <summary>Loading package name used by the migrated template.</summary>
    public const string LoadingPackageName = "FrameworkLoading";

    /// <summary>Home package name used by the migrated template.</summary>
    public const string HomePackageName = "FrameworkHome";

    /// <summary>Guide package name used by the migrated template.</summary>
    public const string GuidePackageName = "FrameworkGuide";

    /// <summary>Initial visible progress value used by the Loading template.</summary>
    public const int LoadingProgressPercent = 35;

    /// <summary>Guide chapters explaining this Godot framework template.</summary>
    public static IReadOnlyList<FairyGuiRuntimeGuideChapter> GuideChapters { get; } = Array.AsReadOnly(
    [
        new FairyGuiRuntimeGuideChapter(
            "启动闭环",
            "从 CoreBootstrap 到 MainMenu",
            "项目入口是 project.godot 的 CoreBootstrap 和 GameFrameworkRoot Autoload。Root 先启动 Core，再由 ProjectDefault 扩展注册默认流程。当前模板会先显示 Loading，再进入 MainMenu，最后由 FairyGUI walkthrough 打开 Home。"),
        new FairyGuiRuntimeGuideChapter(
            "服务注册",
            "核心服务怎样工作",
            "ServiceRegistry 管理 Diagnostics、EventBus、Procedure、Config、Resource、Scene、UI 等服务。Core 保持可启动，ProjectDefault 通过可替换 adapter 接入 Godot 场景、资源和 FairyGUI。"),
        new FairyGuiRuntimeGuideChapter(
            "配置资源",
            "配置和资源怎样使用",
            "Luban 生成 DefaultStartupConfig，提供 Loading/Main 场景 key 与 UI key。框架代码不直接写场景路径，而是通过 GF-RESOURCE 用 key 解析、加载、缓存和输出诊断。"),
        new FairyGuiRuntimeGuideChapter(
            "默认流程",
            "默认流程怎样修改",
            "默认 Procedure 是 Bootstrap、ConfigSettings、Loading、EnterMain。要替换启动页或主界面，优先改 Luban 配置和 ResourceCatalog，再让流程继续按 key 运行。"),
        new FairyGuiRuntimeGuideChapter(
            "扩展边界",
            "如何继续扩展",
            "新增 UI、输入、音频或平台能力时放到 ProjectDefault 或 Optional adapter。Core 合同只保留纯 C# 数据和接口，避免 FairyGUI、Godot 节点或具体插件泄漏。")
    ]);

    /// <summary>Binds template content to an opened FairyGUI object.</summary>
    public static FairyGuiRuntimeContentBindingResult Bind(
        FairyGuiRuntimePackageDefinition definition,
        GObject surface)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(surface);

        if (surface is not GComponent root)
        {
            return FairyGuiRuntimeContentBindingResult.Failed(
                "gf.ui.fairygui.content_surface_not_component",
                "FairyGUI template content binding requires a component root.");
        }

        return definition.PackageName switch
        {
            LoadingPackageName => BindLoading(root),
            HomePackageName => BindHome(root),
            GuidePackageName => BindGuide(root),
            _ => FairyGuiRuntimeContentBindingResult.NotApplicable(definition.PackageName)
        };
    }

    private static FairyGuiRuntimeContentBindingResult BindLoading(GComponent root)
    {
        var missing = new List<string>();
        SetText(root, "percentText", LoadingProgressPercent.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%", missing);
        SetProgress(root, "progressBar", LoadingProgressPercent, missing);
        return ResultForMissing("FrameworkLoading", missing);
    }

    private static FairyGuiRuntimeContentBindingResult BindHome(GComponent root)
    {
        _ = root;
        return FairyGuiRuntimeContentBindingResult.NotApplicable(HomePackageName);
    }

    private static FairyGuiRuntimeContentBindingResult BindGuide(GComponent root)
    {
        var missing = new List<string>();

        var leftNav = GetComponent(root, "leftNav", missing);
        if (leftNav is not null)
        {
            for (var index = 0; index < GuideChapters.Count; index++)
            {
                SetButtonTitle(leftNav, "btn_" + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), GuideChapters[index].NavigationTitle, missing);
            }
        }

        var mainContent = GetComponent(root, "mainContent", missing);
        var rightInfo = GetComponent(root, "rightInfo", missing);
        BindGuideChapter(mainContent, rightInfo, GuideChapters[0], missing);

        if (leftNav is not null && mainContent is not null && rightInfo is not null)
        {
            for (var index = 0; index < GuideChapters.Count; index++)
            {
                var chapter = GuideChapters[index];
                var button = leftNav.GetChild("btn_" + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) as GButton;
                button?.onClick.Set(() => BindGuideChapter(mainContent, rightInfo, chapter, new List<string>()));
            }
        }

        return ResultForMissing("FrameworkGuide", missing);
    }

    private static void BindGuideChapter(
        GComponent? mainContent,
        GComponent? rightInfo,
        FairyGuiRuntimeGuideChapter chapter,
        List<string> missing)
    {
        if (mainContent is not null)
        {
            SetText(mainContent, "ContextTitle", chapter.ContentTitle, missing);
            SetText(mainContent, "Context", chapter.Body, missing);
        }

        if (rightInfo is not null)
        {
            SetText(rightInfo, "Title", "当前章节", missing);
            SetText(
                rightInfo,
                "Context",
                chapter.NavigationTitle + "\n\n"
                + "这是 Godot 版模板的框架教学页。\n"
                + "阅读左侧章节，按 key、服务、Procedure、adapter 的顺序理解扩展方式。",
                missing);
        }
    }

    private static GComponent? GetComponent(GComponent root, string childName, List<string> missing)
    {
        if (root.GetChild(childName) is GComponent component)
        {
            return component;
        }

        missing.Add(childName);
        return null;
    }

    private static void SetText(GComponent root, string childName, string text, List<string> missing)
    {
        if (root.GetChild(childName) is GTextField textField)
        {
            textField.text = text;
            return;
        }

        missing.Add(childName);
    }

    private static void SetButtonTitle(GComponent root, string childName, string title, List<string> missing)
    {
        if (root.GetChild(childName) is GButton button)
        {
            button.title = title;
            return;
        }

        missing.Add(childName);
    }

    private static void SetProgress(GComponent root, string childName, double percent, List<string> missing)
    {
        if (root.GetChild(childName) is GProgressBar progressBar)
        {
            progressBar.max = 100;
            progressBar.value = Math.Clamp(percent, 0, 100);
            return;
        }

        missing.Add(childName);
    }

    private static FairyGuiRuntimeContentBindingResult ResultForMissing(string packageName, List<string> missing)
    {
        if (missing.Count == 0)
        {
            return FairyGuiRuntimeContentBindingResult.Bound();
        }

        return FairyGuiRuntimeContentBindingResult.Failed(
            "gf.ui.fairygui.template_content_missing",
            packageName + " is missing required template controls: " + string.Join(", ", missing.Distinct(StringComparer.Ordinal)));
    }
}
