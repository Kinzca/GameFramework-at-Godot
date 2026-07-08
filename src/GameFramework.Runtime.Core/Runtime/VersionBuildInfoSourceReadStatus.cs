namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Status returned by a build-info source adapter.
/// </summary>
public enum VersionBuildInfoSourceReadStatus
{
    /// <summary>The source returned JSON text.</summary>
    Succeeded,

    /// <summary>The source path did not resolve to metadata.</summary>
    MissingFile,

    /// <summary>The source failed while reading metadata.</summary>
    Failed
}
