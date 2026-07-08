namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Disposable handle for one active framework event subscription.
/// </summary>
public interface IEventSubscription : IDisposable
{
    /// <summary>Gets the stable identifier assigned to this subscription.</summary>
    Guid SubscriptionId { get; }

    /// <summary>Gets the event type handled by this subscription.</summary>
    Type EventType { get; }

    /// <summary>Gets the owner that is responsible for disposing this subscription.</summary>
    object Owner { get; }

    /// <summary>Gets whether the subscription has been disposed.</summary>
    bool IsDisposed { get; }
}
