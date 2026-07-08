namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Staged-only metadata handed from GF-NETWORK to GF-RESOURCE validation.
/// </summary>
public sealed record DownloadStagedCandidate
{
    /// <summary>Creates staged download candidate metadata.</summary>
    public DownloadStagedCandidate(
        string endpointId,
        string candidateId,
        string remotePath,
        string stagingPath,
        string? expectedHash,
        long? expectedSizeBytes)
    {
        if (expectedSizeBytes is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedSizeBytes), "Expected staged candidate size cannot be negative.");
        }

        EndpointId = NetworkEndpointId.Require(endpointId);
        CandidateId = DownloadCandidateId.Require(candidateId);
        RemotePath = DownloadRemotePath.Require(remotePath);
        var staging = DownloadStagingPolicy.Validate(stagingPath);
        if (!staging.Succeeded)
        {
            throw new ArgumentException("Staged candidate metadata requires an approved staging path.", nameof(stagingPath));
        }

        StagingPath = staging.NormalizedPath!;
        ExpectedHash = DownloadExpectedHashMetadata.Normalize(expectedHash, nameof(expectedHash));
        ExpectedSizeBytes = expectedSizeBytes;
    }

    /// <summary>Gets the normalized endpoint id.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the normalized candidate id.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the normalized endpoint-local remote path.</summary>
    public string RemotePath { get; }

    /// <summary>Gets the approved staging path.</summary>
    public string StagingPath { get; }

    /// <summary>Gets optional expected content hash metadata.</summary>
    public string? ExpectedHash { get; }

    /// <summary>Gets optional expected size metadata.</summary>
    public long? ExpectedSizeBytes { get; }

    /// <summary>Gets whether this metadata is only staged and still requires GF-RESOURCE validation.</summary>
    public bool StagedOnly => true;

    /// <summary>Gets whether GF-NETWORK attempted resource patch activation.</summary>
    public bool ActivatesResourcePatch => false;
}
