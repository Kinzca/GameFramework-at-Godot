namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain request DTO passed to the Core download boundary.
/// </summary>
public sealed record DownloadRequest
{
    /// <summary>Creates a staged download request.</summary>
    public DownloadRequest(
        string endpointId,
        string candidateId,
        string remotePath,
        string stagingPath,
        string? expectedHash = null,
        long? expectedSizeBytes = null,
        TimeSpan? timeout = null)
    {
        if (expectedSizeBytes is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedSizeBytes), "Expected download size cannot be negative.");
        }

        EndpointId = endpointId?.Trim() ?? string.Empty;
        CandidateId = candidateId?.Trim() ?? string.Empty;
        RemotePath = remotePath?.Trim() ?? string.Empty;
        StagingPath = stagingPath?.Trim() ?? string.Empty;
        ExpectedHash = DownloadExpectedHashMetadata.Normalize(expectedHash, nameof(expectedHash));
        ExpectedSizeBytes = expectedSizeBytes;
        Timeout = timeout ?? TimeSpan.FromMinutes(2);
    }

    /// <summary>Gets the endpoint catalog id candidate.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the stable remote candidate id.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the endpoint-local remote candidate path.</summary>
    public string RemotePath { get; }

    /// <summary>Gets the requested local staging path candidate.</summary>
    public string StagingPath { get; }

    /// <summary>Gets the optional expected content hash metadata.</summary>
    public string? ExpectedHash { get; }

    /// <summary>Gets the optional expected content size metadata.</summary>
    public long? ExpectedSizeBytes { get; }

    /// <summary>Gets the operation timeout policy input.</summary>
    public TimeSpan Timeout { get; }

}
