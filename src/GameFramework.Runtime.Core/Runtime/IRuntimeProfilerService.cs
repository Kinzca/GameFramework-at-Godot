namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Records lightweight runtime frame and memory counters for the GF-DEBUG profiler section.
/// </summary>
public interface IRuntimeProfilerService : IFrameworkService
{
    /// <summary>Records one runtime frame delta from the engine process callback.</summary>
    void RecordFrame(TimeSpan delta);

    /// <summary>Captures a plain-value profiler snapshot for diagnostics and runtime debug panels.</summary>
    RuntimeProfilerSnapshot GetSnapshot(DateTimeOffset? capturedAtUtc = null);
}
