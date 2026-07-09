namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain profiler counters captured from the managed runtime.
/// </summary>
public sealed record RuntimeProfilerSnapshot(
    bool Ready,
    long FrameCount,
    double CurrentFps,
    double AverageFps,
    double LastFrameMilliseconds,
    double MinimumFrameMilliseconds,
    double MaximumFrameMilliseconds,
    long ManagedMemoryBytes,
    long WorkingSetBytes,
    int Gen0Collections,
    int Gen1Collections,
    int Gen2Collections,
    int ThreadCount,
    DateTimeOffset CapturedAtUtc);
