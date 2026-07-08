namespace GameFrameworkAtGodot.Core;

/// <summary>Published when a realtime profile begins connecting.</summary>
public sealed record RealtimeConnectingEvent(
    string ProfileId,
    string EndpointId,
    string? EnvironmentId,
    RealtimeTransportKind TransportKind,
    TimeSpan ConnectTimeout);

/// <summary>Published when a concrete realtime adapter establishes a connection.</summary>
public sealed record RealtimeConnectedEvent(
    string ProfileId,
    string EndpointId,
    string? EnvironmentId,
    RealtimeTransportKind TransportKind,
    TimeSpan Elapsed);

/// <summary>Published when a realtime message is received from a concrete adapter.</summary>
public sealed record RealtimeMessageReceivedEvent(
    string ProfileId,
    string EndpointId,
    RealtimeMessageEnvelope Message,
    TimeSpan Elapsed);

/// <summary>Published when a realtime send operation fails or is rejected.</summary>
public sealed record RealtimeSendFailedEvent(
    string ProfileId,
    string? MessageId,
    RealtimeConnectionStatus Status,
    string? ErrorCode,
    string Message);

/// <summary>Published when a realtime profile disconnects or a fallback disconnect is observed.</summary>
public sealed record RealtimeDisconnectedEvent(
    string ProfileId,
    string EndpointId,
    RealtimeConnectionStatus Status,
    string? Reason,
    string? ErrorCode);

/// <summary>Published when a future reconnect attempt is scheduled by policy metadata.</summary>
public sealed record RealtimeReconnectScheduledEvent(
    string ProfileId,
    string EndpointId,
    int Attempt,
    TimeSpan Delay,
    string? ErrorCode);

/// <summary>Published when a realtime connection attempt fails or is rejected.</summary>
public sealed record RealtimeConnectionFailedEvent(
    string ProfileId,
    string EndpointId,
    RealtimeConnectionStatus Status,
    string? ErrorCode,
    string Message);
