namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the typed framework event bus used for Core-owned in-process notifications.
/// </summary>
public interface IEventBus : IFrameworkService
{
    /// <summary>Gets the most recent dispatch report recorded by this event bus.</summary>
    EventDispatchReport? LastDispatchReport { get; }

    /// <summary>Gets plain snapshots for active subscriptions owned by this event bus.</summary>
    IReadOnlyList<EventSubscriptionSnapshot> ActiveSubscriptions { get; }

    /// <summary>Subscribes a handler to a framework event type and returns its lifecycle handle.</summary>
    IEventSubscription Subscribe<TEvent>(
        object owner,
        Action<TEvent> handler,
        EventSubscriptionOptions? options = null)
        where TEvent : notnull;

    /// <summary>Publishes a framework event to active subscribers of its exact event type.</summary>
    void Publish<TEvent>(TEvent evt)
        where TEvent : notnull;

    /// <summary>Returns whether the event type has at least one active subscriber.</summary>
    bool HasSubscribers<TEvent>()
        where TEvent : notnull;

    /// <summary>Disposes all active subscriptions for the specified owner and returns the disposed count.</summary>
    int DisposeOwnerSubscriptions(object owner);
}
