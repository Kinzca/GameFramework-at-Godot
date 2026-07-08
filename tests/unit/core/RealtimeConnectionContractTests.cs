using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class RealtimeConnectionContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "WebSocketPeer",
        "StreamPeerTcp",
        "HttpClient",
        "System.Net.Sockets",
        "GeekServer",
        "Protobuf",
        "PlatformSdk",
        "GameFrameworkAtGodot.ProjectDefault"
    ];

    public static void RealtimeConnectionContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IRealtimeConnectionService)), "IRealtimeConnectionService should be lifecycle-compatible.");
        RequireProperty(typeof(IRealtimeConnectionService), nameof(IRealtimeConnectionService.FallbackStatus), typeof(RealtimeConnectionFallbackStatus));
        RequireMethod(
            typeof(IRealtimeConnectionService),
            nameof(IRealtimeConnectionService.ConnectAsync),
            typeof(Task<RealtimeConnectionResult>),
            typeof(RealtimeConnectionProfile),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IRealtimeConnectionService),
            nameof(IRealtimeConnectionService.SendAsync),
            typeof(Task<RealtimeConnectionResult>),
            typeof(RealtimeMessageEnvelope),
            typeof(CancellationToken));
        RequireMethod(
            typeof(IRealtimeConnectionService),
            nameof(IRealtimeConnectionService.DisconnectAsync),
            typeof(Task<RealtimeConnectionResult>),
            typeof(string),
            typeof(string),
            typeof(CancellationToken));

        RequireProperty(typeof(RealtimeConnectionProfileId), nameof(RealtimeConnectionProfileId.Value), typeof(string));
        RequireProperty(typeof(RealtimeMessageId), nameof(RealtimeMessageId.Value), typeof(string));
        RequireProperty(typeof(RealtimeReconnectPolicy), nameof(RealtimeReconnectPolicy.Kind), typeof(RealtimeReconnectPolicyKind));
        RequireProperty(typeof(RealtimeReconnectPolicy), nameof(RealtimeReconnectPolicy.MaxAttempts), typeof(int));
        RequireProperty(typeof(RealtimeReconnectPolicy), nameof(RealtimeReconnectPolicy.InitialDelay), typeof(TimeSpan));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.ProfileId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.EndpointId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.TransportKind), typeof(RealtimeTransportKind));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.ConnectTimeout), typeof(TimeSpan));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.HeartbeatInterval), typeof(TimeSpan));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.ReconnectPolicy), typeof(RealtimeReconnectPolicy));
        RequireProperty(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.EnvironmentId), typeof(string));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.MessageId), typeof(string));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.ProfileId), typeof(string));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.PayloadKind), typeof(RealtimeMessagePayloadKind));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.TextPayload), typeof(string));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.BinaryPayload), typeof(IReadOnlyList<byte>));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.ContentType), typeof(string));
        RequireProperty(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.PayloadSizeBytes), typeof(long));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.Succeeded), typeof(bool));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.Status), typeof(RealtimeConnectionStatus));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.ProfileId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.EndpointId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.EnvironmentId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.TransportKind), typeof(RealtimeTransportKind));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.MessageId), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.TransportStatus), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.RetryCount), typeof(int));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.ErrorCode), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.Message), typeof(string));
        RequireProperty(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.Elapsed), typeof(TimeSpan));

        foreach (var type in RealtimePublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void RealtimeProfilesMessagesAndResultsRejectInvalidInvariants()
    {
        RequireNoPublicSetter(typeof(RealtimeConnectionProfile), nameof(RealtimeConnectionProfile.ProfileId));
        RequireNoPublicSetter(typeof(RealtimeMessageEnvelope), nameof(RealtimeMessageEnvelope.MessageId));
        RequireNoPublicSetter(typeof(RealtimeConnectionResult), nameof(RealtimeConnectionResult.Status));

        var profile = ValidProfile();
        var reconnect = new RealtimeReconnectPolicy(RealtimeReconnectPolicyKind.FixedDelay, 2, TimeSpan.FromSeconds(1));
        var reconnectProfile = new RealtimeConnectionProfile(
            "realtime.default",
            "endpoint.dev.local",
            RealtimeTransportKind.WebSocket,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(5),
            reconnect,
            "local");
        var text = new RealtimeMessageEnvelope(
            "message.home.open",
            "realtime.default",
            RealtimeMessagePayloadKind.Text,
            "hello",
            contentType: "text/plain");
        var binary = new RealtimeMessageEnvelope(
            "message.packet.001",
            "realtime.default",
            RealtimeMessagePayloadKind.Binary,
            binaryPayload: [1, 2, 3],
            contentType: "application/octet-stream");
        var offline = RealtimeConnectionResult.OfflineUnavailable(profile, TimeSpan.FromMilliseconds(2));
        var sent = RealtimeConnectionResult.MessageSent(profile, text, TimeSpan.Zero);
        var invalidProfile = RealtimeConnectionResult.InvalidProfile(
            new RealtimeConnectionProfile("https://example.test/socket", "endpoint.dev.local", RealtimeTransportKind.Tcp),
            TimeSpan.Zero);
        var unsafeResult = new RealtimeConnectionResult(
            RealtimeConnectionStatus.OfflineUnavailable,
            "realtime.default",
            "endpoint.dev.local",
            "https://api.example.test/runtime?token=secret",
            RealtimeTransportKind.WebSocket,
            messageId: null,
            transportStatus: "Authorization: Bearer secret; cookie=session",
            retryCount: 0,
            "gf.network.realtime.adapter.unavailable",
            "Unsafe diagnostic payload.",
            TimeSpan.Zero);
        var unsafeErrorResult = new RealtimeConnectionResult(
            RealtimeConnectionStatus.OfflineUnavailable,
            "realtime.default",
            "endpoint.dev.local",
            "local",
            RealtimeTransportKind.WebSocket,
            messageId: null,
            transportStatus: "offline_fallback",
            retryCount: 0,
            "token=secret",
            "Failure leaked /Users/chengyibo/.secret",
            TimeSpan.Zero);

        TestAssert.Equal("realtime.default", new RealtimeConnectionProfileId(" realtime.default ").Value);
        TestAssert.Equal("message.packet.001", new RealtimeMessageId(" message.packet.001 ").Value);
        TestAssert.True(!RealtimeConnectionProfileId.TryNormalize("https://example.test/socket", out _), "Profile ids must not be raw URLs.");
        TestAssert.True(!RealtimeMessageId.TryNormalize("Message.Packet.001", out _), "Message ids must be lowercase stable keys.");
        TestAssert.Equal(RealtimeReconnectPolicyKind.FixedDelay, reconnectProfile.ReconnectPolicy.Kind);
        TestAssert.Equal(2, reconnectProfile.ReconnectPolicy.MaxAttempts);
        TestAssert.Equal(TimeSpan.FromSeconds(1), reconnectProfile.ReconnectPolicy.InitialDelay);
        TestAssert.Equal(RealtimeMessagePayloadKind.Text, text.PayloadKind);
        TestAssert.Equal(5L, text.PayloadSizeBytes);
        TestAssert.Equal(3L, binary.PayloadSizeBytes);
        TestAssert.Equal(RealtimeConnectionStatus.OfflineUnavailable, offline.Status);
        TestAssert.Equal("offline_fallback", offline.TransportStatus);
        TestAssert.Equal("gf.network.realtime.adapter.unavailable", offline.ErrorCode);
        TestAssert.True(!offline.Succeeded, "Offline fallback must not claim success.");
        TestAssert.True(sent.Succeeded, "Concrete adapter send results can report success.");
        TestAssert.Equal("message.home.open", sent.MessageId);
        TestAssert.Equal("[redacted]", invalidProfile.ProfileId);
        TestAssert.Equal("[redacted]", unsafeResult.EnvironmentId);
        TestAssert.Equal("[redacted]", unsafeResult.TransportStatus);
        TestAssert.Equal("gf.network.realtime.failure", unsafeErrorResult.ErrorCode);
        TestAssert.Equal("[redacted]", unsafeErrorResult.Message);

        TestAssert.Throws<ArgumentException>(() => new RealtimeConnectionProfileId("https://example.test/socket"));
        TestAssert.Throws<ArgumentException>(() => new RealtimeMessageId("message.bad/path"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new RealtimeReconnectPolicy(RealtimeReconnectPolicyKind.Manual, -1));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new RealtimeReconnectPolicy(RealtimeReconnectPolicyKind.FixedDelay, 1, TimeSpan.FromSeconds(-1)));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new RealtimeConnectionProfile("realtime.default", "endpoint.dev.local", RealtimeTransportKind.LocalTest, TimeSpan.FromSeconds(-1)));
        TestAssert.Throws<ArgumentException>(() => new RealtimeMessageEnvelope("message.empty", "realtime.default", RealtimeMessagePayloadKind.Text));
        TestAssert.Throws<ArgumentException>(() => new RealtimeMessageEnvelope("message.empty", "realtime.default", RealtimeMessagePayloadKind.Binary, binaryPayload: []));
        TestAssert.Throws<ArgumentException>(() => new RealtimeConnectionResult(
            RealtimeConnectionStatus.OfflineUnavailable,
            "realtime.default",
            "endpoint.dev.local",
            "local",
            RealtimeTransportKind.WebSocket,
            messageId: null,
            transportStatus: "offline_fallback",
            retryCount: 0,
            errorCode: null,
            "Missing error code.",
            TimeSpan.Zero));
        TestAssert.Throws<ArgumentException>(() => new RealtimeConnectionResult(
            RealtimeConnectionStatus.Connected,
            "realtime.default",
            "endpoint.dev.local",
            "local",
            RealtimeTransportKind.WebSocket,
            messageId: null,
            transportStatus: "connected",
            retryCount: 0,
            errorCode: "gf.network.realtime.invalid",
            "Invalid success.",
            TimeSpan.Zero));
    }

    public static void RealtimeLifecycleEventsArePlainTypedPayloads()
    {
        RequireProperty(typeof(RealtimeConnectingEvent), nameof(RealtimeConnectingEvent.ProfileId), typeof(string));
        RequireProperty(typeof(RealtimeConnectedEvent), nameof(RealtimeConnectedEvent.EndpointId), typeof(string));
        RequireProperty(typeof(RealtimeMessageReceivedEvent), nameof(RealtimeMessageReceivedEvent.Message), typeof(RealtimeMessageEnvelope));
        RequireProperty(typeof(RealtimeSendFailedEvent), nameof(RealtimeSendFailedEvent.Status), typeof(RealtimeConnectionStatus));
        RequireProperty(typeof(RealtimeDisconnectedEvent), nameof(RealtimeDisconnectedEvent.Reason), typeof(string));
        RequireProperty(typeof(RealtimeReconnectScheduledEvent), nameof(RealtimeReconnectScheduledEvent.Attempt), typeof(int));
        RequireProperty(typeof(RealtimeConnectionFailedEvent), nameof(RealtimeConnectionFailedEvent.ErrorCode), typeof(string));

        foreach (var type in RealtimeEventTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void RealtimeContractSourceAvoidsTransportAndProtocolLeakage()
    {
        foreach (var path in RealtimeContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden realtime boundary token {token}.");
            }
        }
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

    private static IEnumerable<Type> RealtimePublicTypes()
    {
        yield return typeof(IRealtimeConnectionService);
        yield return typeof(RealtimeConnectionFallbackStatus);
        yield return typeof(RealtimeConnectionStatus);
        yield return typeof(RealtimeConnectionProfileId);
        yield return typeof(RealtimeMessageId);
        yield return typeof(RealtimeTransportKind);
        yield return typeof(RealtimeReconnectPolicyKind);
        yield return typeof(RealtimeReconnectPolicy);
        yield return typeof(RealtimeConnectionProfile);
        yield return typeof(RealtimeMessagePayloadKind);
        yield return typeof(RealtimeMessageEnvelope);
        yield return typeof(RealtimeConnectionResult);
        yield return typeof(FallbackRealtimeConnectionService);
        foreach (var eventType in RealtimeEventTypes())
        {
            yield return eventType;
        }
    }

    private static IEnumerable<Type> RealtimeEventTypes()
    {
        yield return typeof(RealtimeConnectingEvent);
        yield return typeof(RealtimeConnectedEvent);
        yield return typeof(RealtimeMessageReceivedEvent);
        yield return typeof(RealtimeSendFailedEvent);
        yield return typeof(RealtimeDisconnectedEvent);
        yield return typeof(RealtimeReconnectScheduledEvent);
        yield return typeof(RealtimeConnectionFailedEvent);
    }

    private static IEnumerable<string> RealtimeContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IRealtimeConnectionService.cs"),
            Path.Combine(runtime, "RealtimeConnectionFallbackStatus.cs"),
            Path.Combine(runtime, "RealtimeConnectionStatus.cs"),
            Path.Combine(runtime, "RealtimeConnectionProfileId.cs"),
            Path.Combine(runtime, "RealtimeMessageId.cs"),
            Path.Combine(runtime, "RealtimeTransportKind.cs"),
            Path.Combine(runtime, "RealtimeReconnectPolicyKind.cs"),
            Path.Combine(runtime, "RealtimeReconnectPolicy.cs"),
            Path.Combine(runtime, "RealtimeConnectionProfile.cs"),
            Path.Combine(runtime, "RealtimeMessagePayloadKind.cs"),
            Path.Combine(runtime, "RealtimeMessageEnvelope.cs"),
            Path.Combine(runtime, "RealtimeConnectionResult.cs"),
            Path.Combine(runtime, "RealtimeConnectionLifecycleEvents.cs"),
            Path.Combine(runtime, "RealtimeDiagnosticText.cs"),
            Path.Combine(runtime, "FallbackRealtimeConnectionService.cs")
        ];
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static void RequireNoPublicSetter(Type owner, string name)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        TestAssert.True(property!.SetMethod is null, $"{owner.Name}.{name} should not expose a public setter.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("HttpClient", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("System.Net.Sockets", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("StreamPeer", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("WebSocketPeer", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GeekServer", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Protobuf", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
