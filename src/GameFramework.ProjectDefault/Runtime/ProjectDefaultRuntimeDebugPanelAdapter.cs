using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default local-development adapter for opening, refreshing, and closing the runtime debug panel.
/// </summary>
public sealed class ProjectDefaultRuntimeDebugPanelAdapter
{
    private readonly object _sync = new();
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly ProjectDefaultRuntimeDebugPanelReportSource _reportSource;
    private readonly IProjectDefaultRuntimeDebugPanelHost _host;
    private readonly IVersionService _versionService;
    private readonly ProjectDefaultRuntimeDebugPanelOptions _options;
    private readonly Func<Guid> _panelIdFactory;
    private Guid? _openPanelId;
    private RuntimeDebugPanelReport? _lastReport;

    /// <summary>Creates a Project Default runtime debug panel adapter.</summary>
    public ProjectDefaultRuntimeDebugPanelAdapter(
        ProjectDefaultRuntimeDebugPanelReportSource reportSource,
        IProjectDefaultRuntimeDebugPanelHost host,
        IVersionService versionService,
        ProjectDefaultRuntimeDebugPanelOptions? options = null,
        Func<Guid>? panelIdFactory = null)
    {
        _reportSource = reportSource ?? throw new ArgumentNullException(nameof(reportSource));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _versionService = versionService ?? throw new ArgumentNullException(nameof(versionService));
        _options = options ?? new ProjectDefaultRuntimeDebugPanelOptions();
        _panelIdFactory = panelIdFactory ?? Guid.NewGuid;
    }

    /// <summary>Creates the production adapter from Core authorities after framework boot.</summary>
    public static ProjectDefaultRuntimeDebugPanelAdapter FromContext(
        IFrameworkContext context,
        IProjectDefaultRuntimeDebugPanelHost host,
        ProjectDefaultRuntimeDebugPanelOptions? options = null,
        Func<FrameworkRuntimeProbeSnapshot?>? runtimeProbeSnapshotFactory = null,
        Func<Guid>? panelIdFactory = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(host);
        if (!context.Services.TryGet<IVersionService>(out var versionService))
        {
            throw new InvalidOperationException(
                "Project Default runtime debug panel requires the authoritative GF-VERSION service after Core boot.");
        }

        return new ProjectDefaultRuntimeDebugPanelAdapter(
            ProjectDefaultRuntimeDebugPanelReportSource.FromContext(context, runtimeProbeSnapshotFactory),
            host,
            versionService,
            options,
            panelIdFactory);
    }

    /// <summary>Gets whether the adapter currently owns an open panel.</summary>
    public bool IsOpen
    {
        get
        {
            lock (_sync)
            {
                return _openPanelId.HasValue;
            }
        }
    }

    /// <summary>Gets the last report successfully rendered by this adapter.</summary>
    public RuntimeDebugPanelReport? LastReport
    {
        get
        {
            lock (_sync)
            {
                return _lastReport;
            }
        }
    }

