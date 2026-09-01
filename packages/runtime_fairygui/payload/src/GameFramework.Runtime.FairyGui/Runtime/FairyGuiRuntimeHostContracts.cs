using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>Host boundary that owns concrete FairyGUI and Godot calls.</summary>
public interface IFairyGuiRuntimeHost
{
    int ActiveSurfaceCount { get; }

    Task<FairyGuiRuntimeHostResult> OpenAsync(
        FairyGuiRuntimePackageDefinition definition,
        UiHandle handle,
        CancellationToken cancellationToken);

    Task<FairyGuiRuntimeHostResult> CloseAsync(UiHandle handle, CancellationToken cancellationToken);

    Task ShutdownAsync(CancellationToken cancellationToken);
}

/// <summary>Framework-neutral metadata for one FairyGUI package component.</summary>
public sealed record FairyGuiRuntimePackageDefinition
{
    public FairyGuiRuntimePackageDefinition(
        string uiKey,
        UiLayer layer,
        string packageName,
        string componentName,
        string packageBytesPath)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unsupported UI layer.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(componentName);

        UiKey = Core.UiKey.Require(uiKey);
        Layer = layer;
        PackageName = packageName.Trim();
        ComponentName = componentName.Trim();
        PackageBytesPath = ResourceCatalogEntry.RequireLocalProjectPath(packageBytesPath);
    }

    public string UiKey { get; }
    public UiLayer Layer { get; }
    public string PackageName { get; }
    public string ComponentName { get; }
    public string PackageBytesPath { get; }
    public string AssetNamePrefix => PackageBytesPath.EndsWith(".bytes", StringComparison.Ordinal)
        ? PackageBytesPath[..^".bytes".Length]
        : PackageBytesPath;
}

public enum FairyGuiRuntimeHostStatus
{
    Opened,
    Closed,
    UnknownInstance,
    Failed
}

/// <summary>Plain result for a concrete FairyGUI host operation.</summary>
public sealed record FairyGuiRuntimeHostResult
{
    public FairyGuiRuntimeHostResult(FairyGuiRuntimeHostStatus status, string? errorCode, string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported FairyGUI host status.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    public FairyGuiRuntimeHostStatus Status { get; }
    public string? ErrorCode { get; }
    public string Message { get; }
    public bool Succeeded => Status is FairyGuiRuntimeHostStatus.Opened or FairyGuiRuntimeHostStatus.Closed;

    public static FairyGuiRuntimeHostResult Opened() =>
        new(FairyGuiRuntimeHostStatus.Opened, null, "FairyGUI surface opened.");

    public static FairyGuiRuntimeHostResult Closed() =>
        new(FairyGuiRuntimeHostStatus.Closed, null, "FairyGUI surface closed.");

    public static FairyGuiRuntimeHostResult UnknownInstance() =>
        new(FairyGuiRuntimeHostStatus.UnknownInstance, "gf.ui.fairygui.instance_unknown", "FairyGUI host does not own the requested instance.");

    public static FairyGuiRuntimeHostResult Failed(string errorCode, string message) =>
        new(FairyGuiRuntimeHostStatus.Failed, errorCode, message);
}
