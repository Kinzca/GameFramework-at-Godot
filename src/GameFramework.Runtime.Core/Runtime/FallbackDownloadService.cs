namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback download service that preserves boot when no concrete download adapter is installed.
/// </summary>
public sealed class FallbackDownloadService : IDownloadService
{
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();

    /// <inheritdoc />
    public string ServiceName => "GF-NETWORK";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public DownloadFallbackStatus FallbackStatus => DownloadFallbackStatus.FallbackActive;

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
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DownloadResult> DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgressSnapshot>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var staging = DownloadStagingPolicy.Validate(request.StagingPath);
        DownloadResult result;
        FrameworkDiagnosticSeverity severity;
        string title;

        if (cancellationToken.IsCancellationRequested)
        {
            result = DownloadResult.Cancelled(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Info;
            title = "Download cancelled";
        }
        else if (!NetworkEndpointId.TryNormalize(request.EndpointId, out _))
        {
            result = DownloadResult.InvalidEndpoint(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Download request rejected";
        }
        else if (!DownloadCandidateId.TryNormalize(request.CandidateId, out _))
        {
            result = DownloadResult.InvalidCandidate(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Download request rejected";
        }
        else if (!DownloadRemotePath.TryNormalize(request.RemotePath, out _))
        {
            result = DownloadResult.InvalidRemotePath(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Download request rejected";
        }
        else if (!staging.Succeeded)
        {
            result = DownloadResult.InvalidStagingPath(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Download staging path rejected";
        }
        else
        {
            result = DownloadResult.OfflineUnavailable(request, staging, TimeSpan.Zero);
            severity = FrameworkDiagnosticSeverity.Warning;
            title = "Download fallback no-op";
        }

        progress?.Report(DownloadProgressSnapshot.FromResult(result));
        EmitResult(result, severity, title);
        return Task.FromResult(result);
    }

    private void EmitResult(DownloadResult result, FrameworkDiagnosticSeverity severity, string title)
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
                    "Register download adapter",
                    "Register a Project Default, Optional, or project-specific download adapter before features require live candidate downloads.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0018-network-boundary-and-transport-adapter-strategy.md")
            ],
            relatedAdrIds: ["ADR-0018", "ADR-0017", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-024", "TR-systems-index-023", "TR-systems-index-017", "TR-game-concept-008"]);
    }

    private static IReadOnlyDictionary<string, string> CreateDiagnosticContext(DownloadResult result)
    {
        return new Dictionary<string, string>
        {
            ["endpoint_id"] = result.EndpointId,
            ["candidate_id"] = result.CandidateId,
            ["staged_path_category"] = result.StagingPathCategory.ToString(),
            ["bytes_downloaded"] = result.BytesDownloaded.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["expected_size_bytes"] = result.ExpectedSizeBytes?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unknown",
            ["elapsed_ms"] = ((long)result.Elapsed.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["retry_count"] = result.RetryCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["status"] = result.Status.ToString(),
            ["error_code"] = result.ErrorCode ?? "none"
        };
    }
}
