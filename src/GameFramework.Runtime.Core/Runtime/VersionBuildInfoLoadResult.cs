namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result produced when GF-VERSION loads build metadata.
/// </summary>
public sealed record VersionBuildInfoLoadResult
{
    /// <summary>Creates a build-info load result.</summary>
    public VersionBuildInfoLoadResult(
        VersionBuildInfoLoadStatus status,
        string sourcePath,
        FrameworkVersionInfo? versionInfo,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics,
        bool isPlaceholder,
        bool releaseAuthoritative,
        int? schemaVersion)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Build-info load status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        if (status == VersionBuildInfoLoadStatus.Succeeded && versionInfo is null)
        {
            throw new ArgumentException("Successful build-info load results require version info.", nameof(versionInfo));
        }

        if (status != VersionBuildInfoLoadStatus.Succeeded && versionInfo is not null)
        {
            throw new ArgumentException("Failed build-info load results cannot include version info.", nameof(versionInfo));
        }

        Status = status;
        SourcePath = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(sourcePath);
        VersionInfo = versionInfo;
        Diagnostics = diagnostics is null || diagnostics.Count == 0
            ? Array.Empty<FrameworkDiagnosticRecord>()
            : Array.AsReadOnly(diagnostics.ToArray());
        IsPlaceholder = isPlaceholder;
        ReleaseAuthoritative = releaseAuthoritative;
        SchemaVersion = schemaVersion;
    }

    /// <summary>Gets whether metadata was loaded successfully.</summary>
    public bool Succeeded => Status == VersionBuildInfoLoadStatus.Succeeded;

    /// <summary>Gets the load status.</summary>
    public VersionBuildInfoLoadStatus Status { get; }

    /// <summary>Gets the logical metadata source path.</summary>
    public string SourcePath { get; }

    /// <summary>Gets the loaded version info when loading succeeds.</summary>
    public FrameworkVersionInfo? VersionInfo { get; }

    /// <summary>Gets diagnostics emitted during loading.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }

    /// <summary>Gets whether the metadata declares itself as local/editor placeholder data.</summary>
    public bool IsPlaceholder { get; }

    /// <summary>Gets whether the metadata declares itself as authoritative for release validation.</summary>
    public bool ReleaseAuthoritative { get; }

    /// <summary>Gets the parsed schema version when available.</summary>
    public int? SchemaVersion { get; }

    /// <summary>Creates a successful load result.</summary>
    public static VersionBuildInfoLoadResult Success(
        string sourcePath,
        FrameworkVersionInfo versionInfo,
        bool isPlaceholder,
        bool releaseAuthoritative,
        int schemaVersion)
    {
        return new VersionBuildInfoLoadResult(
            VersionBuildInfoLoadStatus.Succeeded,
            sourcePath,
            versionInfo,
            diagnostics: null,
            isPlaceholder,
            releaseAuthoritative,
            schemaVersion);
    }

    /// <summary>Creates a failed load result.</summary>
    public static VersionBuildInfoLoadResult Failure(
        VersionBuildInfoLoadStatus status,
        string sourcePath,
        FrameworkDiagnosticRecord diagnostic,
        int? schemaVersion = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        if (status == VersionBuildInfoLoadStatus.Succeeded)
        {
            throw new ArgumentException("Failure results cannot use Succeeded status.", nameof(status));
        }

        return new VersionBuildInfoLoadResult(
            status,
            sourcePath,
            versionInfo: null,
            [diagnostic],
            isPlaceholder: false,
            releaseAuthoritative: false,
            schemaVersion);
    }
}
