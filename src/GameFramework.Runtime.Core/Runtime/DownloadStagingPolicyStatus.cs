namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable result status for download staging path validation.
/// </summary>
public enum DownloadStagingPolicyStatus
{
    /// <summary>The candidate staging path is approved.</summary>
    Valid,

    /// <summary>The candidate staging path was empty.</summary>
    Empty,

    /// <summary>The candidate used an unsupported URI scheme such as res:// or file://.</summary>
    UnsupportedScheme,

    /// <summary>The candidate did not stay under the approved user download root.</summary>
    OutsideApprovedRoot,

    /// <summary>The candidate was a machine-local absolute path.</summary>
    AbsolutePath,

    /// <summary>The candidate attempted to escape through path traversal.</summary>
    PathTraversal,

    /// <summary>The candidate targeted source-tree or local project folders.</summary>
    SourceTreePath
}
