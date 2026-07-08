namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by the Core realtime connection boundary.
/// </summary>
public sealed record RealtimeConnectionResult
{
    /// <summary>Creates a realtime connection result.</summary>
    public RealtimeConnectionResult(
        RealtimeConnectionStatus status,
        string profileId,
        string endpointId,
        string? environmentId,
        RealtimeTransportKind transportKind,
        string? messageId,
        string? transportStatus,
        int retryCount,
        string? errorCode,
        string message,
        TimeSpan elapsed)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Realtime connection status must be defined.");
        }

        if (!Enum.IsDefined(transportKind))
        {
            throw new ArgumentOutOfRangeException(nameof(transportKind), "Realtime transport kind must be defined.");
        }

        if (retryCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(retryCount), "Realtime retry count cannot be negative.");
        }

        ValidateInvariants(status, errorCode);

        Status = status;
        ProfileId = RealtimeConnectionProfileId.TryNormalize(profileId, out var normalizedProfileId) ? normalizedProfileId : "[redacted]";
        EndpointId = NetworkEndpointId.TryNormalize(endpointId, out var normalizedEndpointId) ? normalizedEndpointId : "[redacted]";
        EnvironmentId = RealtimeDiagnosticText.SanitizeOptional(environmentId);
        TransportKind = transportKind;
        MessageId = RealtimeMessageId.TryNormalize(messageId, out var normalizedMessageId) ? normalizedMessageId : null;
        TransportStatus = RealtimeDiagnosticText.SanitizeOptional(transportStatus);
        RetryCount = retryCount;
        ErrorCode = IsSuccess(status) ? null : RequireErrorCode(errorCode, nameof(errorCode));
        Message = RequireMessage(message, nameof(message));
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    /// <summary>Gets whether the operation succeeded through a concrete adapter.</summary>
    public bool Succeeded => IsSuccess(Status);

    /// <summary>Gets the realtime lifecycle status.</summary>
    public RealtimeConnectionStatus Status { get; }

    /// <summary>Gets the normalized profile id or a redacted placeholder.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the normalized endpoint id or a redacted placeholder.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the environment id when known.</summary>
    public string? EnvironmentId { get; }

    /// <summary>Gets the transport category.</summary>
    public RealtimeTransportKind TransportKind { get; }

    /// <summary>Gets the normalized message id when the result is tied to a message.</summary>
    public string? MessageId { get; }

    /// <summary>Gets the sanitized transport status when available.</summary>
    public string? TransportStatus { get; }

    /// <summary>Gets the retry count observed by the boundary.</summary>
    public int RetryCount { get; }

    /// <summary>Gets the stable diagnostic code for failed or unavailable results.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the elapsed operation duration.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Creates a successful connection result.</summary>
    public static RealtimeConnectionResult Connected(RealtimeConnectionProfile profile, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.Connected,
            profile.ProfileId,
            profile.EndpointId,
            profile.EnvironmentId,
            profile.TransportKind,
            messageId: null,
            transportStatus: "connected",
            retryCount: 0,
            errorCode: null,
            "Realtime connection established by a concrete adapter.",
            elapsed);
    }

    /// <summary>Creates a successful send result.</summary>
    public static RealtimeConnectionResult MessageSent(
        RealtimeConnectionProfile profile,
        RealtimeMessageEnvelope message,
        TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(message);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.MessageSent,
            profile.ProfileId,
            profile.EndpointId,
            profile.EnvironmentId,
            profile.TransportKind,
            message.MessageId,
            "sent",
            retryCount: 0,
            errorCode: null,
            "Realtime message accepted by a concrete adapter.",
            elapsed);
    }

    /// <summary>Creates a successful disconnect result.</summary>
    public static RealtimeConnectionResult Disconnected(RealtimeConnectionProfile profile, string? reason, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.Disconnected,
            profile.ProfileId,
            profile.EndpointId,
            profile.EnvironmentId,
            profile.TransportKind,
            messageId: null,
            transportStatus: RealtimeDiagnosticText.SanitizeOptional(reason) ?? "disconnected",
            retryCount: 0,
            errorCode: null,
            "Realtime connection closed by a concrete adapter.",
            elapsed);
    }

    /// <summary>Creates an offline-unavailable result for a valid profile.</summary>
    public static RealtimeConnectionResult OfflineUnavailable(RealtimeConnectionProfile profile, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.OfflineUnavailable,
            profile.ProfileId,
            profile.EndpointId,
            profile.EnvironmentId,
            profile.TransportKind,
            messageId: null,
            transportStatus: "offline_fallback",
            retryCount: 0,
            "gf.network.realtime.adapter.unavailable",
            "No concrete realtime connection adapter is registered; live connection was not attempted.",
            elapsed);
    }

    /// <summary>Creates an invalid-profile result.</summary>
    public static RealtimeConnectionResult InvalidProfile(RealtimeConnectionProfile profile, TimeSpan elapsed)
    {
        return Invalid(
            RealtimeConnectionStatus.InvalidProfileId,
            profile,
            messageId: null,
            "gf.network.realtime.profile.invalid",
            "Realtime profile id is invalid.",
            elapsed);
    }

    /// <summary>Creates an invalid-endpoint result.</summary>
    public static RealtimeConnectionResult InvalidEndpoint(RealtimeConnectionProfile profile, TimeSpan elapsed)
    {
        return Invalid(
            RealtimeConnectionStatus.InvalidEndpointId,
            profile,
            messageId: null,
            "gf.network.realtime.endpoint.invalid",
            "Realtime endpoint id is invalid.",
            elapsed);
    }

    /// <summary>Creates a cancelled profile operation result.</summary>
    public static RealtimeConnectionResult Cancelled(RealtimeConnectionProfile profile, TimeSpan elapsed)
    {
        return Invalid(
            RealtimeConnectionStatus.Cancelled,
            profile,
            messageId: null,
            "gf.network.realtime.cancelled",
            "Realtime operation was cancelled before a concrete adapter could run.",
            elapsed);
    }

    /// <summary>Creates an invalid-message result.</summary>
    public static RealtimeConnectionResult InvalidMessage(RealtimeMessageEnvelope message, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.InvalidMessage,
            message.ProfileId,
            endpointId: string.Empty,
            environmentId: null,
            RealtimeTransportKind.LocalTest,
            message.MessageId,
            transportStatus: null,
            retryCount: 0,
            "gf.network.realtime.message.invalid",
            "Realtime message envelope is invalid.",
            elapsed);
    }

    /// <summary>Creates a send-before-connect result.</summary>
    public static RealtimeConnectionResult SendBeforeConnect(RealtimeMessageEnvelope message, TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.SendBeforeConnect,
            message.ProfileId,
            endpointId: string.Empty,
            environmentId: null,
            RealtimeTransportKind.LocalTest,
            message.MessageId,
            "offline_fallback",
            retryCount: 0,
            "gf.network.realtime.send.before_connect",
            "Realtime message was not sent because the profile is not connected.",
            elapsed);
    }

    /// <summary>Creates a disconnect-when-offline result.</summary>
    public static RealtimeConnectionResult DisconnectWhenOffline(string profileId, string? reason, TimeSpan elapsed)
    {
        return new RealtimeConnectionResult(
            RealtimeConnectionStatus.DisconnectWhenOffline,
            profileId,
            endpointId: string.Empty,
            environmentId: null,
            RealtimeTransportKind.LocalTest,
            messageId: null,
            transportStatus: RealtimeDiagnosticText.SanitizeOptional(reason) ?? "offline_fallback",
            retryCount: 0,
            "gf.network.realtime.disconnect.offline",
            "Realtime disconnect was a no-op because the profile is not connected.",
            elapsed);
    }

    private static RealtimeConnectionResult Invalid(
        RealtimeConnectionStatus status,
        RealtimeConnectionProfile profile,
        string? messageId,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new RealtimeConnectionResult(
            status,
            profile.ProfileId,
            profile.EndpointId,
            profile.EnvironmentId,
            profile.TransportKind,
            messageId,
            transportStatus: null,
            retryCount: 0,
            errorCode,
            message,
            elapsed);
    }

    private static bool IsSuccess(RealtimeConnectionStatus status)
    {
        return status is
            RealtimeConnectionStatus.Connected or
            RealtimeConnectionStatus.MessageSent or
            RealtimeConnectionStatus.Disconnected;
    }

    private static void ValidateInvariants(RealtimeConnectionStatus status, string? errorCode)
    {
        if (IsSuccess(status))
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Succeeded realtime results cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed or unavailable realtime results require a stable error code.", nameof(errorCode));
        }
    }

    private static string RequireErrorCode(string? errorCode, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode, parameterName);
        return RealtimeDiagnosticText.SanitizeCode(errorCode.Trim());
    }

    private static string RequireMessage(string? message, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message, parameterName);
        return RealtimeDiagnosticText.Sanitize(message);
    }
}
