namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by a build-info source adapter.
/// </summary>
public sealed record VersionBuildInfoSourceReadResult
{
    /// <summary>Creates a source read result.</summary>
    public VersionBuildInfoSourceReadResult(
        VersionBuildInfoSourceReadStatus status,
        string sourcePath,
        string? json,
        string? errorCode,
        string? message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Build-info source read status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        if (status == VersionBuildInfoSourceReadStatus.Succeeded && string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Successful build-info source reads require JSON text.", nameof(json));
        }

        if (status != VersionBuildInfoSourceReadStatus.Succeeded && string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed build-info source reads require a stable error code.", nameof(errorCode));
        }

        Status = status;
        SourcePath = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(sourcePath);
        Json = json;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode)
            ? null
            : VersionBuildInfoSanitizer.SanitizeDiagnosticCode(errorCode, "gf.version.build_info.source_failed");
        Message = string.IsNullOrWhiteSpace(message) ? null : VersionBuildInfoSanitizer.SanitizeDiagnosticValue(message);
    }

    /// <summary>Gets the source read status.</summary>
    public VersionBuildInfoSourceReadStatus Status { get; }

    /// <summary>Gets the sanitized logical source path.</summary>
    public string SourcePath { get; }

    /// <summary>Gets JSON text when the read succeeds.</summary>
    public string? Json { get; }

    /// <summary>Gets a stable source error code when the read fails.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a sanitized source message when available.</summary>
    public string? Message { get; }

    /// <summary>Creates a successful source read result.</summary>
    public static VersionBuildInfoSourceReadResult Success(string sourcePath, string json)
    {
        return new VersionBuildInfoSourceReadResult(
            VersionBuildInfoSourceReadStatus.Succeeded,
            sourcePath,
            json,
            errorCode: null,
            message: null);
    }

    /// <summary>Creates a missing source read result.</summary>
    public static VersionBuildInfoSourceReadResult Missing(string sourcePath)
    {
        return new VersionBuildInfoSourceReadResult(
            VersionBuildInfoSourceReadStatus.MissingFile,
            sourcePath,
            json: null,
            "gf.version.build_info.missing_file",
            "Build metadata source was not found.");
    }

    /// <summary>Creates a failed source read result.</summary>
    public static VersionBuildInfoSourceReadResult Failed(string sourcePath, string errorCode, string message)
    {
        return new VersionBuildInfoSourceReadResult(
            VersionBuildInfoSourceReadStatus.Failed,
            sourcePath,
            json: null,
            errorCode,
            message);
    }
}