    /// <summary>Opens the runtime debug panel and renders a fresh report.</summary>
    public async Task<ProjectDefaultRuntimeDebugPanelResult> OpenAsync(CancellationToken cancellationToken)
    {
        Guid? failurePanelId = null;
        RuntimeDebugPanelReport? failureReport = null;
        return await RunExclusiveAsync(async () =>
        {
            if (!_options.Enabled)
            {
                return new ProjectDefaultRuntimeDebugPanelResult(
                    ProjectDefaultRuntimeDebugPanelOperationStatus.Disabled,
                    panelId: null,
                    report: null,
                    "gf.debug.panel.disabled",
                    "Project Default runtime debug panel is disabled by local-development options.");
            }

            lock (_sync)
            {
                if (_openPanelId.HasValue)
                {
                    return new ProjectDefaultRuntimeDebugPanelResult(
                        ProjectDefaultRuntimeDebugPanelOperationStatus.AlreadyOpen,
                        _openPanelId.Value,
                        _lastReport,
                        message: "Project Default runtime debug panel is already open.");
                }
            }

            var panelId = _panelIdFactory();
            var report = _reportSource.Capture();
            var gate = RuntimeDebugPanelReleaseGatePolicy.Apply(
                report,
                new RuntimeDebugPanelReleaseGateOptions(
                    _versionService.Current.BuildMode,
                    _options.AllowReleaseDebugPanel,
                    report.Source));
            if (!gate.CanOpenPanel)
            {
                lock (_sync)
                {
                    _lastReport = gate.Report;
                }

                return new ProjectDefaultRuntimeDebugPanelResult(
                    ProjectDefaultRuntimeDebugPanelOperationStatus.Disabled,
                    panelId: null,
                    gate.Report,
                    "gf.debug.panel.release_disabled",
                    gate.Message);
            }

            failurePanelId = panelId;
            failureReport = gate.Report;
            var hostResult = await _host.OpenAsync(panelId, _options.PanelTitle, gate.Report, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                return Failed(hostResult, panelId, gate.Report);
            }

            lock (_sync)
            {
                _openPanelId = panelId;
                _lastReport = gate.Report;
            }

            return new ProjectDefaultRuntimeDebugPanelResult(
                ProjectDefaultRuntimeDebugPanelOperationStatus.Opened,
                panelId,
                gate.Report,
                message: "Project Default runtime debug panel opened.");
        }, () => HostExceptionFailed(failurePanelId, failureReport, "opening"), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Refreshes the open runtime debug panel with a new report.</summary>
    public async Task<ProjectDefaultRuntimeDebugPanelResult> RefreshAsync(CancellationToken cancellationToken)
    {
        Guid? failurePanelId = null;
        RuntimeDebugPanelReport? failureReport = null;
        return await RunExclusiveAsync(async () =>
        {
            Guid panelId;
            lock (_sync)
            {
                if (!_openPanelId.HasValue)
                {
                    return new ProjectDefaultRuntimeDebugPanelResult(
                        ProjectDefaultRuntimeDebugPanelOperationStatus.NotOpen,
                        panelId: null,
                        report: null,
                        "gf.debug.panel.not_open",
                        "Project Default runtime debug panel is not open.");
                }

                panelId = _openPanelId.Value;
            }

            var report = _reportSource.Capture();
            var gate = RuntimeDebugPanelReleaseGatePolicy.Apply(
                report,
                new RuntimeDebugPanelReleaseGateOptions(
                    _versionService.Current.BuildMode,
                    _options.AllowReleaseDebugPanel,
                    report.Source));
            failurePanelId = panelId;
            failureReport = gate.Report;
            var hostResult = await _host.RefreshAsync(panelId, gate.Report, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                return Failed(hostResult, panelId, gate.Report);
            }

            lock (_sync)
            {
                _lastReport = gate.Report;
            }

            return new ProjectDefaultRuntimeDebugPanelResult(
                ProjectDefaultRuntimeDebugPanelOperationStatus.Refreshed,
                panelId,
                gate.Report,
                message: "Project Default runtime debug panel refreshed.");
        }, () => HostExceptionFailed(failurePanelId, failureReport, "refreshing"), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Closes the open runtime debug panel.</summary>
    public async Task<ProjectDefaultRuntimeDebugPanelResult> CloseAsync(CancellationToken cancellationToken)
    {
        Guid? failurePanelId = null;
        RuntimeDebugPanelReport? failureReport = null;
        return await RunExclusiveAsync(async () =>
        {
            Guid panelId;
            RuntimeDebugPanelReport? report;
            lock (_sync)
            {
                if (!_openPanelId.HasValue)
                {
                    return new ProjectDefaultRuntimeDebugPanelResult(
                        ProjectDefaultRuntimeDebugPanelOperationStatus.NotOpen,
                        panelId: null,
                        report: null,
                        "gf.debug.panel.not_open",
                        "Project Default runtime debug panel is not open.");
                }

                panelId = _openPanelId.Value;
                report = _lastReport;
            }

            failurePanelId = panelId;
            failureReport = report;
            var hostResult = await _host.CloseAsync(panelId, cancellationToken).ConfigureAwait(false);
            if (!hostResult.Succeeded)
            {
                return Failed(hostResult, panelId, report);
            }

            lock (_sync)
            {
                _openPanelId = null;
                _lastReport = null;
            }

            return new ProjectDefaultRuntimeDebugPanelResult(
                ProjectDefaultRuntimeDebugPanelOperationStatus.Closed,
                panelId,
                report,
                message: "Project Default runtime debug panel closed.");
        }, () => HostExceptionFailed(failurePanelId, failureReport, "closing"), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Shuts down the adapter-owned host surfaces without touching Core runtime services.</summary>
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _host.ShutdownAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Optional debug UI shutdown is best-effort and must not break runtime teardown.
        }
        finally
        {
            lock (_sync)
            {
                _openPanelId = null;
                _lastReport = null;
            }

            _operationGate.Release();
        }
    }

    private async Task<ProjectDefaultRuntimeDebugPanelResult> RunExclusiveAsync(
        Func<Task<ProjectDefaultRuntimeDebugPanelResult>> operation,
        Func<ProjectDefaultRuntimeDebugPanelResult> hostExceptionResult,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return hostExceptionResult();
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private static ProjectDefaultRuntimeDebugPanelResult Failed(
        ProjectDefaultRuntimeDebugPanelHostResult hostResult,
        Guid panelId,
        RuntimeDebugPanelReport? report)
    {
        return new ProjectDefaultRuntimeDebugPanelResult(
            ProjectDefaultRuntimeDebugPanelOperationStatus.Failed,
            panelId,
            report,
            string.IsNullOrWhiteSpace(hostResult.ErrorCode) ? "gf.debug.panel.host_failed" : hostResult.ErrorCode,
            string.IsNullOrWhiteSpace(hostResult.Message)
                ? "Project Default runtime debug panel host operation failed."
                : hostResult.Message);
    }

    private static ProjectDefaultRuntimeDebugPanelResult HostExceptionFailed(
        Guid? panelId,
        RuntimeDebugPanelReport? report,
        string operation)
    {
        return new ProjectDefaultRuntimeDebugPanelResult(
            ProjectDefaultRuntimeDebugPanelOperationStatus.Failed,
            panelId,
            report,
            "gf.debug.panel.host_exception",
            "Project Default runtime debug panel host threw while " + operation + ".");
    }
}
