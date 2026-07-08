namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by the Core download boundary.
/// </summary>
public sealed record DownloadResult
{
    /// <summary>Creates a download result.</summary>
    public DownloadResult(
        DownloadStatus status,
        string endpointId,
        string candidateId,
        string remotePath,
        string stagingPath,
        DownloadStagingPathCategory stagingPathCategory,
        string? expectedHash,
        long? expectedSizeBytes,
        long bytesDownloaded,
        int retryCount,
        string? errorCode,
        string message,
        TimeSpan elapsed,
        DownloadStagedCandidate? stagedCandidate)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Download status must be defined.");
        }

        if (!Enum.IsDefined(stagingPathCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(stagingPathCategory), "Download staging category must be defined.");
        }

        if (expectedSizeBytes is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedSizeBytes), "Expected download size cannot be negative.");
        }

        if (bytesDownloaded < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytesDownloaded), "Downloaded byte count cannot be negative.");
        }

        if (retryCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(retryCount), "Retry count cannot be negative.");
        }

        ValidateInvariants(status, errorCode, stagedCandidate);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        EndpointId = NetworkEndpointId.TryNormalize(endpointId, out var normalizedEndpoint) ? normalizedEndpoint : "[redacted]";
        CandidateId = DownloadCandidateId.TryNormalize(candidateId, out var normalizedCandidate) ? normalizedCandidate : "[redacted]";
        RemotePath = DownloadRemotePath.TryNormalize(remotePath, out var normalizedRemotePath) ? normalizedRemotePath : "[redacted]";
        StagingPath = stagingPathCategory == DownloadStagingPathCategory.UserGameFrameworkDownloads &&
            !string.IsNullOrWhiteSpace(stagingPath)
            ? stagingPath.Trim()
            : "[redacted]";
        StagingPathCategory = stagingPathCategory;
        ExpectedHash = DownloadExpectedHashMetadata.Normalize(expectedHash, nameof(expectedHash));
        ExpectedSizeBytes = expectedSizeBytes;
        BytesDownloaded = bytesDownloaded;
        RetryCount = retryCount;
        ErrorCode = status == DownloadStatus.Succeeded ? null : errorCode!.Trim();
        Message = message.Trim();
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        StagedCandidate = stagedCandidate;
    }

    /// <summary>Gets whether the download was staged by a concrete adapter.</summary>
    public bool Succeeded => Status == DownloadStatus.Succeeded;

    /// <summary>Gets the download status.</summary>
    public DownloadStatus Status { get; }

    /// <summary>Gets the normalized endpoint id or a redacted placeholder.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the normalized candidate id or a redacted placeholder.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the normalized endpoint-local remote path or a redacted placeholder.</summary>
    public string RemotePath { get; }

    /// <summary>Gets the approved staging path or a redacted placeholder.</summary>
    public string StagingPath { get; }

    /// <summary>Gets the staging path diagnostic category.</summary>
    public DownloadStagingPathCategory StagingPathCategory { get; }

    /// <summary>Gets optional expected content hash metadata.</summary>
    public string? ExpectedHash { get; }

    /// <summary>Gets optional expected content size metadata.</summary>
    public long? ExpectedSizeBytes { get; }

    /// <summary>Gets the number of bytes written into the staging boundary.</summary>
    public long BytesDownloaded { get; }

    /// <summary>Gets the retry count observed by the boundary.</summary>
    public int RetryCount { get; }

    /// <summary>Gets the stable diagnostic code for failed or unavailable results.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets elapsed operation time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Gets staged-only handoff metadata when the request boundary is valid.</summary>
    public DownloadStagedCandidate? StagedCandidate { get; }

    /// <summary>Creates an offline-unavailable result for a valid staged request.</summary>
    public static DownloadResult OfflineUnavailable(
        DownloadRequest request,
        DownloadStagingPolicyResult staging,
        TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(staging);
        if (!staging.Succeeded)
        {
            throw new ArgumentException("Offline download fallback requires an approved staging path.", nameof(staging));
        }

        return new DownloadResult(
            DownloadStatus.OfflineUnavailable,
            request.EndpointId,
            request.CandidateId,
            request.RemotePath,
            staging.NormalizedPath!,
            staging.Category,
            request.ExpectedHash,
            request.ExpectedSizeBytes,
            bytesDownloaded: 0,
            retryCount: 0,
            "gf.network.download.adapter.unavailable",
            "No concrete download adapter is registered; candidate was not downloaded or activated.",
            elapsed,
            new DownloadStagedCandidate(
                request.EndpointId,
                request.CandidateId,
                request.RemotePath,
                staging.NormalizedPath!,
                request.ExpectedHash,
                request.ExpectedSizeBytes));
    }

    /// <summary>Creates an invalid-endpoint result.</summary>
    public static DownloadResult InvalidEndpoint(DownloadRequest request, DownloadStagingPolicyResult staging, TimeSpan elapsed)
    {
        return Invalid(DownloadStatus.InvalidEndpointId, request, staging, "gf.network.download.endpoint.invalid", "Download endpoint id is invalid.", elapsed);
    }

    /// <summary>Creates an invalid-candidate result.</summary>
    public static DownloadResult InvalidCandidate(DownloadRequest request, DownloadStagingPolicyResult staging, TimeSpan elapsed)
    {
        return Invalid(DownloadStatus.InvalidCandidateId, request, staging, "gf.network.download.candidate.invalid", "Download candidate id is invalid.", elapsed);
    }

    /// <summary>Creates an invalid-remote-path result.</summary>
    public static DownloadResult InvalidRemotePath(DownloadRequest request, DownloadStagingPolicyResult staging, TimeSpan elapsed)
    {
        return Invalid(DownloadStatus.InvalidRemotePath, request, staging, "gf.network.download.remote_path.invalid", "Download remote path is invalid or unsafe.", elapsed);
    }

    /// <summary>Creates an invalid-staging-path result.</summary>
    public static DownloadResult InvalidStagingPath(DownloadRequest request, DownloadStagingPolicyResult staging, TimeSpan elapsed)
    {
        return Invalid(
            DownloadStatus.InvalidStagingPath,
            request,
            staging,
            staging.ErrorCode ?? "gf.network.download.staging_path.invalid",
            staging.Message,
            elapsed);
    }

    /// <summary>Creates a cancelled result.</summary>
    public static DownloadResult Cancelled(DownloadRequest request, DownloadStagingPolicyResult staging, TimeSpan elapsed)
    {
        return Invalid(DownloadStatus.Cancelled, request, staging, "gf.network.download.cancelled", "Download was cancelled before a concrete adapter could run.", elapsed);
    }

    private static DownloadResult Invalid(
        DownloadStatus status,
        DownloadRequest request,
        DownloadStagingPolicyResult staging,
        string errorCode,
        string message,
        TimeSpan elapsed)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(staging);
        return new DownloadResult(
            status,
            request.EndpointId,
            request.CandidateId,
            request.RemotePath,
            staging.NormalizedPath ?? staging.OriginalPath,
            staging.Category,
            request.ExpectedHash,
            request.ExpectedSizeBytes,
            bytesDownloaded: 0,
            retryCount: 0,
            errorCode,
            message,
            elapsed,
            stagedCandidate: null);
    }

    private static void ValidateInvariants(
        DownloadStatus status,
        string? errorCode,
        DownloadStagedCandidate? stagedCandidate)
    {
        if (status == DownloadStatus.Succeeded)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Succeeded download results cannot include an error code.", nameof(errorCode));
            }

            if (stagedCandidate is null)
            {
                throw new ArgumentException("Succeeded download results require staged candidate metadata.", nameof(stagedCandidate));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed or unavailable download results require a stable error code.", nameof(errorCode));
        }
    }
}
