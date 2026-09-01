using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Plain adapter-local lifecycle snapshot for a FairyGUI UIForm operation.
/// </summary>
public sealed record FairyGuiUiFormLifecycleSnapshot
{
    /// <summary>Creates a UIForm lifecycle snapshot.</summary>
    public FairyGuiUiFormLifecycleSnapshot(
        string uiKey,
        Guid? instanceId,
        UiLayer layer,
        FairyGuiUiFormLifecycleState state,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be defined.");
        }

        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), "UIForm lifecycle state must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        UiKey = GameFrameworkAtGodot.Core.UiKey.TryNormalize(uiKey, out var normalizedKey) ? normalizedKey : "[redacted]";
        InstanceId = instanceId;
        Layer = layer;
        State = state;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the normalized UI key or a redacted placeholder.</summary>
    public string UiKey { get; }

    /// <summary>Gets the UI instance id when one has been created.</summary>
    public Guid? InstanceId { get; }

    /// <summary>Gets the framework UI layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the lifecycle state.</summary>
    public FairyGuiUiFormLifecycleState State { get; }

    /// <summary>Gets the stable error code when this snapshot records a failure.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a plain lifecycle message.</summary>
    public string Message { get; }
}
