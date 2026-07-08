namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain immutable snapshot of one active event subscription for diagnostics and tests.
/// </summary>
public sealed record EventSubscriptionSnapshot
{
    /// <summary>Creates a subscription snapshot without exposing the owner instance.</summary>
    public EventSubscriptionSnapshot(
        Guid subscriptionId,
        string eventType,
        string ownerType,
        string? diagnosticName,
        int priority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerType);

        SubscriptionId = subscriptionId;
        EventType = eventType;
        OwnerType = ownerType;
        DiagnosticName = string.IsNullOrWhiteSpace(diagnosticName) ? null : diagnosticName;
        Priority = priority;
    }

    /// <summary>Gets the stable identifier assigned to this subscription.</summary>
    public Guid SubscriptionId { get; }

    /// <summary>Gets the handled event type name.</summary>
    public string EventType { get; }

    /// <summary>Gets the owning runtime type name without exposing the owner object.</summary>
    public string OwnerType { get; }

    /// <summary>Gets the optional diagnostic name supplied at subscription time.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets the dispatch priority; lower values run first.</summary>
    public int Priority { get; }
}
