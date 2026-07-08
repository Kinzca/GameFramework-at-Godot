namespace GameFrameworkAtGodot.Core;

/// <summary>
/// In-memory bootstrap diagnostics buffer used before the full diagnostics service is available.
/// </summary>
public sealed class BufferedFrameworkDiagnostics : IFrameworkDiagnostics
{
    /// <summary>Default maximum number of bootstrap diagnostics retained in memory.</summary>
    public const int DefaultCapacity = 1024;

    private readonly object _sync = new();
    private readonly List<FrameworkDiagnosticRecord> _records = [];
    private readonly int _capacity;
    private readonly Func<DateTimeOffset> _timestampProvider;

    /// <summary>Creates a diagnostics buffer with the default bounded capacity.</summary>
    public BufferedFrameworkDiagnostics()
        : this(DefaultCapacity)
    {
    }

    /// <summary>Creates a diagnostics buffer with an explicit bounded capacity.</summary>
    public BufferedFrameworkDiagnostics(int capacity)
        : this(capacity, () => DateTimeOffset.UtcNow)
    {
    }

    /// <summary>Creates a diagnostics buffer with explicit bounded capacity and timestamp source.</summary>
    public BufferedFrameworkDiagnostics(int capacity, Func<DateTimeOffset> timestampProvider)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Diagnostics buffer capacity must be positive.");
        }

        _capacity = capacity;
        _timestampProvider = timestampProvider ?? throw new ArgumentNullException(nameof(timestampProvider));
    }

    /// <summary>Gets a stable snapshot of diagnostics recorded so far.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Records
    {
        get
        {
            lock (_sync)
            {
                return _records.ToArray();
            }
        }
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

    /// <summary>Records a fully structured diagnostic.</summary>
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
}
