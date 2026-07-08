namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain health snapshot exposed by GF-VERSION after Core initialization.
/// </summary>
public sealed record VersionHealthSnapshot
{
    /// <summary>Creates a GF-VERSION health snapshot.</summary>
    public VersionHealthSnapshot(
        FrameworkVersionInfo current,
        VersionBuildInfoLoadStatus loadStatus,
        string sourcePath,
        bool isPlaceholder,
        bool releaseAuthoritative,
        int? schemaVersion,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics)
    {
        Current = current ?? throw new ArgumentNullException(nameof(current));
        if (!Enum.IsDefined(loadStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(loadStatus), "Version load status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);

        LoadStatus = loadStatus;
        SourcePath = VersionBuildInfoSanitizer.SanitizeDiagnosticValue(sourcePath);
        IsPlaceholder = isPlaceholder;
        ReleaseAuthoritative = releaseAuthoritative;
        SchemaVersion = schemaVersion;
        Diagnostics = diagnostics is null || diagnostics.Count == 0
            ? Array.Empty<FrameworkDiagnosticRecord>()
            : Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets the active runtime version identity.</summary>
    public FrameworkVersionInfo Current { get; }

    /// <summary>Gets the build-info metadata load status.</summary>
    public VersionBuildInfoLoadStatus LoadStatus { get; }

    /// <summary>Gets the sanitized logical metadata source path.</summary>
    public string SourcePath { get; }

    /// <summary>Gets whether the metadata is a local/editor placeholder artifact.</summary>
    public bool IsPlaceholder { get; }

    /// <summary>Gets whether the metadata can be used as authoritative release evidence.</summary>
    public bool ReleaseAuthoritative { get; }

    /// <summary>Gets the parsed schema version when available.</summary>
    public int? SchemaVersion { get; }

    /// <summary>Gets diagnostics that explain degraded metadata state.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }

    /// <summary>Gets whether GF-VERSION loaded the declared metadata successfully.</summary>
    public bool MetadataLoaded => LoadStatus == VersionBuildInfoLoadStatus.Succeeded;

    /// <summary>Gets whether GF-VERSION is usable for Core boot.</summary>
    public bool ReadyForCoreBoot => Current is not null;
}
