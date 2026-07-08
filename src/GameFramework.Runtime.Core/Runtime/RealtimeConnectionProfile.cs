namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain realtime connection profile passed to the Core realtime connection boundary.
/// </summary>
public sealed record RealtimeConnectionProfile
{
    /// <summary>Creates a realtime connection profile.</summary>
    public RealtimeConnectionProfile(
        string profileId,
        string endpointId,
        RealtimeTransportKind transportKind,
        TimeSpan? connectTimeout = null,
        TimeSpan? heartbeatInterval = null,
        RealtimeReconnectPolicy? reconnectPolicy = null,
        string? environmentId = null)
    {
        if (!Enum.IsDefined(transportKind))
        {
            throw new ArgumentOutOfRangeException(nameof(transportKind), "Realtime transport kind must be defined.");
        }

        ProfileId = profileId?.Trim() ?? string.Empty;
        EndpointId = endpointId?.Trim() ?? string.Empty;
        TransportKind = transportKind;
        ConnectTimeout = NormalizeDuration(connectTimeout ?? TimeSpan.FromSeconds(10), nameof(connectTimeout));
        HeartbeatInterval = NormalizeDuration(heartbeatInterval ?? TimeSpan.FromSeconds(30), nameof(heartbeatInterval));
        ReconnectPolicy = reconnectPolicy ?? RealtimeReconnectPolicy.Disabled;
        EnvironmentId = string.IsNullOrWhiteSpace(environmentId) ? null : environmentId.Trim();
    }

    /// <summary>Gets the realtime profile id candidate.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the endpoint catalog id candidate.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the backend-neutral transport category.</summary>
    public RealtimeTransportKind TransportKind { get; }

    /// <summary>Gets the connect timeout policy input.</summary>
    public TimeSpan ConnectTimeout { get; }

    /// <summary>Gets the heartbeat interval policy input.</summary>
    public TimeSpan HeartbeatInterval { get; }

    /// <summary>Gets reconnect policy metadata.</summary>
    public RealtimeReconnectPolicy ReconnectPolicy { get; }

    /// <summary>Gets the optional environment id supplied by the caller.</summary>
    public string? EnvironmentId { get; }

    private static TimeSpan NormalizeDuration(TimeSpan value, string parameterName)
    {
        if (value < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Realtime profile durations cannot be negative.");
        }

        return value;
    }
}
