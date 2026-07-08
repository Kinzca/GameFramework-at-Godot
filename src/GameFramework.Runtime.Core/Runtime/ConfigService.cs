using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Default GF-CONFIG service that exposes generated Luban tables through `IConfigService`.
/// </summary>
public sealed class ConfigService : IConfigService
{
    private readonly GeneratedConfigTablesLoader _loader;
    private readonly Dictionary<Type, object> _tablesByType = [];
    private readonly Dictionary<(string TableKey, string RowKey), object> _rowsByKey = [];
    private ConfigSnapshotInfo _snapshotInfo = ConfigSnapshotInfo.Empty;
    private ConfigValidationReport _lastReport = ConfigValidationReport.Success();
    private cfg.Tables? _tables;

    /// <summary>Creates a config service backed by the generated tables loader.</summary>
    public ConfigService(GeneratedConfigTablesLoader loader)
    {
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
    }

    /// <summary>Gets recent diagnostics from the most recent load attempt.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> LastDiagnostics { get; private set; } = Array.Empty<FrameworkDiagnosticRecord>();

    /// <inheritdoc />
    public string ServiceName => "GF-CONFIG";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => Array.Empty<Type>();

    /// <inheritdoc />
    public bool IsLoaded => _tablesByType.Count > 0;

    /// <inheritdoc />
    public ConfigSnapshotInfo SnapshotInfo => _snapshotInfo;

    /// <summary>Loads generated tables and replaces the current active snapshot only on success.</summary>
    public Task<ConfigLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        var result = _loader.Load(cancellationToken);
        LastDiagnostics = result.Diagnostics;
        _lastReport = result.Report;

        if (!result.Succeeded)
        {
            ClearLoadedState();
            return Task.FromResult(ConfigLoadResult.Failure(result.Report));
        }

