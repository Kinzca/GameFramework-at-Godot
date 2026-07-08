using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class EventBusTests
{
    public static void EventBusContractsExposeTypedSubscriptionSurface()
    {
        RequireProperty(typeof(IFrameworkService), nameof(IFrameworkService.ServiceName), typeof(string));

        var subscribe = RequireMethod(typeof(IEventBus), nameof(IEventBus.Subscribe), typeof(IEventSubscription));
        TestAssert.True(subscribe.IsGenericMethodDefinition, "IEventBus.Subscribe should be generic.");
        TestAssert.Equal(3, subscribe.GetParameters().Length);
        TestAssert.True(subscribe.GetParameters()[2].HasDefaultValue, "Subscribe options parameter should be optional.");

        var publish = RequireMethod(typeof(IEventBus), nameof(IEventBus.Publish), typeof(void));
        TestAssert.True(publish.IsGenericMethodDefinition, "IEventBus.Publish should be generic.");
        TestAssert.Equal(1, publish.GetParameters().Length);

        var hasSubscribers = RequireMethod(typeof(IEventBus), nameof(IEventBus.HasSubscribers), typeof(bool));
        TestAssert.True(hasSubscribers.IsGenericMethodDefinition, "IEventBus.HasSubscribers should be generic.");

        var disposeOwnerSubscriptions = RequireMethod(typeof(IEventBus), nameof(IEventBus.DisposeOwnerSubscriptions), typeof(int));
        TestAssert.Equal(1, disposeOwnerSubscriptions.GetParameters().Length);
        TestAssert.Equal(typeof(object), disposeOwnerSubscriptions.GetParameters()[0].ParameterType);

        RequireProperty(typeof(IEventBus), nameof(IEventBus.LastDispatchReport), typeof(EventDispatchReport));
        RequireProperty(typeof(IEventBus), nameof(IEventBus.ActiveSubscriptions), typeof(IReadOnlyList<EventSubscriptionSnapshot>));
        RequireProperty(typeof(IEventSubscription), nameof(IEventSubscription.SubscriptionId), typeof(Guid));
        RequireProperty(typeof(IEventSubscription), nameof(IEventSubscription.EventType), typeof(Type));
        RequireProperty(typeof(IEventSubscription), nameof(IEventSubscription.Owner), typeof(object));
        RequireProperty(typeof(IEventSubscription), nameof(IEventSubscription.IsDisposed), typeof(bool));

        RequireProperty(typeof(EventSubscriptionSnapshot), nameof(EventSubscriptionSnapshot.SubscriptionId), typeof(Guid));
        RequireProperty(typeof(EventSubscriptionSnapshot), nameof(EventSubscriptionSnapshot.EventType), typeof(string));
        RequireProperty(typeof(EventSubscriptionSnapshot), nameof(EventSubscriptionSnapshot.OwnerType), typeof(string));
        RequireProperty(typeof(EventSubscriptionSnapshot), nameof(EventSubscriptionSnapshot.DiagnosticName), typeof(string));
        RequireProperty(typeof(EventSubscriptionSnapshot), nameof(EventSubscriptionSnapshot.Priority), typeof(int));

        RequireProperty(typeof(EventSubscriptionOptions), nameof(EventSubscriptionOptions.Priority), typeof(int));
        RequireProperty(typeof(EventSubscriptionOptions), nameof(EventSubscriptionOptions.DiagnosticName), typeof(string));
        RequireProperty(typeof(EventSubscriptionOptions), nameof(EventSubscriptionOptions.AllowDuplicate), typeof(bool));
        RequireProperty(typeof(EventDispatchReport), nameof(EventDispatchReport.EventType), typeof(string));
        RequireProperty(typeof(EventDispatchReport), nameof(EventDispatchReport.HandlerCount), typeof(int));
        RequireProperty(typeof(EventDispatchReport), nameof(EventDispatchReport.FailureCount), typeof(int));
        RequireProperty(typeof(EventDispatchReport), nameof(EventDispatchReport.Elapsed), typeof(TimeSpan));

        var eventBus = new EventBus();
        TestAssert.Equal("GF-EVENT", eventBus.ServiceName);
        TestAssert.Equal(0, eventBus.RequiredServices.Count);
        TestAssert.Equal(0, eventBus.OptionalServices.Count);
    }

    public static void TypedSubscriptionPublishesMatchingPayloadOnly()
    {
        var bus = new EventBus();
        var owner = new object();
        SampleEvent? received = null;
        var otherEventCalls = 0;

        bus.Subscribe<SampleEvent>(owner, evt => received = evt);
        bus.Subscribe<OtherEvent>(owner, _ => otherEventCalls++);

        TestAssert.True(bus.HasSubscribers<SampleEvent>(), "SampleEvent should have an active subscriber.");
        TestAssert.True(bus.HasSubscribers<OtherEvent>(), "OtherEvent should have an active subscriber.");

        var expected = new SampleEvent("event.sample", 7, Guid.Parse("11111111-1111-1111-1111-111111111111"));
        bus.Publish(expected);

        TestAssert.Equal(expected, received);
        TestAssert.Equal(0, otherEventCalls);
    }

    public static void DisposingSubscriptionPreventsFutureInvocationAndIsIdempotent()
    {
        var bus = new EventBus();
        var calls = 0;
        var subscription = bus.Subscribe<SampleEvent>(new object(), _ => calls++);

        bus.Publish(new SampleEvent("first", 1, Guid.Empty));
        subscription.Dispose();
        subscription.Dispose();
        bus.Publish(new SampleEvent("second", 2, Guid.Empty));

        TestAssert.Equal(1, calls);
        TestAssert.True(subscription.IsDisposed, "Disposed subscription should expose disposed state.");
        TestAssert.True(!bus.HasSubscribers<SampleEvent>(), "Disposed subscription should not remain active.");
    }

    public static void SubscriptionMetadataRemainsReadableAfterDisposal()
    {
        var bus = new EventBus();
        var owner = new object();
        var subscription = bus.Subscribe<SampleEvent>(
            owner,
            _ => { },
            new EventSubscriptionOptions(priority: 5, diagnosticName: "metadata-test", allowDuplicate: true));

        TestAssert.True(subscription.SubscriptionId != Guid.Empty, "Subscription id should be assigned.");
        TestAssert.Equal(typeof(SampleEvent), subscription.EventType);
        TestAssert.True(ReferenceEquals(owner, subscription.Owner), "Subscription should preserve owner object.");
        TestAssert.True(!subscription.IsDisposed, "New subscription should be active.");

        subscription.Dispose();

        TestAssert.Equal(typeof(SampleEvent), subscription.EventType);
        TestAssert.True(ReferenceEquals(owner, subscription.Owner), "Disposed subscription should keep readable owner metadata.");
        TestAssert.True(subscription.IsDisposed, "Subscription should report disposed state after disposal.");
    }

    public static void DispatchUsesPriorityThenSubscriptionOrder()
    {
        var bus = new EventBus();
        var order = new List<string>();
        var owner = new object();

        bus.Subscribe<SampleEvent>(owner, _ => order.Add("default-1"));
        bus.Subscribe<SampleEvent>(owner, _ => order.Add("high-priority"), new EventSubscriptionOptions(priority: -10));
        bus.Subscribe<SampleEvent>(owner, _ => order.Add("default-2"));
        bus.Subscribe<SampleEvent>(owner, _ => order.Add("low-priority"), new EventSubscriptionOptions(priority: 10));

        bus.Publish(new SampleEvent("ordered", 0, Guid.Empty));

        AssertSequence(order, "high-priority", "default-1", "default-2", "low-priority");
    }

    public static void PublishWithoutSubscribersIsSafe()
    {
        var bus = new EventBus();

        TestAssert.True(!bus.HasSubscribers<SampleEvent>(), "No subscribers should be reported before publishing.");
        bus.Publish(new SampleEvent("no-subscribers", 0, Guid.Empty));
        TestAssert.True(!bus.HasSubscribers<SampleEvent>(), "Publishing without subscribers should not add subscribers.");
        TestAssert.True(bus.LastDispatchReport is not null, "Publishing without subscribers should still record a dispatch report.");
        TestAssert.Equal(typeof(SampleEvent).FullName, bus.LastDispatchReport!.EventType);
        TestAssert.Equal(0, bus.LastDispatchReport.HandlerCount);
        TestAssert.Equal(0, bus.LastDispatchReport.FailureCount);
        TestAssert.True(bus.LastDispatchReport.Elapsed >= TimeSpan.Zero, "Dispatch elapsed time should be non-negative.");
    }

    public static void TestPayloadsRemainPlainFrameworkData()
    {
        AssertPlainPayload(typeof(SampleEvent));
        AssertPlainPayload(typeof(OtherEvent));
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, property!.PropertyType);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType)
    {
        var method = owner.GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(method is not null, $"{owner.Name}.{name} method should exist.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private static void AssertPlainPayload(Type payloadType)
    {
        foreach (var memberType in PublicMemberTypes(payloadType))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(memberType),
                $"{payloadType.Name} should not expose forbidden runtime object type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return property.PropertyType;
        }

        foreach (var field in payloadType.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            yield return field.FieldType;
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        return typeof(Godot.GodotObject).IsAssignableFrom(type) ||
            type.FullName?.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) == true ||
            type.FullName?.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) == true ||
            type.FullName?.Contains("ProjectDefault", StringComparison.OrdinalIgnoreCase) == true;
    }

    private readonly record struct SampleEvent(string Key, int Value, Guid TraceId);

    private sealed record OtherEvent(string Key);
}
