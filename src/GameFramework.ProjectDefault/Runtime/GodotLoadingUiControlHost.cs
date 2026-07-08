using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot-native Loading UI host that keeps Control, PackedScene, and node binding behind the Project Default adapter.
/// </summary>
public sealed class GodotLoadingUiControlHost : IGodotLoadingUiSurfaceHost
{
    private readonly Node _parent;
    private readonly Dictionary<Guid, Control> _surfacesById = new();

    /// <summary>Creates a host that adds Loading UI instances under a Godot parent node.</summary>
    public GodotLoadingUiControlHost(Node parent)
    {
        _parent = parent ?? throw new ArgumentNullException(nameof(parent));
    }

    /// <inheritdoc />
    public string HostName => "godot.control.loading_ui";

    /// <inheritdoc />
    public int ActiveConnectionCount => _surfacesById.Count;

    /// <inheritdoc />
    public Task<GodotLoadingUiSurfaceResult> OpenAsync(
        UiHandle handle,
        object loadedResource,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(loadedResource);
        cancellationToken.ThrowIfCancellationRequested();

        if (_surfacesById.ContainsKey(handle.InstanceId))
        {
            return Task.FromResult(GodotLoadingUiSurfaceResult.Failed(
                "gf.ui.loading.instance_duplicate",
                "The Godot Loading UI host already owns the requested instance."));
        }

        if (!TryCreateControl(loadedResource, out var control, out var failure))
        {
            return Task.FromResult(failure!);
        }

        if (control.GetParent() is not null)
        {
            return Task.FromResult(GodotLoadingUiSurfaceResult.InvalidResource(
                "Loaded Loading UI Control already has a parent and cannot be opened as a new surface."));
        }

        try
        {
            control.Visible = true;
            _parent.AddChild(control);
            _surfacesById.Add(handle.InstanceId, control);
            return Task.FromResult(GodotLoadingUiSurfaceResult.Opened());
        }
        catch
        {
            if (control.GetParent() == _parent)
            {
                _parent.RemoveChild(control);
            }

            control.QueueFree();
            throw;
        }
    }

    /// <inheritdoc />
    public Task<GodotLoadingUiSurfaceResult> BindStatusAsync(
        UiHandle handle,
        GodotLoadingUiStatusSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_surfacesById.TryGetValue(handle.InstanceId, out var control))
        {
            return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
        }

        SetLabel(control, "LoadingPanel/LoadingContent/StatusTitleLabel", snapshot.Title);
        SetLabel(control, "LoadingPanel/LoadingContent/StatusMessageLabel", snapshot.Message);
        SetProgress(control, "LoadingPanel/LoadingContent/ProgressBar", snapshot.Progress);
        SetLabel(control, "LoadingPanel/LoadingContent/ProgressStatusLabel", snapshot.ProgressText);
        SetLabel(control, "LoadingPanel/LoadingContent/DegradedMessageLabel", snapshot.DegradedText);
        SetLabel(control, "LoadingPanel/LoadingContent/ErrorMessageLabel", snapshot.ErrorText);
        SetLabel(control, "LoadingPanel/LoadingContent/CommandHintLabel", snapshot.CommandHint);
        SetLabel(control, "LoadingStatusPlaceholderLabel", snapshot.Title);
        return Task.FromResult(GodotLoadingUiSurfaceResult.Bound());
    }

    /// <inheritdoc />
    public Task<GodotLoadingUiSurfaceResult> CloseAsync(
        UiHandle handle,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handle);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_surfacesById.Remove(handle.InstanceId, out var control))
        {
            return Task.FromResult(GodotLoadingUiSurfaceResult.UnknownInstance());
        }

        control.QueueFree();
        return Task.FromResult(GodotLoadingUiSurfaceResult.Closed());
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var control in _surfacesById.Values)
        {
            control.QueueFree();
        }

        _surfacesById.Clear();
        return Task.CompletedTask;
    }

    private static bool TryCreateControl(
        object loadedResource,
        out Control control,
        out GodotLoadingUiSurfaceResult? failure)
    {
        switch (loadedResource)
        {
            case PackedScene packedScene:
            {
                var instance = packedScene.Instantiate();
                if (instance is Control sceneControl)
                {
                    control = sceneControl;
                    failure = null;
                    return true;
                }

                instance.QueueFree();
                control = null!;
                failure = GodotLoadingUiSurfaceResult.InvalidResource(
                    "Loaded Loading UI PackedScene did not instantiate a Control root.");
                return false;
            }
            case Control directControl:
                control = directControl;
                failure = null;
                return true;
            default:
                control = null!;
                failure = GodotLoadingUiSurfaceResult.InvalidResource(
                    "Loaded Loading UI resource is not a PackedScene or Control.");
                return false;
        }
    }

    private static void SetLabel(Control root, string nodePath, string text)
    {
        var label = root.GetNodeOrNull<Label>(nodePath);
        if (label is not null)
        {
            label.Text = text;
        }
    }

    private static void SetProgress(Control root, string nodePath, double progress)
    {
        var progressBar = root.GetNodeOrNull<ProgressBar>(nodePath);
        if (progressBar is not null)
        {
            progressBar.Value = Math.Clamp(progress, 0.0, 1.0) * 100.0;
        }
    }
}
