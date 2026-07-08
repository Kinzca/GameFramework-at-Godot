using GameFrameworkAtGodot.Core;

internal static class RealtimeConnectionEventBoundaryTests
{
    public static void RootRegistersFallbackRealtimeConnectionServiceAsCoreReplaceableSlot()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var realtime = root.GetService<IRealtimeConnectionService>();
        var descriptor = Descriptor(root, typeof(IRealtimeConnectionService));
        var events = new List<object>();
        var bus = root.GetService<IEventBus>();
        var connecting = bus.Subscribe<RealtimeConnectingEvent>(events, evt => events.Add(evt));
        var failed = bus.Subscribe<RealtimeConnectionFailedEvent>(events, evt => events.Add(evt));
        var reconnect = bus.Subscribe<RealtimeReconnectScheduledEvent>(events, evt => events.Add(evt));
        var result = realtime.ConnectAsync(ValidProfileWithReconnect(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Last(record => record.Code == "gf.network.realtime.adapter.unavailable");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(realtime is FallbackRealtimeConnectionService, "Root should expose a Core fallback realtime service when no concrete adapter is present.");
        TestAssert.Equal(typeof(FallbackRealtimeConnectionService), descriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Fallback realtime service should be an explicit replaceable adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Realtime adapter slots stay non-required so live network absence cannot block Core boot.");
        TestAssert.True(!descriptor.EditorOnly, "Fallback realtime service should be available at runtime.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IDiagnosticsService)), "Fallback realtime service should initialize after diagnostics.");
        TestAssert.True(descriptor.RequiredServices.Contains(typeof(IEventBus)), "Fallback realtime service should publish typed lifecycle events.");
        TestAssert.Equal(RealtimeConnectionStatus.OfflineUnavailable, result.Status);
        TestAssert.Equal("gf.network.realtime.adapter.unavailable", result.ErrorCode);
        TestAssert.Equal("GF-NETWORK", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing concrete realtime adapter must not block Core-only boot.");
        TestAssert.Equal(1, events.OfType<RealtimeConnectingEvent>().Count());
        TestAssert.Equal(1, events.OfType<RealtimeConnectionFailedEvent>().Count());
        TestAssert.Equal(1, events.OfType<RealtimeReconnectScheduledEvent>().Count());
        TestAssert.Equal(TimeSpan.FromSeconds(1), events.OfType<RealtimeReconnectScheduledEvent>().Single().Delay);

        connecting.Dispose();
        failed.Dispose();
        reconnect.Dispose();
        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ServiceLifecycleState.ShutDown, Descriptor(root, typeof(IRealtimeConnectionService)).State);
    }

    public static void FallbackRealtimeLifecycleOperationsAreDeterministicAndSanitized()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var realtime = root.GetService<IRealtimeConnectionService>();
        var bus = root.GetService<IEventBus>();
        var sendFailures = new List<RealtimeSendFailedEvent>();
        var disconnects = new List<RealtimeDisconnectedEvent>();
        var sendFailureSubscription = bus.Subscribe<RealtimeSendFailedEvent>(sendFailures, sendFailures.Add);
        var disconnectSubscription = bus.Subscribe<RealtimeDisconnectedEvent>(disconnects, disconnects.Add);
        var profile = ValidProfile();
        var message = ValidTextMessage();

        var firstConnect = realtime.ConnectAsync(profile, CancellationToken.None).GetAwaiter().GetResult();
        var secondConnect = realtime.ConnectAsync(profile, CancellationToken.None).GetAwaiter().GetResult();
        var sendBeforeConnect = realtime.SendAsync(message, CancellationToken.None).GetAwaiter().GetResult();
        var sendBeforeConnectAgain = realtime.SendAsync(message, CancellationToken.None).GetAwaiter().GetResult();
        var disconnect = realtime.DisconnectAsync(profile.ProfileId, "manual-close", CancellationToken.None).GetAwaiter().GetResult();
        var disconnectAgain = realtime.DisconnectAsync(profile.ProfileId, "manual-close", CancellationToken.None).GetAwaiter().GetResult();
        var unsafeDisconnect = realtime.DisconnectAsync(
            profile.ProfileId,
            "Authorization: Bearer /Users/chengyibo/.secret?token=abc; cookie=session",
            CancellationToken.None).GetAwaiter().GetResult();
        var cancelled = realtime.ConnectAsync(profile, new CancellationToken(canceled: true)).GetAwaiter().GetResult();
        var invalidProfile = realtime.DisconnectAsync("https://example.test/socket", null, CancellationToken.None).GetAwaiter().GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();

        TestAssert.Equal(firstConnect.Status, secondConnect.Status);
        TestAssert.Equal(firstConnect.ErrorCode, secondConnect.ErrorCode);
        TestAssert.Equal(RealtimeConnectionStatus.SendBeforeConnect, sendBeforeConnect.Status);
        TestAssert.Equal(sendBeforeConnect.Status, sendBeforeConnectAgain.Status);
        TestAssert.Equal(sendBeforeConnect.ErrorCode, sendBeforeConnectAgain.ErrorCode);
        TestAssert.Equal(RealtimeConnectionStatus.DisconnectWhenOffline, disconnect.Status);
        TestAssert.Equal(disconnect.Status, disconnectAgain.Status);
        TestAssert.Equal(RealtimeConnectionStatus.DisconnectWhenOffline, unsafeDisconnect.Status);
        TestAssert.Equal("[redacted]", unsafeDisconnect.TransportStatus);
        TestAssert.Equal(RealtimeConnectionStatus.Cancelled, cancelled.Status);
        TestAssert.Equal(RealtimeConnectionStatus.InvalidProfileId, invalidProfile.Status);
        TestAssert.Equal(2, sendFailures.Count);
        TestAssert.Equal(4, disconnects.Count);
        TestAssert.Equal("manual-close", disconnects.First().Reason);
        TestAssert.Equal("[redacted]", disconnects[2].Reason);
        AssertDiagnosticContextKeys(diagnostics.Recent().Last(record => record.Code == "gf.network.realtime.send.before_connect"));
        var unsafeDisconnectDiagnostic = diagnostics.Recent().Last(record => record.Code == "gf.network.realtime.disconnect.offline");
        AssertDiagnosticContextKeys(unsafeDisconnectDiagnostic);
        TestAssert.Equal("[redacted]", unsafeDisconnectDiagnostic.Context["transport_status"]);
        AssertDiagnosticContextKeys(diagnostics.Recent().Last(record => record.Code == "gf.network.realtime.cancelled"));
        AssertNoDiagnosticSecret(diagnostics, "https://example.test");
        AssertNoDiagnosticSecret(diagnostics, "/Users/chengyibo");
        AssertNoDiagnosticSecret(diagnostics, "Bearer");
        AssertNoDiagnosticSecret(diagnostics, "cookie=session");

        sendFailureSubscription.Dispose();
        disconnectSubscription.Dispose();
    }

    public static void RealtimeTypedEventsCarryPlainPayloadsThroughEventBus()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var bus = root.GetService<IEventBus>();
        var connectedEvents = new List<RealtimeConnectedEvent>();
        var receivedEvents = new List<RealtimeMessageReceivedEvent>();
        var connectedSubscription = bus.Subscribe<RealtimeConnectedEvent>(connectedEvents, connectedEvents.Add);
        var receivedSubscription = bus.Subscribe<RealtimeMessageReceivedEvent>(receivedEvents, receivedEvents.Add);
        var message = new RealtimeMessageEnvelope(
            "message.packet.001",
            "realtime.default",
            RealtimeMessagePayloadKind.Binary,
            binaryPayload: [1, 2, 3],
            contentType: "application/octet-stream");

        bus.Publish(new RealtimeConnectedEvent(
            "realtime.default",
            "endpoint.dev.local",
            "local",
            RealtimeTransportKind.LocalTest,
            TimeSpan.FromMilliseconds(1)));
        bus.Publish(new RealtimeMessageReceivedEvent(
            "realtime.default",
            "endpoint.dev.local",
            message,
            TimeSpan.FromMilliseconds(2)));

        TestAssert.Equal(1, connectedEvents.Count);
        TestAssert.Equal("realtime.default", connectedEvents[0].ProfileId);
        TestAssert.Equal(RealtimeTransportKind.LocalTest, connectedEvents[0].TransportKind);
        TestAssert.Equal(1, receivedEvents.Count);
        TestAssert.Equal("message.packet.001", receivedEvents[0].Message.MessageId);
        TestAssert.Equal(RealtimeMessagePayloadKind.Binary, receivedEvents[0].Message.PayloadKind);
        TestAssert.Equal(3L, receivedEvents[0].Message.PayloadSizeBytes);

        connectedSubscription.Dispose();
        receivedSubscription.Dispose();
    }

    public static void ProjectDefaultRealtimeAdapterCanReplaceFallbackBeforeInitialization()
    {
        var replacement = new TrackingRealtimeConnectionService("GF-DEFAULT-REALTIME");
        var root = new FrameworkRootRuntime([new RealtimeAdapterStartupExtension(replacement)]);

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var resolved = root.GetService<IRealtimeConnectionService>();
        var descriptor = Descriptor(root, typeof(IRealtimeConnectionService));
        var profile = ValidProfile();
        var connect = resolved.ConnectAsync(profile, CancellationToken.None).GetAwaiter().GetResult();
        var sent = resolved.SendAsync(ValidTextMessage(), CancellationToken.None).GetAwaiter().GetResult();
        var disconnect = resolved.DisconnectAsync(profile.ProfileId, "done", CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(ReferenceEquals(replacement, resolved), "Project Default realtime adapter should replace the fallback before initialization.");
        TestAssert.Equal(typeof(TrackingRealtimeConnectionService), descriptor.ImplementationType);
        TestAssert.Equal(typeof(FallbackRealtimeConnectionService), descriptor.ReplacedImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault, descriptor.Category);
        TestAssert.True(descriptor.ReplaceableAdapterSlot, "Replacement descriptor should preserve the explicit adapter slot.");
        TestAssert.True(!descriptor.RequiredForCoreBoot, "Project Default realtime adapter must not become a Core boot requirement.");
        TestAssert.Equal(ServiceLifecycleState.Ready, descriptor.State);
        TestAssert.Equal(1, replacement.InitializeCount);
        TestAssert.Equal(RealtimeConnectionFallbackStatus.ConcreteAdapter, resolved.FallbackStatus);
        TestAssert.Equal(RealtimeConnectionStatus.Connected, connect.Status);
        TestAssert.True(connect.Succeeded, "Tracking adapter should prove replacement can connect.");
        TestAssert.Equal(RealtimeConnectionStatus.MessageSent, sent.Status);
        TestAssert.Equal(RealtimeConnectionStatus.Disconnected, disconnect.Status);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public static void RealtimeAdapterReplacementAfterRuntimeReadyIsRejected()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var original = root.GetService<IRealtimeConnectionService>();
        var replacementOptions = new ServiceRegistrationOptions(
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            replaceableAdapterSlot: true);

        TestAssert.Throws<InvalidOperationException>(() =>
            root.Context.Services.Register<IRealtimeConnectionService>(
                new TrackingRealtimeConnectionService("GF-LATE-REALTIME"),
                replacementOptions));

        TestAssert.True(ReferenceEquals(original, root.GetService<IRealtimeConnectionService>()), "Rejected late replacement should leave the fallback realtime service active.");
        TestAssert.Equal(typeof(FallbackRealtimeConnectionService), Descriptor(root, typeof(IRealtimeConnectionService)).ImplementationType);
        TestAssert.Equal(ServiceLifecycleState.Ready, Descriptor(root, typeof(IRealtimeConnectionService)).State);
    }

    private static ServiceDescriptor Descriptor(FrameworkRootRuntime root, Type serviceType)
    {
        return root.Context.Services.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static RealtimeConnectionProfile ValidProfile()
    {
        return new RealtimeConnectionProfile(
            "realtime.default",
            "endpoint.dev.local",
            RealtimeTransportKind.WebSocket,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            RealtimeReconnectPolicy.Disabled,
            "local");
    }

    private static RealtimeConnectionProfile ValidProfileWithReconnect()
    {
        return new RealtimeConnectionProfile(
            "realtime.default",
            "endpoint.dev.local",
            RealtimeTransportKind.WebSocket,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            new RealtimeReconnectPolicy(RealtimeReconnectPolicyKind.FixedDelay, 2, TimeSpan.FromSeconds(1)),
            "local");
    }

    private static RealtimeMessageEnvelope ValidTextMessage()
    {
        return new RealtimeMessageEnvelope(
            "message.home.open",
            "realtime.default",
            RealtimeMessagePayloadKind.Text,
            "open-home",
            contentType: "text/plain");
    }

    private static void AssertDiagnosticContextKeys(FrameworkDiagnosticRecord diagnostic)
    {
        var expectedKeys = new[]
        {
            "elapsed_ms",
            "endpoint_id",
            "environment_id",
            "error_code",
            "message_id",
            "profile_id",
            "retry_count",
            "status",
            "transport_kind",
            "transport_status"
        };
        var actualKeys = diagnostic.Context.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        TestAssert.Equal(string.Join(",", expectedKeys), string.Join(",", actualKeys));
    }

    private static void AssertNoDiagnosticSecret(IDiagnosticsService diagnostics, string secret)
    {
        var combined = string.Join(
            "\n",
            diagnostics.Recent().Select(record =>
                record.Message + "\n" +
                string.Join("\n", record.Context.Select(pair => pair.Key + "=" + pair.Value))));
        TestAssert.True(
            !combined.Contains(secret, StringComparison.Ordinal),
            $"Realtime diagnostics should not leak {secret}.");
    }

    private sealed class RealtimeAdapterStartupExtension : IFrameworkStartupExtension
    {
        private readonly IRealtimeConnectionService _service;

        public RealtimeAdapterStartupExtension(IRealtimeConnectionService service)
        {
            _service = service;
        }

        public string ExtensionId => "projectdefault.realtime.test";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false,
                    replaceableAdapterSlot: true));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            _ = procedureService;
            return FrameworkExtensionRegistrationResult.Success(
                ExtensionId,
                ["realtime.default"],
                "Project Default realtime adapter registered for lifecycle tests.");
        }
    }

