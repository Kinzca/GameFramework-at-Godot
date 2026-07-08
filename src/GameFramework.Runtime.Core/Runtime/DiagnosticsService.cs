namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Default pure C# implementation of the Core diagnostics and health report service.
/// </summary>
public sealed class DiagnosticsService : IDiagnosticsService
{
    /// <summary>Default maximum number of recent diagnostics retained in memory.</summary>
    public const int DefaultCapacity = 1024;

    private readonly object _sync = new();
    private readonly List<FrameworkDiagnosticRecord> _records = [];
    private readonly List<IDiagnosticReporter> _reporters = [];
    private readonly HashSet<string> _reporterIds = new(StringComparer.Ordinal);
    private readonly int _capacity;
    private readonly Func<DateTimeOffset> _timestampProvider;
    private readonly IFrameworkDiagnostics? _bootstrapDiagnostics;
    private bool _bootstrapImported;
    private bool _isInitialized;

    /// <summary>Creates the diagnostics service with default capacity and UTC timestamps.</summary>
    public DiagnosticsService()
        : this(DefaultCapacity)
    {
    }

    /// <summary>Creates the diagnostics service with explicit capacity.</summary>
    public DiagnosticsService(int capacity)
        : this(capacity, () => DateTimeOffset.UtcNow, bootstrapDiagnostics: null)
    {
    }

