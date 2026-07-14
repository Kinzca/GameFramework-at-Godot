using FairyGUI;
using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot/FairyGUI host that loads package bytes, creates components, and attaches them to GRoot.
/// </summary>
public sealed class GodotFairyGuiRuntimeHost :
    IFairyGuiRuntimeHost,
    IFairyGuiRuntimeInteractionHost,
    IFairyGuiRuntimeContentHost,
    IFairyGuiTemplateUiFormBindingHost
{
    private readonly Node _parent;
    private readonly Dictionary<Guid, GObject> _objectsById = new();

    /// <summary>Creates a host using a Godot parent node for the FairyGUI Stage.</summary>
    public GodotFairyGuiRuntimeHost(Node parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    /// <inheritdoc />
    public int ActiveSurfaceCount => _objectsById.Count;

    /// <summary>
    /// Releases FairyGUI Stage state before Godot's automated quit-after teardown.
    /// </summary>
    public void ReleaseStageForQuitAfter()
    {
        Stage.ReleaseForGodotRuntimeShutdown();
    }

    /// <inheritdoc />
    public async Task<FairyGuiRuntimeHostResult> OpenAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        CancellationToken cancellationToken)
    {
        return await OpenCoreAsync(definition, handle, packageBytes: null, cancellationToken);
    }

    /// <summary>Opens a FairyGUI package component using package bytes already loaded through GF-RESOURCE.</summary>
    public async Task<FairyGuiRuntimeHostResult> OpenAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        byte[] packageBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(packageBytes);
        return await OpenCoreAsync(definition, handle, packageBytes, cancellationToken);
    }

    private async Task<FairyGuiRuntimeHostResult> OpenCoreAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        byte[]? packageBytes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();

        if (_objectsById.ContainsKey(handle.InstanceId))
        {
            return FairyGuiRuntimeHostResult.Failed(
                "gf.ui.fairygui.instance_duplicate",
                "FairyGUI host already owns the requested instance.");
        }

        GObject? createdObject = null;
        try
        {
            ConfigureDefaultFontForCurrentPlatform();

            var stageAttached = await EnsureStageAttachedAsync(cancellationToken);
            if (!stageAttached)
            {
                return FairyGuiRuntimeHostResult.Failed(
                    "gf.ui.fairygui.stage_attach_failed",
                    "FairyGUI Stage did not attach to the Godot runtime root.");
            }

            if (UIPackage.GetByName(definition.PackageName) is null)
            {
                var bytes = packageBytes ?? Godot.FileAccess.GetFileAsBytes(definition.PackageBytesPath);
                if (bytes.Length == 0)
                {
                    return FairyGuiRuntimeHostResult.Failed(
                        "gf.ui.fairygui.package_bytes_missing",
                        "FairyGUI package bytes could not be loaded.");
                }

                if (UIPackage.AddPackage(bytes, definition.AssetNamePrefix, LoadPackageResource) is null)
                {
                    return FairyGuiRuntimeHostResult.Failed(
                        "gf.ui.fairygui.package_load_failed",
                        "FairyGUI package bytes did not load into UIPackage.");
                }
            }

            createdObject = UIPackage.CreateObject(definition.PackageName, definition.ComponentName);
            if (createdObject is null)
            {
                return FairyGuiRuntimeHostResult.Failed(
                    "gf.ui.fairygui.component_missing",
                    "FairyGUI package did not contain the expected component.");
            }

            createdObject.SetSize(GRoot.inst.width, GRoot.inst.height);
            createdObject.AddRelation(GRoot.inst, RelationType.Size);
            GRoot.inst.AddChild(createdObject);
            _objectsById.Add(handle.InstanceId, createdObject);
            createdObject = null;
            return FairyGuiRuntimeHostResult.Opened();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            DisposeUnownedObjectBestEffort(createdObject);
            throw;
        }
        catch (Exception ex)
        {
            DisposeUnownedObjectBestEffort(createdObject);
            return FairyGuiRuntimeHostResult.Failed(
                "gf.ui.fairygui.host_open_exception",
                $"FairyGUI host open failed with {ex.GetType().Name}.");
        }
    }

    private static void DisposeUnownedObjectBestEffort(GObject? uiObject)
    {
        if (uiObject is null)
        {
            return;
        }

        try
        {
            if (uiObject.parent is not null)
            {
                uiObject.parent.RemoveChild(uiObject, dispose: true);
            }
            else
            {
                uiObject.Dispose();
            }
        }
        catch (Exception)
        {
        }
    }

    /// <inheritdoc />
    public Task<FairyGuiRuntimeHostResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_objectsById.Remove(handle.InstanceId, out var uiObject))
        {
            return Task.FromResult(FairyGuiRuntimeHostResult.UnknownInstance());
        }

        try
        {
            if (uiObject.parent is not null)
            {
                uiObject.parent.RemoveChild(uiObject, dispose: true);
            }
            else
            {
                uiObject.Dispose();
            }

            return Task.FromResult(FairyGuiRuntimeHostResult.Closed());
        }
        catch (Exception ex)
        {
            return Task.FromResult(FairyGuiRuntimeHostResult.Failed(
                "gf.ui.fairygui.host_close_exception",
                $"FairyGUI host close failed with {ex.GetType().Name}."));
        }
    }

    /// <inheritdoc />
    public FairyGuiRuntimeInteractionBindingResult BindPrimaryAction(
        UiHandle handle,
        string childName,
        Func<CancellationToken, Task> action)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentException.ThrowIfNullOrWhiteSpace(childName);
        ArgumentNullException.ThrowIfNull(action);

        if (!_objectsById.TryGetValue(handle.InstanceId, out var uiObject))
        {
            return FairyGuiRuntimeInteractionBindingResult.UnknownInstance();
        }

        try
        {
            if (uiObject is not GComponent component)
            {
                return FairyGuiRuntimeInteractionBindingResult.Failed(
                    "gf.ui.fairygui.interaction_surface_not_component",
                    "FairyGUI interaction surface is not a component.");
            }

            var child = component.GetChild(childName.Trim());
            if (child is null)
            {
                return FairyGuiRuntimeInteractionBindingResult.MissingChild(childName);
            }

            child.onClick.Set(async () =>
            {
                try
                {
                    await action(CancellationToken.None);
                }
                catch
                {
                    // The adapter emits diagnostics for failed open/close operations.
                }
            });
            return FairyGuiRuntimeInteractionBindingResult.Bound();
        }
        catch (Exception ex)
        {
            return FairyGuiRuntimeInteractionBindingResult.Failed(
                "gf.ui.fairygui.interaction_bind_exception",
                $"FairyGUI interaction binding failed with {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public FairyGuiRuntimeContentBindingResult BindContent(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(handle);

        if (!_objectsById.TryGetValue(handle.InstanceId, out var uiObject))
        {
            return FairyGuiRuntimeContentBindingResult.UnknownInstance();
        }

        try
        {
            return FairyGuiRuntimeTemplateContentBinding.Bind(definition, uiObject);
        }
        catch (Exception ex)
        {
            return FairyGuiRuntimeContentBindingResult.Failed(
                "gf.ui.fairygui.template_content_exception",
                $"FairyGUI template content binding failed with {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
        FairyGuiTemplateLoadingBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.Status);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetTemplateComponent(request.Handle, out var component, out var failure))
        {
            return Task.FromResult(failure);
        }

        var missingMembers = new List<string>();
        BindText(component, request.TitleTextMemberName, request.TitleText, missingMembers);
        BindText(component, request.LoadingTextMemberName, request.LoadingText, missingMembers);
        BindProgress(component, request.ProgressBarMemberName, request.Status.ProgressPercent, missingMembers);
        BindText(component, request.PercentTextMemberName, request.Status.PercentText, missingMembers);
        return Task.FromResult(TemplateBindingResultFromMissingMembers(
            missingMembers,
            "FairyGUI Loading UIForm progress binding applied."));
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
        FairyGuiTemplateHomeTextBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.Text);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetTemplateComponent(request.Handle, out var component, out var failure))
        {
            return Task.FromResult(failure);
        }

        var missingMembers = new List<string>();
        BindText(component, request.TitleTextMemberName, request.Text.TitleText, missingMembers);
        BindText(component, request.SubtitleTextMemberName, request.Text.SubtitleText, missingMembers);
        BindText(component, request.LearnButtonMemberName, request.Text.LearnButtonText, missingMembers);
        BindText(component, request.LanguageButtonMemberName, request.Text.LanguageButtonText, missingMembers);
        return Task.FromResult(TemplateBindingResultFromMissingMembers(
            missingMembers,
            "FairyGUI Home UIForm localized text binding applied."));
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.NavigateAsync);
        cancellationToken.ThrowIfCancellationRequested();

        var result = BindPrimaryAction(
            request.Handle,
            request.ButtonMemberName,
            async ct =>
            {
                await request.NavigateAsync(ct);
            });
        return Task.FromResult(TemplateNavigationBindingResult(result, request));
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
        FairyGuiTemplateLanguageSwitchBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.SwitchLocaleAsync);
        cancellationToken.ThrowIfCancellationRequested();

        var result = BindPrimaryAction(
            request.Handle,
            request.LanguageButtonMemberName,
            request.SwitchLocaleAsync);
        return Task.FromResult(result.Succeeded
            ? FairyGuiTemplateUiFormBindingResult.Bound("FairyGUI UIForm locale switch binding applied.")
            : result.Status == FairyGuiRuntimeInteractionBindingStatus.MissingChild
                ? FairyGuiTemplateUiFormBindingResult.MissingMember(request.LanguageButtonMemberName)
                : FairyGuiTemplateUiFormBindingResult.Failed(
                    result.ErrorCode ?? "gf.ui.fairygui.uiform.language_switch_bind_failed",
                    result.Message,
                    request.LanguageButtonMemberName));
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
        FairyGuiTemplateGuideContentBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.Sections);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.Sections.Count == 0)
        {
            return Task.FromResult(FairyGuiTemplateUiFormBindingResult.Failed(
                "gf.ui.fairygui.uiform.guide_sections_missing",
                "FairyGUI Guide binding requires at least one guide section."));
        }

        if (!TryGetTemplateComponent(request.Handle, out var component, out var failure))
        {
            return Task.FromResult(failure);
        }

        var missingMembers = new List<string>();
        BindText(component, request.BackButtonMemberName, request.BackButtonText, missingMembers);
        var leftNavigation = GetRequiredComponent(component, request.LeftNavigationMemberName, missingMembers);
        var mainContent = GetRequiredComponent(component, request.MainContentMemberName, missingMembers);
        var rightInfo = GetRequiredComponent(component, request.RightInfoMemberName, missingMembers);

        if (leftNavigation is not null)
        {
            foreach (var section in request.Sections)
            {
                BindGuideNavigationButton(leftNavigation, mainContent, rightInfo, request, section, missingMembers);
            }
        }

        if (mainContent is not null && rightInfo is not null)
        {
            BindGuideSection(mainContent, rightInfo, request, request.Sections[0], missingMembers);
        }

        return Task.FromResult(TemplateBindingResultFromMissingMembers(
            missingMembers,
            "FairyGUI Guide UIForm content binding applied."));
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Handle);
        ArgumentNullException.ThrowIfNull(request.NavigateAsync);
        cancellationToken.ThrowIfCancellationRequested();

        var result = BindPrimaryAction(
            request.Handle,
            request.ButtonMemberName,
            async ct =>
            {
                await request.NavigateAsync(ct);
            });
        return Task.FromResult(TemplateNavigationBindingResult(result, request));
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var uiObject in _objectsById.Values.ToArray())
        {
            if (uiObject.parent is not null)
            {
                uiObject.parent.RemoveChild(uiObject, dispose: true);
            }
            else
            {
                uiObject.Dispose();
            }
        }

        _objectsById.Clear();
        UIPackage.RemoveAllPackages();
        return Task.CompletedTask;
    }

    private bool TryGetTemplateComponent(
        UiHandle handle,
        out GComponent component,
        out FairyGuiTemplateUiFormBindingResult failure)
    {
        ArgumentNullException.ThrowIfNull(handle);

        component = null!;
        failure = null!;
        if (!_objectsById.TryGetValue(handle.InstanceId, out var uiObject))
        {
            failure = FairyGuiTemplateUiFormBindingResult.Failed(
                "gf.ui.fairygui.uiform.instance_unknown",
                "FairyGUI host does not own the requested UIForm instance.",
                handle.UiKey);
            return false;
        }

        if (uiObject is not GComponent hostComponent)
        {
            failure = FairyGuiTemplateUiFormBindingResult.Failed(
                "gf.ui.fairygui.uiform.surface_not_component",
                "FairyGUI UIForm surface is not a component.",
                handle.UiKey);
            return false;
        }

        component = hostComponent;
        return true;
    }

    private static FairyGuiTemplateUiFormBindingResult TemplateNavigationBindingResult(
        FairyGuiRuntimeInteractionBindingResult result,
        FairyGuiTemplateNavigationBindingRequest request)
    {
        if (result.Succeeded)
        {
            return FairyGuiTemplateUiFormBindingResult.Bound("FairyGUI UIForm navigation binding applied.");
        }

        return result.Status == FairyGuiRuntimeInteractionBindingStatus.MissingChild
            ? FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(request.ButtonMemberName, request.TargetUiKey)
            : FairyGuiTemplateUiFormBindingResult.Failed(
                result.ErrorCode ?? "gf.ui.fairygui.uiform.navigation_bind_failed",
                result.Message,
                request.ButtonMemberName);
    }

    private static GComponent? GetRequiredComponent(
        GComponent component,
        string memberName,
        ICollection<string> missingMembers)
    {
        var child = component.GetChild(memberName.Trim());
        if (child is GComponent nested)
        {
            return nested;
        }

        missingMembers.Add(memberName);
        return null;
    }

    private static void BindGuideNavigationButton(
        GComponent leftNavigation,
        GComponent? mainContent,
        GComponent? rightInfo,
        FairyGuiTemplateGuideContentBindingRequest request,
        FairyGuiTemplateGuideSection section,
        ICollection<string> missingMembers)
    {
        var button = leftNavigation.GetChild(section.NavigationButtonMemberName.Trim());
        if (button is null)
        {
            missingMembers.Add(section.NavigationButtonMemberName);
            return;
        }

        if (button is GButton guideButton)
        {
            guideButton.title = section.NavigationTitle;
        }

        button.onClick.Set(() =>
        {
            if (mainContent is not null && rightInfo is not null)
            {
                var ignoredMissingMembers = new List<string>();
                BindGuideSection(mainContent, rightInfo, request, section, ignoredMissingMembers);
            }
        });
    }

    private static void BindGuideSection(
        GComponent mainContent,
        GComponent rightInfo,
        FairyGuiTemplateGuideContentBindingRequest request,
        FairyGuiTemplateGuideSection section,
        ICollection<string> missingMembers)
    {
        BindText(mainContent, request.MainContentTitleMemberName, section.MainContentTitle, missingMembers);
        BindText(mainContent, request.MainContentBodyMemberName, section.MainContentBody, missingMembers);
        BindText(rightInfo, request.RightInfoTitleMemberName, section.RightInfoTitle, missingMembers);
        BindText(rightInfo, request.RightInfoBodyMemberName, section.RightInfoBody, missingMembers);
    }

    private static void BindText(
        GComponent component,
        string memberName,
        string text,
        ICollection<string> missingMembers)
    {
        var child = component.GetChild(memberName.Trim());
        switch (child)
        {
            case GTextField textField:
                textField.text = text;
                break;
            case GButton button:
                button.title = text;
                break;
            default:
                missingMembers.Add(memberName);
                break;
        }
    }

    private static void BindProgress(
        GComponent component,
        string memberName,
        int progressPercent,
        ICollection<string> missingMembers)
    {
        if (component.GetChild(memberName.Trim()) is GProgressBar progressBar)
        {
            progressBar.value = progressPercent;
            return;
        }

        missingMembers.Add(memberName);
    }

    private static FairyGuiTemplateUiFormBindingResult TemplateBindingResultFromMissingMembers(
        IReadOnlyCollection<string> missingMembers,
        string successMessage)
    {
        if (missingMembers.Count == 0)
        {
            return FairyGuiTemplateUiFormBindingResult.Bound(successMessage);
        }

        var memberName = string.Join(", ", missingMembers.Distinct(StringComparer.Ordinal));
        return FairyGuiTemplateUiFormBindingResult.MissingMember(memberName);
    }

    private async Task<bool> EnsureStageAttachedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var stage = Stage.inst;
        if (stage.GetParent() is not null)
        {
            return true;
        }

        var tree = _parent.GetTree();
        if (tree is not null)
        {
            await _parent.ToSignal(tree, "process_frame");
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (stage.GetParent() is not null)
        {
            return true;
        }

        return false;
    }

    private static void ConfigureDefaultFontForCurrentPlatform()
    {
        if (!string.Equals(UIConfig.defaultFont, "Microsoft YaHei", StringComparison.Ordinal))
        {
            return;
        }

        UIConfig.defaultFont = OS.GetName() switch
        {
            "macOS" => "PingFang SC",
            "Windows" => "Microsoft YaHei",
            _ => "Noto Sans CJK SC"
        };
    }

    private static object LoadPackageResource(string name, Type type, out DestroyMethod destroyMethod)
    {
        destroyMethod = DestroyMethod.None;
        var resourcePrefix = "res:/" + "/";
        var path = name.StartsWith(resourcePrefix, StringComparison.Ordinal) ? name : resourcePrefix + name.TrimStart('/');
        if (type == typeof(byte[]))
        {
            var bytes = Godot.FileAccess.GetFileAsBytes(path);
            return bytes.Length == 0 ? null! : bytes;
        }

        return null!;
    }
}
