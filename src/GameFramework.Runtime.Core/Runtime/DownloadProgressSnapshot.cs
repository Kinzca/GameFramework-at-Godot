namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain progress and completion diagnostic payload for staged downloads.
/// </summary>
public sealed record DownloadProgressSnapshot
{
    /// <summary>Creates a download progress snapshot.</summary>
    public DownloadProgressSnapshot(
        string endpointId,
        string candidateId,
        DownloadStagingPathCategory stagingPathCategory,
        long bytesDownloaded,
        long? expectedSizeBytes,
        TimeSpan elapsed,
        int retryCount,
        DownloadStatus status,
        string? errorCode)
    {
        if (!Enum.IsDefined(stagingPathCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(stagingPathCategory), "Download staging category must be defined.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Download status must be defined.");
        }

        if (bytesDownloaded < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytesDownloaded), "Downloaded byte count cannot be negative.");
        }

        if (expectedSizeBytes is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedSizeBytes), "Expected size cannot be negative.");
        }

        if (retryCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(retryCount), "Retry count cannot be negative.");
        }

        EndpointId = NetworkEndpointId.TryNormalize(endpointId, out var normalizedEndpoint) ? normalizedEndpoint : "[redacted]";
        CandidateId = DownloadCandidateId.TryNormalize(candidateId, out var normalizedCandidate) ? normalizedCandidate : "[redacted]";
        StagingPathCategory = stagingPathCategory;
        BytesDownloaded = bytesDownloaded;
        ExpectedSizeBytes = expectedSizeBytes;
        Elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        RetryCount = retryCount;
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
    }

    /// <summary>Gets the normalized endpoint id or a redacted placeholder.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the normalized candidate id or a redacted placeholder.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the staging path diagnostic category.</summary>
    public DownloadStagingPathCategory StagingPathCategory { get; }

    /// <summary>Gets the number of bytes downloaded into the staging boundary.</summary>
    public long BytesDownloaded { get; }

    /// <summary>Gets the expected size metadata when known.</summary>
    public long? ExpectedSizeBytes { get; }

    /// <summary>Gets elapsed operation time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Gets the retry count observed by the boundary.</summary>
    public int RetryCount { get; }

    /// <summary>Gets the current or final download status.</summary>
    public DownloadStatus Status { get; }

    /// <summary>Gets the stable diagnostic error code when the snapshot represents a failure.</summary>
    public string? ErrorCode { get; }

    /// <summary>Creates a final progress snapshot from a download result.</summary>
    public static DownloadProgressSnapshot FromResult(DownloadResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new DownloadProgressSnapshot(
            result.EndpointId,
            result.CandidateId,
            result.StagingPathCategory,
            result.BytesDownloaded,
            result.ExpectedSizeBytes,
            result.Elapsed,
            result.RetryCount,
            result.Status,
            result.ErrorCode);
    }
}
