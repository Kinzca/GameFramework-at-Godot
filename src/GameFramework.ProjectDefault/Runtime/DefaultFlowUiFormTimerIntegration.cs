using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default bridge that protects UIForm navigation with the Core GF-TIMER scheduler.
/// </summary>
public sealed class DefaultFlowUiFormTimerIntegration
{
    /// <summary>Stable owner token for Guide back-button delay protection.</summary>
    public const string GuideBackOwnerId = "projectdefault.uiform.guide_back";

    /// <summary>Stable diagnostic label used for the Guide back-button timer.</summary>
    public const string GuideBackTimerLabel = "default-flow-uiform-guide-back";

    /// <summary>Default delay used by the generated Guide back-button callback.</summary>
    public static readonly TimeSpan DefaultGuideBackDelay = TimeSpan.FromMilliseconds(120);

    private readonly ITimerService _timerService;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly Action<string> _probeSink;
    private TimerHandle? _pendingGuideBackHandle;
    private IEventSubscription? _guideCloseCleanupSubscription;
    private int _scheduledCount;
    private int _dispatchedCount;
    private int _cancelledCount;

    /// <summary>Creates the Project Default timer integration.</summary>
    public DefaultFlowUiFormTimerIntegration(
        ITimerService timerService,
        IFrameworkDiagnostics? diagnostics = null,
        Action<string>? probeSink = null)
    {
        _timerService = timerService ?? throw new ArgumentNullException(nameof(timerService));
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _probeSink = probeSink ?? Console.WriteLine;
    }

    /// <summary>Gets the last Guide back navigation result produced by a timer callback.</summary>
    public FairyGuiTemplateUiFormNavigationResult? LastGuideBackNavigationResult { get; private set; }

    /// <summary>Gets the latest plain integration snapshot.</summary>
    public DefaultFlowUiFormTimerIntegrationSnapshot Snapshot => new(
        GuideBackOwnerId,
        _pendingGuideBackHandle,
        _timerService.ActiveTimers.Count(timer => timer.OwnerId == GuideBackOwnerId),
        _guideCloseCleanupSubscription is { IsDisposed: false },
        _scheduledCount,
        _dispatchedCount,
        _cancelledCount,
        LastGuideBackNavigationResult?.Status.ToString(),
        LastGuideBackNavigationResult?.ErrorCode);

