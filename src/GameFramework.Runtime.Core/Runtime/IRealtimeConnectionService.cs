namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned realtime connection boundary for replaceable realtime adapters.
/// </summary>
public interface IRealtimeConnectionService : IFrameworkService
{
    /// <summary>Gets whether the resolved service is the Core fallback.</summary>
    RealtimeConnectionFallbackStatus FallbackStatus { get; }

    /// <summary>Connects a realtime profile through the active connection adapter boundary.</summary>
    Task<RealtimeConnectionResult> ConnectAsync(
        RealtimeConnectionProfile profile,
        CancellationToken cancellationToken);

    /// <summary>Sends a realtime message through the active connection adapter boundary.</summary>
    Task<RealtimeConnectionResult> SendAsync(
        RealtimeMessageEnvelope message,
        CancellationToken cancellationToken);

    /// <summary>Disconnects a realtime profile through the active connection adapter boundary.</summary>
    Task<RealtimeConnectionResult> DisconnectAsync(
        string profileId,
        string? reason,
        CancellationToken cancellationToken);
}
