using System.Diagnostics;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# profiler service used by GF-DEBUG without depending on Godot editor profiler APIs.
/// </summary>
public sealed class RuntimeProfilerService : IRuntimeProfilerService, IDiagnosticReporter
{
    private readonly object _sync = new();
    private bool _initialized;
    private bool _reporterRegistered;
    private long _frameCount;
    private double _lastFrameMilliseconds;
    private double _minimumFrameMilliseconds;
    private double _maximumFrameMilliseconds;
    private double _totalFrameMilliseconds;

    /// <inheritdoc />
    public string ServiceName => "GF-PROFILER";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public string ReporterId => "gf.profiler.health";

    /// <inheritdoc />
    public string SystemId => "GF-PROFILER";

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        RegisterReporter(context.Diagnostics);
        lock (_sync)
        {
            _initialized = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_sync)
        {
            _initialized = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void RecordFrame(TimeSpan delta)
    {
        var frameMilliseconds = delta.TotalMilliseconds;
        if (frameMilliseconds <= 0d || !double.IsFinite(frameMilliseconds))
        {
            return;
        }

        lock (_sync)
        {
            _frameCount++;
            _lastFrameMilliseconds = frameMilliseconds;
            _totalFrameMilliseconds += frameMilliseconds;
            _minimumFrameMilliseconds = _frameCount == 1
                ? frameMilliseconds
                : Math.Min(_minimumFrameMilliseconds, frameMilliseconds);
            _maximumFrameMilliseconds = Math.Max(_maximumFrameMilliseconds, frameMilliseconds);
        }
    }

    /// <inheritdoc />
    public RuntimeProfilerSnapshot GetSnapshot(DateTimeOffset? capturedAtUtc = null)
    {
        bool ready;
        long frameCount;
        double lastFrameMilliseconds;
        double minimumFrameMilliseconds;
        double maximumFrameMilliseconds;
        double totalFrameMilliseconds;

        lock (_sync)
        {
            ready = _initialized;
            frameCount = _frameCount;
            lastFrameMilliseconds = _lastFrameMilliseconds;
            minimumFrameMilliseconds = _minimumFrameMilliseconds;
            maximumFrameMilliseconds = _maximumFrameMilliseconds;
            totalFrameMilliseconds = _totalFrameMilliseconds;
        }

        return new RuntimeProfilerSnapshot(
            ready,
            frameCount,
            CalculateFps(lastFrameMilliseconds),
            CalculateAverageFps(frameCount, totalFrameMilliseconds),
            lastFrameMilliseconds,
            frameCount == 0 ? 0d : minimumFrameMilliseconds,
            frameCount == 0 ? 0d : maximumFrameMilliseconds,
            GC.GetTotalMemory(forceFullCollection: false),
            Math.Max(0L, Environment.WorkingSet),
            Math.Max(0, GC.CollectionCount(0)),
            Math.Max(0, GC.CollectionCount(1)),
            Math.Max(0, GC.CollectionCount(2)),
            CaptureThreadCount(),
            (capturedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime());
    }

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var snapshot = GetSnapshot(context.CapturedAtUtc);
        var status = snapshot.Ready ? HealthStatus.Healthy : HealthStatus.Unknown;
        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            $"Runtime profiler {(snapshot.Ready ? "ready" : "not initialized")}; {snapshot.FrameCount} frame(s) captured.",
            []);
    }

    private static double CalculateFps(double frameMilliseconds)
    {
        return frameMilliseconds <= 0d ? 0d : 1000d / frameMilliseconds;
    }

    private static double CalculateAverageFps(long frameCount, double totalFrameMilliseconds)
    {
        return frameCount <= 0 || totalFrameMilliseconds <= 0d
            ? 0d
            : frameCount * 1000d / totalFrameMilliseconds;
    }

    private static int CaptureThreadCount()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            return Math.Max(0, process.Threads.Count);
        }
        catch
        {
            return 0;
        }
    }

    private void RegisterReporter(IFrameworkDiagnostics diagnostics)
    {
        if (_reporterRegistered || diagnostics is not IDiagnosticsService diagnosticsService)
        {
            return;
        }

        diagnosticsService.RegisterReporter(this);
        _reporterRegistered = true;
    }
}