    /// <summary>Subscribes to Guide UIForm close events so pending Guide back timers cannot outlive their UI owner.</summary>
    public void ObserveGuideUiClosed(IEventBus eventBus)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        DisposeLifecycleSubscriptions();
        _guideCloseCleanupSubscription = eventBus.Subscribe<UiClosedEvent>(
            this,
            OnUiClosed,
            new EventSubscriptionOptions(diagnosticName: "default-flow-uiform-guide-back-cleanup"));
    }

    /// <summary>Schedules Guide back navigation through GF-TIMER.</summary>
    public TimerScheduleResult ScheduleGuideBackNavigation(
        TimeSpan delay,
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>> navigateGuideToHomeAsync,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(navigateGuideToHomeAsync);
        cancellationToken.ThrowIfCancellationRequested();

        if (_timerService.ActiveTimers.Any(timer => timer.OwnerId == GuideBackOwnerId))
        {
            _ = CancelGuideBackNavigation("guide-back-reschedule");
        }

        var schedule = _timerService.ScheduleOnce(
            delay,
            async (_, token) =>
            {
                _pendingGuideBackHandle = null;
                _dispatchedCount++;
                FairyGuiTemplateUiFormNavigationResult navigationResult;
                try
                {
                    navigationResult = await navigateGuideToHomeAsync(token).ConfigureAwait(false);
                    LastGuideBackNavigationResult = navigationResult;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    EmitDiagnostic(
                        FrameworkDiagnosticSeverity.Error,
                        "gf.default_flow.uiform.timer.guide_back_exception",
                        "UIForm timer callback failed",
                        "Guide back-button timer callback threw before completing UIForm navigation.",
                        new Dictionary<string, string>
                        {
                            ["exception_type"] = ex.GetType().FullName ?? ex.GetType().Name,
                            ["owner_id"] = GuideBackOwnerId,
                            ["timer_label"] = GuideBackTimerLabel
                        });
                    throw;
                }

                EmitDiagnostic(
                    navigationResult.Succeeded ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Warning,
                    navigationResult.Succeeded
                        ? "gf.default_flow.uiform.timer.guide_back_dispatched"
                        : "gf.default_flow.uiform.timer.guide_back_navigation_failed",
                    navigationResult.Succeeded
                        ? "UIForm timer dispatched Guide back navigation"
                        : "UIForm timer dispatched Guide back navigation with failure",
                    navigationResult.Message,
                    new Dictionary<string, string>
                    {
                        ["navigation_status"] = navigationResult.Status.ToString(),
                        ["owner_id"] = GuideBackOwnerId,
                        ["source_ui_key"] = navigationResult.SourceUiKey,
                        ["target_ui_key"] = navigationResult.TargetUiKey,
                        ["timer_label"] = GuideBackTimerLabel
                    });
                _probeSink(
                    "GF_TIMER_UIFORM:" +
                    "event=guide_back_dispatched;" +
                    $"status={navigationResult.Status};" +
                    $"owner={GuideBackOwnerId};" +
                    $"target={navigationResult.TargetUiKey}");
            },
            new TimerScheduleOptions(
                GuideBackOwnerId,
                FrameworkClock.RealtimeUnscaled,
                TimerPausePolicy.RunDuringGameplayPause,
                GuideBackTimerLabel));

        if (schedule.Succeeded)
        {
            _scheduledCount++;
            _pendingGuideBackHandle = schedule.Handle;
            EmitDiagnostic(
                FrameworkDiagnosticSeverity.Info,
                "gf.default_flow.uiform.timer.guide_back_scheduled",
                "UIForm Guide back navigation scheduled through GF-TIMER",
                "Project Default scheduled Guide back-button navigation through ITimerService.",
                new Dictionary<string, string>
                {
                    ["clock"] = schedule.Clock.ToString(),
                    ["delay_ms"] = schedule.Delay.TotalMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["handle"] = schedule.Handle.Id.ToString("N"),
                    ["owner_id"] = schedule.OwnerId,
                    ["pause_policy"] = schedule.PausePolicy.ToString(),
                    ["timer_label"] = GuideBackTimerLabel
                });
            _probeSink(
                "GF_TIMER_UIFORM:" +
                "event=guide_back_scheduled;" +
                $"owner={schedule.OwnerId};" +
                $"clock={schedule.Clock};" +
                $"delay_ms={schedule.Delay.TotalMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            return schedule;
        }

        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.default_flow.uiform.timer.guide_back_schedule_failed",
            "UIForm Guide back navigation timer was not scheduled",
            schedule.Message,
            new Dictionary<string, string>
            {
                ["error_code"] = schedule.ErrorCode ?? "none",
                ["owner_id"] = schedule.OwnerId,
                ["schedule_status"] = schedule.Status.ToString(),
                ["timer_label"] = GuideBackTimerLabel
            });
        return schedule;
    }

    /// <summary>Creates a generated UIForm callback that schedules Guide back navigation through GF-TIMER.</summary>
    public Task<FairyGuiTemplateUiFormNavigationResult> ScheduleGuideBackNavigationAsCallbackAsync(
        Func<CancellationToken, Task<FairyGuiTemplateUiFormNavigationResult>> navigateGuideToHomeAsync,
        TimeSpan delay,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(navigateGuideToHomeAsync);
        var schedule = ScheduleGuideBackNavigation(delay, navigateGuideToHomeAsync, cancellationToken);
        if (!schedule.Succeeded)
        {
            return Task.FromResult(new FairyGuiTemplateUiFormNavigationResult(
                FairyGuiTemplateUiFormNavigationStatus.OpenFailed,
                FrameworkGuideBinding.UiKey,
                FrameworkHomeBinding.UiKey,
                schedule.ErrorCode ?? "gf.default_flow.uiform.timer.guide_back_schedule_failed",
                schedule.Message));
        }

        return Task.FromResult(new FairyGuiTemplateUiFormNavigationResult(
            FairyGuiTemplateUiFormNavigationStatus.Completed,
            FrameworkGuideBinding.UiKey,
            FrameworkHomeBinding.UiKey,
            errorCode: null,
            "FairyGUI Guide back navigation was scheduled through GF-TIMER."));
    }

    /// <summary>Cancels pending Guide back-button timers owned by Project Default UIForm navigation.</summary>
    public TimerCommandResult CancelGuideBackNavigation(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        var activeBefore = _timerService.ActiveTimers.Count(timer => timer.OwnerId == GuideBackOwnerId);
        var result = _timerService.CancelOwner(GuideBackOwnerId);
        if (result.Succeeded)
        {
            if (activeBefore > 0)
            {
                _cancelledCount += activeBefore;
                _pendingGuideBackHandle = null;
            }

            EmitDiagnostic(
                activeBefore > 0 ? FrameworkDiagnosticSeverity.Info : FrameworkDiagnosticSeverity.Trace,
                "gf.default_flow.uiform.timer.guide_back_cancelled",
                "UIForm Guide back timer owner cleanup completed",
                "Project Default cancelled pending Guide back-button timers for the UIForm owner scope.",
                new Dictionary<string, string>
                {
                    ["cancelled_count"] = activeBefore.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["owner_id"] = GuideBackOwnerId,
                    ["reason"] = reason.Trim()
                });
        }

        return result;
    }

    /// <summary>Disposes lifecycle event subscriptions owned by this timer integration.</summary>
    public int DisposeLifecycleSubscriptions()
    {
        if (_guideCloseCleanupSubscription is null || _guideCloseCleanupSubscription.IsDisposed)
        {
            _guideCloseCleanupSubscription = null;
            return 0;
        }

        _guideCloseCleanupSubscription.Dispose();
        _guideCloseCleanupSubscription = null;
        return 1;
    }

    private void OnUiClosed(UiClosedEvent evt)
    {
        if (!string.Equals(evt.UiKey, FrameworkGuideBinding.UiKey, StringComparison.Ordinal))
        {
            return;
        }

        if (_timerService.ActiveTimers.Any(timer => timer.OwnerId == GuideBackOwnerId))
        {
            _ = CancelGuideBackNavigation("guide-uiform-closed");
        }
    }

    private void EmitDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        IReadOnlyDictionary<string, string> context)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Verify GF-TIMER UIForm integration",
                    "Check the Default Flow UIForm timer evidence and confirm Guide back-button scheduling uses ITimerService owner cleanup.",
                    command: null,
                    documentPath: "ccgs-data/production/qa/evidence/gf-timer-default-flow-uiform.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-015", "TR-systems-index-021", "TR-game-concept-004", "TR-game-concept-008"]);
    }
}

/// <summary>
/// Plain snapshot for Project Default UIForm timer integration state.
/// </summary>
public sealed record DefaultFlowUiFormTimerIntegrationSnapshot(
    string OwnerId,
    TimerHandle? PendingGuideBackHandle,
    int ActiveGuideBackTimerCount,
    bool ObservesGuideCloseCleanup,
    int ScheduledCount,
    int DispatchedCount,
    int CancelledCount,
    string? LastNavigationStatus,
    string? LastNavigationErrorCode);