    /// <summary>Creates the diagnostics service with deterministic capacity, clock, and bootstrap source.</summary>
    public DiagnosticsService(
        int capacity,
        Func<DateTimeOffset> timestampProvider,
        IFrameworkDiagnostics? bootstrapDiagnostics = null)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Diagnostics service capacity must be positive.");
        }

        _capacity = capacity;
        _timestampProvider = timestampProvider ?? throw new ArgumentNullException(nameof(timestampProvider));
        _bootstrapDiagnostics = bootstrapDiagnostics;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-LOG";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        ImportBootstrapDiagnostics(context.Diagnostics);

        lock (_sync)
        {
            _isInitialized = true;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            _isInitialized = false;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Info(string code, string message)
    {
        Add(FrameworkDiagnosticSeverity.Info, code, message);
    }

    /// <inheritdoc />
    public void Warn(string code, string message)
    {
        Add(FrameworkDiagnosticSeverity.Warning, code, message);
    }

    /// <inheritdoc />
    public void Error(string code, string message)
    {
        Add(FrameworkDiagnosticSeverity.Error, code, message);
    }

    /// <inheritdoc />
    public void Emit(FrameworkDiagnosticRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        lock (_sync)
        {
            while (_records.Count >= _capacity)
            {
                _records.RemoveAt(0);
            }

            _records.Add(record);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<FrameworkDiagnosticRecord> Recent(FrameworkDiagnosticQuery? query = null)
    {
        var effectiveQuery = query ?? new FrameworkDiagnosticQuery();
        FrameworkDiagnosticRecord[] snapshot;

        lock (_sync)
        {
            snapshot = _records.ToArray();
        }

        IEnumerable<FrameworkDiagnosticRecord> filtered = snapshot;

        if (effectiveQuery.MinimumSeverity is { } minimumSeverity)
        {
            filtered = filtered.Where(record => record.Severity >= minimumSeverity);
        }

        if (effectiveQuery.BlockingOnly)
        {
            filtered = filtered.Where(record => record.BlocksBoot);
        }

        if (effectiveQuery.Limit is { } limit)
        {
            filtered = filtered.TakeLast(limit);
        }

        return Array.AsReadOnly(filtered.ToArray());
    }

    /// <inheritdoc />
    public void RegisterReporter(IDiagnosticReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(reporter);
        ArgumentException.ThrowIfNullOrWhiteSpace(reporter.ReporterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reporter.SystemId);

        lock (_sync)
        {
            if (!_reporterIds.Add(reporter.ReporterId))
            {
                throw new InvalidOperationException($"Diagnostic reporter is already registered: {reporter.ReporterId}");
            }

            _reporters.Add(reporter);
        }
    }

    /// <inheritdoc />
    public FrameworkHealthReport GetHealthReport(HealthReportOptions? options = null)
    {
        var capturedAtUtc = (options?.CapturedAtUtc ?? _timestampProvider()).ToUniversalTime();
        var recentRecords = Recent();
        var reporters = SnapshotReporters();
        var context = new HealthCheckContext(capturedAtUtc, recentRecords);
        var results = reporters.Select(reporter => CheckReporter(reporter, context, capturedAtUtc)).ToArray();
        var blockingDiagnostics = recentRecords
            .Concat(results.SelectMany(result => result.Diagnostics))
            .Where(record => record.BlocksBoot)
            .ToArray();
        var status = DetermineStatus(results, blockingDiagnostics, recentRecords, IsInitialized());

        return new FrameworkHealthReport(status, results, blockingDiagnostics, capturedAtUtc);
    }

    private void ImportBootstrapDiagnostics(IFrameworkDiagnostics? contextDiagnostics)
    {
        IFrameworkDiagnostics? source;

        lock (_sync)
        {
            if (_bootstrapImported)
            {
                return;
            }

            _bootstrapImported = true;
            source = _bootstrapDiagnostics ?? contextDiagnostics;
        }

        foreach (var record in ReadBootstrapRecords(source))
        {
            Emit(record);
        }
    }

    private IReadOnlyList<FrameworkDiagnosticRecord> ReadBootstrapRecords(IFrameworkDiagnostics? source)
    {
        if (source is null || ReferenceEquals(source, this))
        {
            return Array.Empty<FrameworkDiagnosticRecord>();
        }

        return source switch
        {
            BufferedFrameworkDiagnostics buffered => buffered.Records,
            IDiagnosticsService diagnosticsService => diagnosticsService.Recent(),
            _ => Array.Empty<FrameworkDiagnosticRecord>()
        };
    }

    private IDiagnosticReporter[] SnapshotReporters()
    {
        lock (_sync)
        {
            return _reporters.ToArray();
        }
    }

    private bool IsInitialized()
    {
        lock (_sync)
        {
            return _isInitialized;
        }
    }

    private void Add(FrameworkDiagnosticSeverity severity, string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentNullException.ThrowIfNull(message);

        Emit(new FrameworkDiagnosticRecord(
            severity,
            code,
            FrameworkDiagnosticRecord.InferSystemId(code),
            code,
            message,
            actions: null,
            context: null,
            relatedAdrIds: null,
            relatedTraceabilityIds: null,
            _timestampProvider(),
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer));
    }

    private static HealthCheckResult CheckReporter(
        IDiagnosticReporter reporter,
        HealthCheckContext context,
        DateTimeOffset capturedAtUtc)
    {
        try
        {
            return reporter.CheckHealth(context);
        }
        catch (Exception ex)
        {
            var diagnostic = new FrameworkDiagnosticRecord(
                FrameworkDiagnosticSeverity.Error,
                "gf.log.reporter_failed",
                "GF-LOG",
                "Diagnostic reporter failed",
                $"Diagnostic reporter {reporter.ReporterId} failed: {ex.GetType().Name}: {ex.Message}",
                actions: null,
                new Dictionary<string, string>
                {
                    ["reporter_id"] = reporter.ReporterId,
                    ["system_id"] = reporter.SystemId
                },
                ["ADR-0016"],
                ["TR-systems-index-017"],
                capturedAtUtc,
                blocksBoot: false,
                FrameworkDiagnosticAudience.Developer);

            return new HealthCheckResult(
                reporter.ReporterId,
                reporter.SystemId,
                HealthStatus.Failed,
                $"Diagnostic reporter failed: {ex.GetType().Name}.",
                [diagnostic]);
        }
    }

    private static HealthStatus DetermineStatus(
        IReadOnlyList<HealthCheckResult> results,
        IReadOnlyList<FrameworkDiagnosticRecord> blockingDiagnostics,
        IReadOnlyList<FrameworkDiagnosticRecord> recentRecords,
        bool isInitialized)
    {
        if (blockingDiagnostics.Count > 0 || results.Any(result => result.Status == HealthStatus.Failed))
        {
            return HealthStatus.Failed;
        }

        if (results.Any(result => result.Status == HealthStatus.Degraded) ||
            recentRecords.Any(record => record.Severity is FrameworkDiagnosticSeverity.Warning or FrameworkDiagnosticSeverity.Error or FrameworkDiagnosticSeverity.Critical))
        {
            return HealthStatus.Degraded;
        }

        if (!isInitialized || results.Any(result => result.Status == HealthStatus.Unknown))
        {
            return HealthStatus.Unknown;
        }

        return HealthStatus.Healthy;
    }
}
