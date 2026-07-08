using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# typed event bus for Core-owned framework notifications.
/// </summary>
public sealed class EventBus : IEventBus
{
    private readonly object _sync = new();
    private readonly List<SubscriptionEntry> _subscriptions = [];
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private EventDispatchReport? _lastDispatchReport;
    private long _nextSequence;

    /// <inheritdoc />
    public string ServiceName => "GF-EVENT";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public EventDispatchReport? LastDispatchReport
    {
        get
        {
            lock (_sync)
            {
                return _lastDispatchReport;
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<EventSubscriptionSnapshot> ActiveSubscriptions
    {
        get
        {
            lock (_sync)
            {
                return Array.AsReadOnly(
                    _subscriptions
                        .Where(subscription => !subscription.IsDisposed)
                        .OrderBy(subscription => subscription.Sequence)
                        .Select(CreateSnapshot)
                        .ToArray());
            }
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var undisposedSubscriptions = DisposeAllSubscriptions();

        foreach (var subscription in undisposedSubscriptions)
        {
            ReportUndisposedSubscription(subscription);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public IEventSubscription Subscribe<TEvent>(
        object owner,
        Action<TEvent> handler,
        EventSubscriptionOptions? options = null)
        where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(handler);

        var effectiveOptions = options ?? EventSubscriptionOptions.Default;
        var eventType = typeof(TEvent);
        SubscriptionEntry? duplicate;
        SubscriptionEntry? entry = null;

        lock (_sync)
        {
            duplicate = effectiveOptions.AllowDuplicate
                ? null
                : FindDuplicate(eventType, owner, handler);

            if (duplicate is null)
            {
                entry = new SubscriptionEntry(
                    this,
                    Guid.NewGuid(),
                    eventType,
                    owner,
                    handler,
                    effectiveOptions,
                    _nextSequence++);
                _subscriptions.Add(entry);
            }
        }

        if (duplicate is not null)
        {
            ReportDuplicateSubscription(eventType, owner, handler, effectiveOptions, duplicate);
            throw new InvalidOperationException(
                $"Duplicate event subscription rejected for {FormatType(eventType)} and owner {FormatType(owner.GetType())}.");
        }

        return entry!;
    }

    /// <inheritdoc />
    public void Publish<TEvent>(TEvent evt)
        where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(evt);

        var eventType = typeof(TEvent);
        var start = Stopwatch.GetTimestamp();
        var handlers = SnapshotHandlers(eventType);
        var failureCount = 0;

        foreach (var handler in handlers)
        {
            try
            {
                handler.Invoke(evt);
            }
            catch (Exception ex)
            {
                failureCount++;
                ReportHandlerFailure(handler, eventType, ex);
            }
        }

        RecordDispatchReport(
            new EventDispatchReport(
                FormatType(eventType),
                handlers.Length,
                failureCount,
                Stopwatch.GetElapsedTime(start)));
    }

    /// <inheritdoc />
    public bool HasSubscribers<TEvent>()
        where TEvent : notnull
    {
        var eventType = typeof(TEvent);

        lock (_sync)
        {
            return _subscriptions.Any(subscription => !subscription.IsDisposed && subscription.EventType == eventType);
        }
    }

    /// <inheritdoc />
    public int DisposeOwnerSubscriptions(object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return DisposeSubscriptionsForOwner(owner).Length;
    }

    private SubscriptionEntry? FindDuplicate(Type eventType, object owner, Delegate handler)
    {
        return _subscriptions.FirstOrDefault(subscription =>
            !subscription.IsDisposed &&
            subscription.EventType == eventType &&
            ReferenceEquals(subscription.Owner, owner) &&
            subscription.MatchesHandler(handler));
    }

    private SubscriptionEntry[] SnapshotHandlers(Type eventType)
    {
        lock (_sync)
        {
            return _subscriptions
                .Where(subscription => !subscription.IsDisposed && subscription.EventType == eventType)
                .OrderBy(subscription => subscription.Options.Priority)
                .ThenBy(subscription => subscription.Sequence)
                .ToArray();
        }
    }

    private void RecordDispatchReport(EventDispatchReport report)
    {
        lock (_sync)
        {
            _lastDispatchReport = report;
        }
    }

    private SubscriptionEntry[] DisposeSubscriptionsForOwner(object owner)
    {
        lock (_sync)
        {
            var ownedSubscriptions = _subscriptions
                .Where(subscription => !subscription.IsDisposed && ReferenceEquals(subscription.Owner, owner))
                .OrderBy(subscription => subscription.Sequence)
                .ToArray();

            foreach (var subscription in ownedSubscriptions)
            {
                subscription.MarkDisposed();
            }

            _subscriptions.RemoveAll(subscription => subscription.IsDisposed);
            return ownedSubscriptions;
        }
    }

    private SubscriptionEntry[] DisposeAllSubscriptions()
    {
        lock (_sync)
        {
            var activeSubscriptions = _subscriptions
                .Where(subscription => !subscription.IsDisposed)
                .OrderBy(subscription => subscription.Sequence)
                .ToArray();

            foreach (var subscription in activeSubscriptions)
            {
                subscription.MarkDisposed();
            }

            _subscriptions.RemoveAll(subscription => subscription.IsDisposed);
            return activeSubscriptions;
        }
    }

    private void Dispose(SubscriptionEntry entry)
    {
        lock (_sync)
        {
            if (entry.MarkDisposed())
            {
                _subscriptions.Remove(entry);
            }
        }
    }

    private void ReportUndisposedSubscription(SubscriptionEntry subscription)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.event.undisposed_subscription",
            "Undisposed event subscription cleaned up",
            $"An active subscription for {FormatType(subscription.EventType)} was still owned during event bus shutdown.",
            blocksBoot: false,
            context: BuildUndisposedSubscriptionContext(subscription),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Dispose subscription during lifecycle shutdown",
                    "Store the IEventSubscription handle and dispose it during service shutdown, procedure exit, adapter deactivation, or node cleanup.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0005-event-bus-and-godot-signal-boundary.md")
            ],
            relatedAdrIds: ["ADR-0005", "ADR-0003", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-005", "TR-game-concept-008"]);
    }

    private void ReportDuplicateSubscription(
        Type eventType,
        object owner,
        Delegate handler,
        EventSubscriptionOptions attemptedOptions,
        SubscriptionEntry duplicate)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.event.duplicate_subscription",
            "Duplicate event subscription rejected",
            $"Duplicate subscription rejected for {FormatType(eventType)}.",
            blocksBoot: false,
            context: BuildSubscriptionContext(eventType, owner, handler, attemptedOptions, duplicate),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Dispose existing subscription or allow duplicate",
                    "Dispose the existing subscription before subscribing again, or set AllowDuplicate=true when duplicate delivery is intentional.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0005-event-bus-and-godot-signal-boundary.md")
            ],
            relatedAdrIds: ["ADR-0005", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-005", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private void ReportHandlerFailure(SubscriptionEntry subscription, Type eventType, Exception exception)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Error,
            "gf.event.handler_failed",
            "Event handler failed",
            $"A handler for {FormatType(eventType)} failed with {exception.GetType().Name}.",
            blocksBoot: false,
            context: BuildHandlerFailureContext(subscription, exception),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect event handler",
                    "Inspect the handler diagnostic name, owner type, and event type; fix the throwing subscriber without relying on event dispatch to stop.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0005-event-bus-and-godot-signal-boundary.md")
            ],
            relatedAdrIds: ["ADR-0005", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-005", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private static Dictionary<string, string> BuildSubscriptionContext(
        Type eventType,
        object owner,
        Delegate handler,
        EventSubscriptionOptions attemptedOptions,
        SubscriptionEntry duplicate)
    {
        var context = new Dictionary<string, string>
        {
            ["event_type"] = FormatType(eventType),
            ["owner_type"] = FormatType(owner.GetType()),
            ["handler_method"] = FormatHandler(handler),
            ["duplicate_subscription_id"] = duplicate.SubscriptionId.ToString()
        };

        var diagnosticName = attemptedOptions.DiagnosticName ?? duplicate.Options.DiagnosticName;
        if (!string.IsNullOrWhiteSpace(diagnosticName))
        {
            context["diagnostic_name"] = diagnosticName;
        }

        return context;
    }

    private static Dictionary<string, string> BuildHandlerFailureContext(
        SubscriptionEntry subscription,
        Exception exception)
    {
        var context = new Dictionary<string, string>
        {
            ["event_type"] = FormatType(subscription.EventType),
            ["owner_type"] = FormatType(subscription.Owner.GetType()),
            ["handler_method"] = FormatHandler(subscription.Handler),
            ["subscription_id"] = subscription.SubscriptionId.ToString(),
            ["exception_type"] = exception.GetType().FullName ?? exception.GetType().Name,
            ["exception_message"] = exception.Message
        };

        if (!string.IsNullOrWhiteSpace(subscription.Options.DiagnosticName))
        {
            context["diagnostic_name"] = subscription.Options.DiagnosticName;
        }

        return context;
    }

    private static Dictionary<string, string> BuildUndisposedSubscriptionContext(SubscriptionEntry subscription)
    {
        var context = new Dictionary<string, string>
        {
            ["event_type"] = FormatType(subscription.EventType),
            ["owner_type"] = FormatType(subscription.Owner.GetType()),
            ["handler_method"] = FormatHandler(subscription.Handler),
            ["subscription_id"] = subscription.SubscriptionId.ToString()
        };

        if (!string.IsNullOrWhiteSpace(subscription.Options.DiagnosticName))
        {
            context["diagnostic_name"] = subscription.Options.DiagnosticName;
        }

        return context;
    }

    private static EventSubscriptionSnapshot CreateSnapshot(SubscriptionEntry subscription)
    {
        return new EventSubscriptionSnapshot(
            subscription.SubscriptionId,
            FormatType(subscription.EventType),
            FormatType(subscription.Owner.GetType()),
            subscription.Options.DiagnosticName,
            subscription.Options.Priority);
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }

    private static string FormatHandler(Delegate handler)
    {
        var method = handler.Method;
        return method.DeclaringType is { } declaringType
            ? $"{FormatType(declaringType)}.{method.Name}"
            : method.Name;
    }

    private sealed class SubscriptionEntry : IEventSubscription
    {
        private readonly EventBus _ownerBus;
        private readonly Delegate _handler;
        private bool _isDisposed;

        public SubscriptionEntry(
            EventBus ownerBus,
            Guid subscriptionId,
            Type eventType,
            object owner,
            Delegate handler,
            EventSubscriptionOptions options,
            long sequence)
        {
            _ownerBus = ownerBus;
            SubscriptionId = subscriptionId;
            EventType = eventType;
            Owner = owner;
            _handler = handler;
            Options = options;
            Sequence = sequence;
        }

        public EventSubscriptionOptions Options { get; }

        public long Sequence { get; }

        public Delegate Handler => _handler;

        public Guid SubscriptionId { get; }

        public Type EventType { get; }

        public object Owner { get; }

        public bool IsDisposed => _isDisposed;

        public void Dispose()
        {
            _ownerBus.Dispose(this);
        }

        public void Invoke<TEvent>(TEvent evt)
            where TEvent : notnull
        {
            if (_isDisposed)
            {
                return;
            }

            ((Action<TEvent>)_handler)(evt);
        }

        public bool MatchesHandler(Delegate handler)
        {
            return _handler.Equals(handler);
        }

        public bool MarkDisposed()
        {
            if (_isDisposed)
            {
                return false;
            }

            _isDisposed = true;
            return true;
        }
    }
}
