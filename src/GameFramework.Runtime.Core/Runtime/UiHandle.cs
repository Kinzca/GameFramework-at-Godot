namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain handle for an open UI instance.
/// </summary>
public sealed record UiHandle
{
    /// <summary>Creates a UI handle from a stable key and framework layer.</summary>
    public UiHandle(Guid instanceId, string uiKey, UiLayer layer)
    {
        if (instanceId == Guid.Empty)
        {
            throw new ArgumentException("UI handle instance id cannot be empty.", nameof(instanceId));
        }

        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be a defined framework layer.");
        }

        InstanceId = instanceId;
        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        Layer = layer;
    }

    /// <summary>Gets the stable instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the normalized UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the framework layer for the instance.</summary>
    public UiLayer Layer { get; }
}
