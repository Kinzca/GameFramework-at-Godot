namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Redacted staging path category exposed in download diagnostics.
/// </summary>
public enum DownloadStagingPathCategory
{
    /// <summary>The path was not accepted by the staging policy.</summary>
    Invalid,

    /// <summary>The path is under the approved user download staging root.</summary>
    UserGameFrameworkDownloads
}
