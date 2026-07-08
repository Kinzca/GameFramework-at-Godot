namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation result for a download staging path candidate.
/// </summary>
public sealed record DownloadStagingPolicyResult
{
    /// <summary>Creates a staging policy validation result.</summary>
    public DownloadStagingPolicyResult(
        DownloadStagingPolicyStatus status,
        string originalPath,
        string? normalizedPath,
        DownloadStagingPathCategory category,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Download staging policy status must be defined.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentOutOfRangeException(nameof(category), "Download staging path category must be defined.");
        }

        if (status == DownloadStagingPolicyStatus.Valid && string.IsNullOrWhiteSpace(normalizedPath))
        {
            throw new ArgumentException("Valid staging path results require a normalized path.", nameof(normalizedPath));
        }

        if (status != DownloadStagingPolicyStatus.Valid && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Invalid staging path results require a stable error code.", nameof(errorCode));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        OriginalPath = string.IsNullOrWhiteSpace(originalPath) ? string.Empty : originalPath.Trim();
        NormalizedPath = string.IsNullOrWhiteSpace(normalizedPath) ? null : normalizedPath.Trim();
        Category = category;
        ErrorCode = status == DownloadStagingPolicyStatus.Valid ? null : errorCode!.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets whether the staging path is approved.</summary>
    public bool Succeeded => Status == DownloadStagingPolicyStatus.Valid;

    /// <summary>Gets the staging validation status.</summary>
    public DownloadStagingPolicyStatus Status { get; }

    /// <summary>Gets the sanitized original path candidate.</summary>
    public string OriginalPath { get; }

    /// <summary>Gets the normalized staging path when approved.</summary>
    public string? NormalizedPath { get; }

    /// <summary>Gets the diagnostic category for the staging path.</summary>
    public DownloadStagingPathCategory Category { get; }

    /// <summary>Gets the stable diagnostic code when validation fails.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable validation message.</summary>
    public string Message { get; }
}
