using FairyGUI;
using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Godot/FairyGUI host that loads package bytes, creates components, and attaches them to GRoot.
/// </summary>
public sealed class GodotFairyGuiRuntimeSurfaceHost : IFairyGuiRuntimeHost
{
    private readonly Node _parent;
    private readonly Dictionary<Guid, GObject> _objectsById = new();

    /// <summary>Creates a host using a Godot parent node for the FairyGUI Stage.</summary>
    public GodotFairyGuiRuntimeSurfaceHost(Node parent)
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
                var bytes = packageBytes ?? global::Godot.FileAccess.GetFileAsBytes(definition.PackageBytesPath);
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
            var bytes = global::Godot.FileAccess.GetFileAsBytes(path);
            return bytes.Length == 0 ? null! : bytes;
        }

        return null!;
    }
}
