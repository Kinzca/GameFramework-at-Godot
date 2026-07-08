namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned download boundary for replaceable offline-safe download adapters.
/// </summary>
public interface IDownloadService : IFrameworkService
{
    /// <summary>Gets whether the resolved service is the Core fallback.</summary>
    DownloadFallbackStatus FallbackStatus { get; }

    /// <summary>Stages a remote candidate through the active download adapter boundary.</summary>
    Task<DownloadResult> DownloadAsync(
        DownloadRequest request,
        IProgress<DownloadProgressSnapshot>? progress,
        CancellationToken cancellationToken);
}