        ApplySnapshot(result);
        return Task.FromResult(ConfigLoadResult.Success(result.SnapshotInfo!, result.Report));
    }

    /// <inheritdoc />
    public async Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var load = await LoadAsync(cancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in LastDiagnostics)
        {
            Emit(context.Diagnostics, diagnostic);
        }

        if (!load.Succeeded && LastDiagnostics.Any(diagnostic => diagnostic.BlocksBoot))
        {
            var firstBlocking = LastDiagnostics.First(diagnostic => diagnostic.BlocksBoot);
            throw new InvalidOperationException(
                $"Required generated config load failed: {firstBlocking.Code}.");
        }
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ClearLoadedState();
        LastDiagnostics = Array.Empty<FrameworkDiagnosticRecord>();
        _lastReport = ConfigValidationReport.Success();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public TTable GetTable<TTable>()
        where TTable : class
    {
        EnsureLoaded();
        if (TryGetTable<TTable>(out var table))
        {
            return table;
        }

        throw new KeyNotFoundException("Generated config table is not loaded: " + typeof(TTable).FullName);
    }

    /// <inheritdoc />
    public bool TryGetTable<TTable>([MaybeNullWhen(false)] out TTable table)
        where TTable : class
    {
        if (!IsLoaded || !_tablesByType.TryGetValue(typeof(TTable), out var value) || value is not TTable typedTable)
        {
            table = null;
            return false;
        }

        table = typedTable;
        return true;
    }

    /// <inheritdoc />
    public TRow GetRow<TRow>(string tableKey, string rowKey)
        where TRow : class
    {
        EnsureLoaded();
        if (TryGetRow<TRow>(tableKey, rowKey, out var row))
        {
            return row;
        }

        throw new KeyNotFoundException("Generated config row is not loaded: " + tableKey + "/" + rowKey);
    }

    /// <inheritdoc />
    public bool TryGetRow<TRow>(string tableKey, string rowKey, [MaybeNullWhen(false)] out TRow row)
        where TRow : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tableKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(rowKey);

        if (!IsLoaded || !_rowsByKey.TryGetValue((tableKey, rowKey), out var value) || value is not TRow typedRow)
        {
            row = null;
            return false;
        }

        row = typedRow;
        return true;
    }

    /// <inheritdoc />
    public Task<ConfigReloadResult> ReloadAsync(CancellationToken cancellationToken)
    {
        var previousTables = _tables;
        var previousSnapshot = _snapshotInfo;
        var previousReport = _lastReport;
        var previousTableMap = new Dictionary<Type, object>(_tablesByType);
        var previousRowMap = new Dictionary<(string TableKey, string RowKey), object>(_rowsByKey);

        var result = _loader.Load(cancellationToken);
        LastDiagnostics = result.Diagnostics;
        _lastReport = result.Report;

        if (!result.Succeeded)
        {
            _tables = previousTables;
            _snapshotInfo = previousSnapshot;
            _lastReport = previousReport;
            ReplaceDictionary(_tablesByType, previousTableMap);
            ReplaceDictionary(_rowsByKey, previousRowMap);
            return Task.FromResult(ConfigReloadResult.Failure(result.Report));
        }

        ApplySnapshot(result);
        return Task.FromResult(ConfigReloadResult.Success(result.SnapshotInfo!, result.Report));
    }

    /// <inheritdoc />
    public ConfigValidationReport Validate()
    {
        return _lastReport;
    }

    private void ApplySnapshot(ConfigGeneratedTablesLoadResult result)
    {
        _tables = result.Tables;
        _snapshotInfo = result.SnapshotInfo!;
        _tablesByType.Clear();
        _rowsByKey.Clear();

        if (_tables is not null)
        {
            RegisterTable(_tables, "cfg.Tables", _tables);
        }

        foreach (var (tableKey, table) in result.LoadedTables)
        {
            RegisterTable(table, tableKey, table);
        }
    }

    private void RegisterTable(object table, string tableKey, object typedTable)
    {
        _tablesByType[typedTable.GetType()] = typedTable;
        RegisterRows(tableKey, table);
    }

    private void RegisterRows(string tableKey, object table)
    {
        if (table.GetType().GetProperty("DataList")?.GetValue(table) is IEnumerable rows)
        {
            foreach (var row in rows)
            {
                RegisterRow(tableKey, row);
            }

            return;
        }

        var oneModeRow = table.GetType().GetProperty("Data")?.GetValue(table);
        if (oneModeRow is not null)
        {
            RegisterRow(tableKey, oneModeRow);
        }
    }

    private void RegisterRow(string tableKey, object row)
    {
        if (TryGetStableRowKey(row, out var rowKey))
        {
            _rowsByKey[(tableKey, rowKey)] = row;
        }
    }

    private static bool TryGetStableRowKey(object row, [MaybeNullWhen(false)] out string rowKey)
    {
        foreach (var memberName in new[] { "ConfigId", "Id", "Key" })
        {
            var property = row.GetType().GetProperty(memberName);
            if (property?.GetValue(row) is { } propertyValue)
            {
                rowKey = Convert.ToString(propertyValue, CultureInfo.InvariantCulture);
                return !string.IsNullOrWhiteSpace(rowKey);
            }

            var field = row.GetType().GetField(memberName);
            if (field?.GetValue(row) is { } fieldValue)
            {
                rowKey = Convert.ToString(fieldValue, CultureInfo.InvariantCulture);
                return !string.IsNullOrWhiteSpace(rowKey);
            }
        }

        rowKey = null;
        return false;
    }

    private void ClearLoadedState()
    {
        _tables = null;
        _snapshotInfo = ConfigSnapshotInfo.Empty;
        _tablesByType.Clear();
        _rowsByKey.Clear();
    }

    private void EnsureLoaded()
    {
        if (!IsLoaded)
        {
            throw new InvalidOperationException("Generated config snapshot is not loaded.");
        }
    }

    private static void Emit(IFrameworkDiagnostics diagnostics, FrameworkDiagnosticRecord record)
    {
        switch (diagnostics)
        {
            case IDiagnosticsService service:
                service.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                diagnostics.Error(record.Code, record.Message);
                break;
        }
    }

    private static void ReplaceDictionary<TKey, TValue>(
        Dictionary<TKey, TValue> target,
        Dictionary<TKey, TValue> source)
        where TKey : notnull
    {
        target.Clear();
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }
    }
}
