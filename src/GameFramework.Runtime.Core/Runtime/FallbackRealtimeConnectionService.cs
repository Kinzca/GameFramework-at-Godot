namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback realtime service that preserves boot when no concrete realtime adapter is installed.
/// </summary>
public sealed class FallbackRealtimeConnectionService : IRealtimeConnectionService
{
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;

    /// <inheritdoc />
    public string ServiceName => "GF-NETWORK";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService), typeof(IEventBus)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public RealtimeConnectionFallbackStatus FallbackStatus => RealtimeConnectionFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.Get<IEventBus>();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<RealtimeConnectionResult> ConnectAsync(
        RealtimeConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        RealtimeConnectionResult result;
        FrameworkDiagnosticSeverity severity;
        string title;

        if (cancellationToken.IsCancellationRequested)
        {
            result = RealtimeConnectionResult.Cancelled(profile, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Info;
            title = "Realtime connect cancelled";
            PublishConnectionFailed(result);
        }
        else if (!RealtimeConnectionProfileId.TryNormalize(profile.ProfileId, out _))
        {
            result = RealtimeConnectionResult.InvalidProfile(profile, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime profile rejected";
            PublishConnectionFailed(result);
        }
        else if (!NetworkEndpointId.TryNormalize(profile.EndpointId, out _))
        {
            result = RealtimeConnectionResult.InvalidEndpoint(profile, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime endpoint rejected";
            PublishConnectionFailed(result);
        }
        else
        {
            PublishConnecting(profile);
            result = RealtimeConnectionResult.OfflineUnavailable(profile, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime fallback no-op";
            PublishConnectionFailed(result);
            PublishReconnectScheduledIfNeeded(profile, result);
        }

        EmitResult(result, severity, title);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<RealtimeConnectionResult> SendAsync(
        RealtimeMessageEnvelope message,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        RealtimeConnectionResult result;
        FrameworkDiagnosticSeverity severity;
        string title;

        if (cancellationToken.IsCancellationRequested)
        {
            result = new RealtimeConnectionResult(
                RealtimeConnectionStatus.Cancelled,
                message.ProfileId,
                endpointId: string.Empty,
                environmentId: null,
                RealtimeTransportKind.LocalTest,
                message.MessageId,
                transportStatus: null,
                retryCount: 0,
                "gf.network.realtime.cancelled",
                "Realtime send was cancelled before a concrete adapter could run.",
                TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Info;
            title = "Realtime send cancelled";
        }
        else if (!RealtimeConnectionProfileId.TryNormalize(message.ProfileId, out _) ||
                 !RealtimeMessageId.TryNormalize(message.MessageId, out _))
        {
            result = RealtimeConnectionResult.InvalidMessage(message, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime message rejected";
        }
        else
        {
            result = RealtimeConnectionResult.SendBeforeConnect(message, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime send rejected";
        }

        PublishSendFailed(result);
        EmitResult(result, severity, title);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<RealtimeConnectionResult> DisconnectAsync(
        string profileId,
        string? reason,
        CancellationToken cancellationToken)
    {
        RealtimeConnectionResult result;
        FrameworkDiagnosticSeverity severity;
        string title;

        if (cancellationToken.IsCancellationRequested)
        {
            result = new RealtimeConnectionResult(
                RealtimeConnectionStatus.Cancelled,
                profileId,
                endpointId: string.Empty,
                environmentId: null,
                RealtimeTransportKind.LocalTest,
                messageId: null,
                transportStatus: null,
                retryCount: 0,
                "gf.network.realtime.cancelled",
                "Realtime disconnect was cancelled before a concrete adapter could run.",
                TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Info;
            title = "Realtime disconnect cancelled";
        }
        else if (!RealtimeConnectionProfileId.TryNormalize(profileId, out _))
        {
            result = new RealtimeConnectionResult(
                RealtimeConnectionStatus.InvalidProfileId,
                profileId,
                endpointId: string.Empty,
                environmentId: null,
                RealtimeTransportKind.LocalTest,
                messageId: null,
                transportStatus: null,
                retryCount: 0,
                "gf.network.realtime.profile.invalid",
                "Realtime profile id is invalid.",
                TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Realtime profile rejected";
        }
        else
        {
            result = RealtimeConnectionResult.DisconnectWhenOffline(profileId, reason, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Info;
            title = "Realtime disconnect fallback no-op";
        }

        PublishDisconnected(result, reason);
        EmitResult(result, severity, title);
        return Task.FromResult(result);
    }

    private void PublishConnecting(RealtimeConnectionProfile profile)
    {
        _eventBus?.Publish(new RealtimeConnectingEvent(
            RealtimeConnectionProfileId.Require(profile.ProfileId),
            NetworkEndpointId.Require(profile.EndpointId),
            profile.EnvironmentId,
            profile.TransportKind,
            profile.ConnectTimeout));
    }

    private void PublishConnectionFailed(RealtimeConnectionResult result)
    {
        _eventBus?.Publish(new RealtimeConnectionFailedEvent(
            result.ProfileId,
            result.EndpointId,
            result.Status,
            result.ErrorCode,
            result.Message));
    }

    private void PublishSendFailed(RealtimeConnectionResult result)
    {
        _eventBus?.Publish(new RealtimeSendFailedEvent(
            result.ProfileId,
            result.MessageId,
            result.Status,
            result.ErrorCode,
            result.Message));
    }

    private void PublishDisconnected(RealtimeConnectionResult result, string? reason)
    {
        _eventBus?.Publish(new RealtimeDisconnectedEvent(
            result.ProfileId,
            result.EndpointId,
            result.Status,
            RealtimeDiagnosticText.SanitizeOptional(reason),
            result.ErrorCode));
    }

    private void PublishReconnectScheduledIfNeeded(
        RealtimeConnectionProfile profile,
        RealtimeConnectionResult result)
    {
        if (profile.ReconnectPolicy.Kind == RealtimeReconnectPolicyKind.Disabled ||
            profile.ReconnectPolicy.MaxAttempts == 0)
        {
            return;
        }

        _eventBus?.Publish(new RealtimeReconnectScheduledEvent(
            result.ProfileId,
            result.EndpointId,
            Attempt: 1,
            profile.ReconnectPolicy.InitialDelay,
            result.ErrorCode));
    }

    private void EmitResult(
        RealtimeConnectionResult result,
        FrameworkDiagnosticSeverity severity,
        string title)
    {
        if (result.ErrorCode is null)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            result.ErrorCode,
            title,
            result.Message,
            blocksBoot: false,
            context: CreateDiagnosticContext(result),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register realtime adapter",
                    "Register a Project Default, Optional, or project-specific realtime adapter before features require live realtime connections.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")
            ],
            relatedAdrIds: ["ADR-0018", "ADR-0005", "ADR-0016", "ADR-0002"],
            relatedTraceabilityIds: ["TR-systems-index-024", "TR-systems-index-017", "TR-game-concept-002", "TR-game-concept-003", "TR-game-concept-008"]);
    }

    private static IReadOnlyDictionary<string, string> CreateDiagnosticContext(RealtimeConnectionResult result)
    {
        return new Dictionary<string, string>
        {
            ["endpoint_id"] = result.EndpointId,
            ["environment_id"] = result.EnvironmentId ?? "unknown",
            ["error_code"] = result.ErrorCode ?? "none",
            ["elapsed_ms"] = ((long)result.Elapsed.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["message_id"] = result.MessageId ?? "none",
            ["profile_id"] = result.ProfileId,
            ["retry_count"] = result.RetryCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["status"] = result.Status.ToString(),
            ["transport_kind"] = result.TransportKind.ToString(),
            ["transport_status"] = result.TransportStatus ?? "none"
        };
    }
}
