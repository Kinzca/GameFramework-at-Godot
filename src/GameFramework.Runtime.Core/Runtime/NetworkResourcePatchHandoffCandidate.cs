namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain staged download metadata handed from GF-NETWORK to GF-RESOURCE validation.
/// </summary>
public sealed record NetworkResourcePatchHandoffCandidate
{
    /// <summary>Creates a staged resource patch handoff candidate.</summary>
    public NetworkResourcePatchHandoffCandidate(
        string endpointId,
        string candidateId,
        string remotePath,
        string stagingPath,
        string? expectedHash,
        long? expectedSizeBytes,
        long bytesDownloaded,
        NetworkResourcePatchSourceCategory sourceCategory,
        string? manifestFormatVersionId,
        string? resourceManifestVersionId,
        string? runtimeResourceVersionId)
    {
        if (expectedSizeBytes is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedSizeBytes), "Expected resource patch size cannot be negative.");
        }

        if (bytesDownloaded < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bytesDownloaded), "Resource patch byte count cannot be negative.");
        }

        if (!Enum.IsDefined(sourceCategory))
        {
            throw new ArgumentOutOfRangeException(nameof(sourceCategory), "Resource patch source category must be defined.");
        }

        var staging = DownloadStagingPolicy.Validate(stagingPath);
        if (!staging.Succeeded)
        {
            throw new ArgumentException("Resource patch handoff requires an approved user:// staging path.", nameof(stagingPath));
        }

        EndpointId = NetworkEndpointId.Require(endpointId);
        CandidateId = DownloadCandidateId.Require(candidateId);
        RemotePath = DownloadRemotePath.Require(remotePath);
        StagingPath = staging.NormalizedPath!;
        ExpectedHash = DownloadExpectedHashMetadata.Normalize(expectedHash, nameof(expectedHash));
        ExpectedSizeBytes = expectedSizeBytes;
        BytesDownloaded = bytesDownloaded;
        SourceCategory = sourceCategory;
        ManifestFormatVersionId = SanitizeVersionId(manifestFormatVersionId);
        ResourceManifestVersionId = SanitizeVersionId(resourceManifestVersionId);
        RuntimeResourceVersionId = SanitizeVersionId(runtimeResourceVersionId);
    }

    /// <summary>Gets the stable endpoint id.</summary>
    public string EndpointId { get; }

    /// <summary>Gets the stable download candidate id.</summary>
    public string CandidateId { get; }

    /// <summary>Gets the endpoint-local remote path, never a raw public storage URL.</summary>
    public string RemotePath { get; }

    /// <summary>Gets the approved user:// staging path.</summary>
    public string StagingPath { get; }

    /// <summary>Gets the expected content hash metadata.</summary>
    public string? ExpectedHash { get; }

    /// <summary>Gets the expected content size metadata.</summary>
    public long? ExpectedSizeBytes { get; }

    /// <summary>Gets the byte count reported by the download boundary.</summary>
    public long BytesDownloaded { get; }

    /// <summary>Gets the sanitized source category.</summary>
    public NetworkResourcePatchSourceCategory SourceCategory { get; }

    /// <summary>Gets the candidate manifest format id when supplied.</summary>
    public string? ManifestFormatVersionId { get; }

    /// <summary>Gets the candidate resource manifest version id when supplied.</summary>
    public string? ResourceManifestVersionId { get; }

    /// <summary>Gets the current runtime resource version id when supplied.</summary>
    public string? RuntimeResourceVersionId { get; }

    /// <summary>Gets whether this metadata still requires GF-RESOURCE validation.</summary>
    public bool StagedOnly => true;

    /// <summary>Gets whether this candidate activates a patch catalog by itself.</summary>
    public bool ActivatesResourcePatch => false;

    private static string? SanitizeVersionId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Contains('/', StringComparison.Ordinal) ||
            trimmed.Contains('\\', StringComparison.Ordinal) ||
            VersionBuildInfoSanitizer.LooksLikeSecretValue(trimmed) ||
            VersionBuildInfoSanitizer.LooksLikeUnsafeLocalPath(trimmed))
        {
            return VersionBuildInfoSanitizer.Redacted;
        }

        return trimmed;
    }
}
