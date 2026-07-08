namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for a successful UI close operation.
/// </summary>
public sealed record UiClosedEvent
{
    /// <summary>Creates a UI closed event payload.</summary>
    public UiClosedEvent(string uiKey, Guid instanceId, UiLayer layer, TimeSpan elapsed)
    {
        if (instanceId == Guid.Empty)
        {
            throw new ArgumentException("UI instance id cannot be empty.", nameof(instanceId));
        }

        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be defined.");
        }

        UiKey = GameFrameworkAtGodot.Core.UiKey.Require(uiKey);
        InstanceId = instanceId;
        Layer = layer;
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets the normalized UI key.</summary>
    public string UiKey { get; }

    /// <summary>Gets the closed UI instance id.</summary>
    public Guid InstanceId { get; }

    /// <summary>Gets the framework UI layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets the elapsed close duration.</summary>
    public TimeSpan Elapsed { get; }
}
