namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback request service that preserves boot when no concrete network adapter is installed.
/// </summary>
public sealed class FallbackNetworkRequestService : INetworkRequestService
{
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IVersionService? _versionService;

    /// <inheritdoc />
    public string ServiceName => "GF-NETWORK";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IVersionService)];

    /// <inheritdoc />
    public NetworkRequestFallbackStatus FallbackStatus => NetworkRequestFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _versionService = context.Services.TryGet<IVersionService>(out var versionService) ? versionService : null;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<NetworkResponse> SendAsync(NetworkRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        NetworkResponse result;
        if (cancellationToken.IsCancellationRequested)
        {
            result = NetworkResponse.Cancelled(request, TimeSpan.Zero);
            EmitResult(result, FrameworkDiagnosticSeverity.Info, "Network request cancelled");
            return Task.FromResult(result);
        }

        if (!NetworkEndpointId.TryNormalize(request.EndpointId, out _))
        {
            result = NetworkResponse.InvalidEndpoint(request, TimeSpan.Zero);
            EmitResult(result, FrameworkDiagnosticSeverity.Warning, "Network request rejected");
            return Task.FromResult(result);
        }

        if (!NetworkRequestMethod.TryNormalize(request.Method, out _))
        {
            result = NetworkResponse.InvalidMethod(request, TimeSpan.Zero);
            EmitResult(result, FrameworkDiagnosticSeverity.Warning, "Network request rejected");
            return Task.FromResult(result);
        }

        if (!NetworkRelativePath.TryNormalize(request.RelativePath, out _))
        {
            result = NetworkResponse.InvalidRelativePath(request, TimeSpan.Zero);
            EmitResult(result, FrameworkDiagnosticSeverity.Warning, "Network request rejected");
            return Task.FromResult(result);
        }

        result = NetworkResponse.OfflineUnavailable(request, ResolveEnvironmentId(request), TimeSpan.Zero);
        EmitResult(result, FrameworkDiagnosticSeverity.Warning, "Network request fallback no-op");
        return Task.FromResult(result);
    }

    private string? ResolveEnvironmentId(NetworkRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.EnvironmentId)
            ? request.EnvironmentId
            : _versionService?.Current.Environment;
    }

    private void EmitResult(
        NetworkResponse response,
        FrameworkDiagnosticSeverity severity,
        string title)
    {
        if (response.ErrorCode is null)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            response.ErrorCode,
            title,
            response.Message,
            blocksBoot: false,
            context: CreateDiagnosticContext(response),
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register network request adapter",
                    "Register a Project Default, Optional, or project-specific network request adapter before features require live HTTP-style requests.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")
            ],
            relatedAdrIds: ["ADR-0018", "ADR-0016", "ADR-0002", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-024", "TR-systems-index-017", "TR-game-concept-002", "TR-game-concept-003", "TR-game-concept-008"]);
    }

    private static IReadOnlyDictionary<string, string> CreateDiagnosticContext(NetworkResponse response)
    {
        return new Dictionary<string, string>
        {
            ["endpoint_id"] = response.EndpointId,
            ["environment_id"] = response.EnvironmentId ?? "unknown",
            ["status"] = response.Status.ToString(),
            ["transport_status"] = response.TransportStatus ?? "none",
            ["elapsed_ms"] = ((long)response.Elapsed.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["retry_count"] = response.RetryCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["bytes_sent"] = response.BytesSent.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["bytes_received"] = response.BytesReceived.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["error_code"] = response.ErrorCode ?? "none"
        };
    }
}
