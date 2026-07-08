using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot-facing FairyGUI UIForm surface host that adapts the runtime host to the UIForm adapter contract.
/// </summary>
public sealed class GodotFairyGuiUiFormSurfaceHost :
    IFairyGuiUiFormSurfaceHost,
    IFairyGuiTemplateUiFormBindingHost
{
    private readonly GodotFairyGuiRuntimeHost _runtimeHost;

    /// <summary>Creates the production Godot/FairyGUI UIForm host for a framework root node.</summary>
    public GodotFairyGuiUiFormSurfaceHost(Node parent)
        : this(new GodotFairyGuiRuntimeHost(parent))
    {
    }

    /// <summary>Creates the host from an existing runtime host.</summary>
    public GodotFairyGuiUiFormSurfaceHost(GodotFairyGuiRuntimeHost runtimeHost)
    {
        _runtimeHost = runtimeHost ?? throw new ArgumentNullException(nameof(runtimeHost));
    }

    /// <inheritdoc />
    public string HostName => "godot.fairygui.uiform";

    /// <inheritdoc />
    public int ActiveSurfaceCount => _runtimeHost.ActiveSurfaceCount;

    /// <inheritdoc />
    public async Task<FairyGuiUiFormSurfaceResult> OpenAsync(
        FairyGuiUiFormSurfaceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (request.LoadedPackageResource is not byte[] bytes)
        {
            return FairyGuiUiFormSurfaceResult.Failed(
                "gf.ui.fairygui.package_bytes_type_mismatch",
                "FairyGUI UIForm package resource was not loaded as bytes through GF-RESOURCE.");
        }

        if (bytes.Length == 0)
        {
            return FairyGuiUiFormSurfaceResult.MissingPackage(request.PackageName);
        }

        var definition = new FairyGuiRuntimePackageDefinition(
            request.UiKey,
            request.Handle.Layer,
            request.PackageName,
            request.ComponentName,
            request.PackageResourcePath);
        var result = await _runtimeHost
            .OpenAsync(definition, request.Handle, bytes, cancellationToken)
            .ConfigureAwait(false);
        return AdaptOpenResult(result, request);
    }

    /// <inheritdoc />
    public async Task<FairyGuiUiFormSurfaceResult> CloseAsync(
        UiHandle handle,
        CancellationToken cancellationToken)
    {
        var result = await _runtimeHost
            .CloseAsync(handle, cancellationToken)
            .ConfigureAwait(false);
        return AdaptCloseResult(result);
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        return _runtimeHost.ShutdownAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
        FairyGuiTemplateLoadingBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindLoadingAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
        FairyGuiTemplateHomeTextBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindHomeTextAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindHomeNavigationAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
        FairyGuiTemplateLanguageSwitchBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindHomeLanguageSwitchAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
        FairyGuiTemplateGuideContentBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindGuideContentAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
        FairyGuiTemplateNavigationBindingRequest request,
        CancellationToken cancellationToken)
    {
        return _runtimeHost.BindGuideBackNavigationAsync(request, cancellationToken);
    }

    private static FairyGuiUiFormSurfaceResult AdaptOpenResult(
        FairyGuiRuntimeHostResult result,
        FairyGuiUiFormSurfaceRequest request)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(request);
        if (result.Succeeded)
        {
            return FairyGuiUiFormSurfaceResult.Opened();
        }

        return result.ErrorCode switch
        {
            "gf.ui.fairygui.package_bytes_missing" => FairyGuiUiFormSurfaceResult.MissingPackage(request.PackageName),
            "gf.ui.fairygui.package_load_failed" => FairyGuiUiFormSurfaceResult.MissingPackage(request.PackageName),
            "gf.ui.fairygui.component_missing" => FairyGuiUiFormSurfaceResult.MissingComponent(request.ComponentName),
            "gf.ui.fairygui.instance_unknown" => FairyGuiUiFormSurfaceResult.UnknownInstance(),
            _ => FairyGuiUiFormSurfaceResult.Failed(
                result.ErrorCode ?? "gf.ui.fairygui.host_open_failed",
                result.Message)
        };
    }

    private static FairyGuiUiFormSurfaceResult AdaptCloseResult(FairyGuiRuntimeHostResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Succeeded)
        {
            return FairyGuiUiFormSurfaceResult.Closed();
        }

        return result.Status == FairyGuiRuntimeHostStatus.UnknownInstance
            ? FairyGuiUiFormSurfaceResult.UnknownInstance()
            : FairyGuiUiFormSurfaceResult.Failed(
                result.ErrorCode ?? "gf.ui.fairygui.host_close_failed",
                result.Message);
    }
}