    private sealed class TrackingRealtimeConnectionService : IRealtimeConnectionService
    {
        private RealtimeConnectionProfile? _connectedProfile;

        public TrackingRealtimeConnectionService(string serviceName)
        {
            ServiceName = serviceName;
        }

        public string ServiceName { get; }

        public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IEventBus)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializeCount { get; private set; }

        public RealtimeConnectionFallbackStatus FallbackStatus => RealtimeConnectionFallbackStatus.ConcreteAdapter;

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            InitializeCount++;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _connectedProfile = null;
            return Task.CompletedTask;
        }

        public Task<RealtimeConnectionResult> ConnectAsync(
            RealtimeConnectionProfile profile,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(profile);
            cancellationToken.ThrowIfCancellationRequested();
            _connectedProfile = profile;
            return Task.FromResult(RealtimeConnectionResult.Connected(profile, TimeSpan.Zero));
        }

        public Task<RealtimeConnectionResult> SendAsync(
            RealtimeMessageEnvelope message,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(message);
            cancellationToken.ThrowIfCancellationRequested();
            if (_connectedProfile is null)
            {
                return Task.FromResult(RealtimeConnectionResult.SendBeforeConnect(message, TimeSpan.Zero));
            }

            return Task.FromResult(RealtimeConnectionResult.MessageSent(_connectedProfile, message, TimeSpan.Zero));
        }

        public Task<RealtimeConnectionResult> DisconnectAsync(
            string profileId,
            string? reason,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_connectedProfile is null)
            {
                return Task.FromResult(RealtimeConnectionResult.DisconnectWhenOffline(profileId, reason, TimeSpan.Zero));
            }

            var profile = _connectedProfile;
            _connectedProfile = null;
            return Task.FromResult(RealtimeConnectionResult.Disconnected(profile, reason, TimeSpan.Zero));
        }
    }
}
