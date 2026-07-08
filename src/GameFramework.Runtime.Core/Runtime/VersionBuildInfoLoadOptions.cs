namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Options controlling GF-VERSION build metadata loading.
/// </summary>
public sealed record VersionBuildInfoLoadOptions
{
    /// <summary>Creates build-info load options.</summary>
    public VersionBuildInfoLoadOptions(string sourcePath = VersionBuildInfoSchema.DefaultResourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        SourcePath = sourcePath.Trim();
    }

    /// <summary>Gets the logical metadata source path used for diagnostics.</summary>
    public string SourcePath { get; }

    /// <summary>Gets default options for the ADR-0019 generated metadata path.</summary>
    public static VersionBuildInfoLoadOptions Default { get; } = new();
}
