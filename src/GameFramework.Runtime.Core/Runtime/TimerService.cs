namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# timer scheduler that executes framework timers from explicit tick inputs.
/// </summary>
public sealed class TimerService : ITimerService
{
    /// <summary>Default maximum callbacks dispatched by one scheduler tick.</summary>
    public const int DefaultMaxTimerCallbacksPerTick = 128;

    /// <summary>Maximum accepted framework gameplay time scale.</summary>
    public const double MaxGameplayTimeScale = 8d;

    private readonly List<ScheduledTimer> _timers = [];
    private readonly Dictionary<TimerHandle, ScheduledTimer> _timersByHandle = new();
    private readonly HashSet<string> _pausedOwnerIds = new(StringComparer.Ordinal);
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private long _nextSequence;
    private long _nextTickSequence;
    private long _activeTickSequence;
    private int _callbackFailureCount;
    private bool _tickInProgress;
    private bool _isShutdown;
    private bool _gameplayPaused;
    private double _gameplayTimeScale = 1d;

    /// <summary>Creates a timer scheduler.</summary>
    public TimerService(int maxTimerCallbacksPerTick = DefaultMaxTimerCallbacksPerTick)
    {
        if (maxTimerCallbacksPerTick <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxTimerCallbacksPerTick), "Timer callback budget must be positive.");
        }

        MaxTimerCallbacksPerTick = maxTimerCallbacksPerTick;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-TIMER";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus)];

    /// <inheritdoc />
    public TimerFallbackStatus FallbackStatus => TimerFallbackStatus.ConcreteScheduler;

    /// <inheritdoc />
    public FrameworkTimeState TimeState => new(
        _gameplayPaused,
        _gameplayTimeScale,
        _pausedOwnerIds.ToArray(),
        TimerFallbackStatus.ConcreteScheduler);

    /// <inheritdoc />
    public IReadOnlyList<TimerInfo> ActiveTimers => _timers.Select(ToInfo).ToArray();

    /// <inheritdoc />
    public TimerHealthSnapshot HealthSnapshot => new(
        _timers.Count,
        _pausedOwnerIds.Count,
        PausedScopeCount(),
        _gameplayPaused,
        _gameplayTimeScale,
        CountOverdueForHealthSnapshot(),
        _callbackFailureCount,
        TimerFallbackStatus.ConcreteScheduler);

    /// <summary>Gets the global callback budget for one scheduler tick.</summary>
    public int MaxTimerCallbacksPerTick { get; }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus) ? eventBus : null;
        _callbackFailureCount = 0;
        _isShutdown = false;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_timers.Count > 0)
        {
            EmitActiveTimersCancelledOnShutdown(_timers.Count);
        }

        _timers.Clear();
        _timersByHandle.Clear();
        _pausedOwnerIds.Clear();
        _nextTickSequence = 0;
        _activeTickSequence = 0;
        _tickInProgress = false;
        _isShutdown = true;
        _gameplayPaused = false;
        _gameplayTimeScale = 1d;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public TimerScheduleResult ScheduleOnce(TimeSpan delay, TimerCallback callback, TimerScheduleOptions? options = null)
    {
        var effectiveOptions = options ?? new TimerScheduleOptions();
        if (callback is null)
        {
            var invalidCallback = TimerScheduleResult.InvalidCallback(delay, TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(invalidCallback, "Timer schedule rejected");
            return invalidCallback;
        }

        if (delay < TimeSpan.Zero)
        {
            var invalidInterval = TimerScheduleResult.InvalidInterval(delay, TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(invalidInterval, "Timer schedule rejected");
            return invalidInterval;
        }

        if (_isShutdown)
        {
            var shutdown = TimerScheduleResult.SchedulerShutdown(delay, TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(shutdown, "Timer schedule rejected after shutdown");
            return shutdown;
        }

        return Schedule(delay, TimeSpan.Zero, repeating: false, callback, effectiveOptions);
    }

    /// <inheritdoc />
    public TimerScheduleResult ScheduleRepeating(TimeSpan interval, TimerCallback callback, TimerScheduleOptions? options = null)
    {
        var effectiveOptions = options ?? new TimerScheduleOptions();
        if (callback is null)
        {
            var invalidCallback = TimerScheduleResult.InvalidCallback(interval, interval, repeating: true, effectiveOptions);
            EmitScheduleDiagnostic(invalidCallback, "Timer schedule rejected");
            return invalidCallback;
        }

        if (interval <= TimeSpan.Zero)
        {
            var invalidInterval = TimerScheduleResult.InvalidInterval(interval, interval, repeating: true, effectiveOptions);
            EmitScheduleDiagnostic(invalidInterval, "Timer schedule rejected");
            return invalidInterval;
        }

        if (_isShutdown)
        {
            var shutdown = TimerScheduleResult.SchedulerShutdown(interval, interval, repeating: true, effectiveOptions);
            EmitScheduleDiagnostic(shutdown, "Timer schedule rejected after shutdown");
            return shutdown;
        }

        return Schedule(interval, interval, repeating: true, callback, effectiveOptions);
    }

    /// <inheritdoc />
    public TimerScheduleResult ScheduleNextFrame(TimerCallback callback, TimerScheduleOptions? options = null)
    {
        var effectiveOptions = options ?? new TimerScheduleOptions();
        if (callback is null)
        {
            var invalidCallback = TimerScheduleResult.InvalidCallback(TimeSpan.Zero, TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(invalidCallback, "Timer schedule rejected");
            return invalidCallback;
        }

        if (_isShutdown)
        {
            var shutdown = TimerScheduleResult.SchedulerShutdown(TimeSpan.Zero, TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(shutdown, "Timer next-frame schedule rejected after shutdown");
            return shutdown;
        }

        var earliestTickSequence = _tickInProgress ? _activeTickSequence + 1 : _nextTickSequence + 1;
        return Schedule(TimeSpan.Zero, TimeSpan.Zero, repeating: false, callback, effectiveOptions, earliestTickSequence);
    }

    /// <inheritdoc />
    public TimerCommandResult Cancel(TimerHandle handle)
    {
        if (!handle.IsValid || !_timersByHandle.TryGetValue(handle, out var timer))
        {
            var invalid = TimerCommandResult.InvalidHandle(handle);
            EmitCommandDiagnostic(invalid, "Timer command rejected");
            return invalid;
        }

        RemoveTimer(timer, TimerLifecycleState.Cancelled);
        return Applied(handle, ownerId: null, gameplayTimeScale: null, "Timer cancelled.");
    }

    /// <inheritdoc />
    public TimerCommandResult CancelOwner(string ownerId)
    {
        if (!TimerScheduleOptions.TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            var invalid = TimerCommandResult.InvalidOwner(ownerId);
            EmitCommandDiagnostic(invalid, "Timer owner command rejected");
            return invalid;
        }

        var matchingTimers = _timers.Where(timer => timer.OwnerId == normalizedOwnerId).ToArray();
        foreach (var timer in matchingTimers)
        {
            RemoveTimer(timer, TimerLifecycleState.Cancelled);
        }

        if (matchingTimers.Length > 0)
        {
            Publish(new TimerOwnerCancelledEvent(normalizedOwnerId, matchingTimers.Length, "gf.timer.owner.cancelled"));
        }

        return Applied(handle: null, normalizedOwnerId, gameplayTimeScale: null, "Owner timers cancelled.");
    }

    /// <inheritdoc />
    public TimerCommandResult SetGameplayPaused(bool paused, string? reason = null)
    {
        _gameplayPaused = paused;
        Publish(new TimerGameplayPauseChangedEvent(paused, SanitizeOptionalReason(reason), "gf.timer.gameplay_pause.changed"));
        return Applied(handle: null, ownerId: null, gameplayTimeScale: null, "Gameplay pause state applied.");
    }

    /// <inheritdoc />
    public TimerCommandResult SetOwnerPaused(string ownerId, bool paused)
    {
        if (!TimerScheduleOptions.TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            var invalid = TimerCommandResult.InvalidOwner(ownerId);
            EmitCommandDiagnostic(invalid, "Timer owner command rejected");
            return invalid;
        }

        if (paused)
        {
            _pausedOwnerIds.Add(normalizedOwnerId);
        }
        else
        {
            _pausedOwnerIds.Remove(normalizedOwnerId);
        }

        Publish(new TimerOwnerPauseChangedEvent(normalizedOwnerId, paused, "gf.timer.owner_pause.changed"));
        return Applied(handle: null, normalizedOwnerId, gameplayTimeScale: null, "Owner pause state applied.");
    }

    /// <inheritdoc />
    public TimerCommandResult SetGameplayTimeScale(double timeScale, string? reason = null)
    {
        if (double.IsNaN(timeScale) || double.IsInfinity(timeScale) || timeScale < 0d || timeScale > MaxGameplayTimeScale)
        {
            var invalid = TimerCommandResult.InvalidTimeScale(timeScale);
            EmitCommandDiagnostic(invalid, "Timer time scale rejected");
            return invalid;
        }

        var previousScale = _gameplayTimeScale;
        _gameplayTimeScale = timeScale;
        Publish(new TimerGameplayTimeScaleChangedEvent(
            previousScale,
            timeScale,
            SanitizeOptionalReason(reason),
            "gf.timer.time_scale.changed"));
        return Applied(handle: null, ownerId: null, timeScale, "Gameplay time scale applied.");
    }

    /// <inheritdoc />
    public bool TryGetInfo(TimerHandle handle, out TimerInfo info)
    {
        if (handle.IsValid && _timersByHandle.TryGetValue(handle, out var timer))
        {
            info = ToInfo(timer);
            return true;
        }

        info = default!;
        return false;
    }

    /// <summary>Advances one framework clock and dispatches due timers.</summary>
    public async ValueTask<TimerTickResult> TickAsync(
        FrameworkClock clock,
        TimeSpan delta,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(clock))
        {
            throw new ArgumentOutOfRangeException(nameof(clock), "Framework clock must be defined.");
        }

        if (delta < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(delta), "Tick delta cannot be negative.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (_isShutdown)
        {
            return new TimerTickResult(
                clock,
                delta,
                TimeSpan.Zero,
                dispatchCount: 0,
                activeTimerCount: 0,
                overdueTimerCount: 0,
                callbackBudgetExhausted: false);
        }

        var tickSequence = ++_nextTickSequence;
        var effectiveDelta = EffectiveDelta(clock, delta);
        foreach (var timer in _timers.Where(timer => timer.Clock == clock && !IsPaused(timer)).ToArray())
        {
            timer.Elapsed += effectiveDelta;
        }

        var dispatchCount = 0;
        var perTimerDispatchCount = new Dictionary<TimerHandle, int>();
        var budgetExhausted = false;
        _tickInProgress = true;
        _activeTickSequence = tickSequence;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (dispatchCount >= MaxTimerCallbacksPerTick)
                {
                    budgetExhausted = HasDueTimer(clock, tickSequence);
                    break;
                }

                var timer = NextDueTimer(clock, tickSequence, perTimerDispatchCount);
                if (timer is null)
                {
                    break;
                }

                var timerDispatchIndex = perTimerDispatchCount.TryGetValue(timer.Handle, out var count) ? count : 0;
                perTimerDispatchCount[timer.Handle] = timerDispatchIndex + 1;
                var isCatchUpDispatch = timerDispatchIndex > 0 ||
                    (timer.Repeating && timer.Elapsed - timer.NextDueElapsed >= timer.Interval);

                var context = new TimerCallbackContext(
                    timer.Handle,
                    timer.OwnerId,
                    timer.Clock,
                    timer.Delay,
                    timer.Elapsed,
                    effectiveDelta,
                    isCatchUpDispatch,
                    dispatchCount);

                var callbackFailed = false;
                try
                {
                    await timer.Callback(context, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    callbackFailed = true;
                    _callbackFailureCount++;
                    EmitCallbackFailureDiagnostic(timer, context, ex);
                    Publish(new TimerCallbackFailedEvent(
                        timer.Handle,
                        timer.OwnerId,
                        timer.Clock,
                        "gf.timer.callback.failed",
                        SanitizeExceptionType(ex),
                        SanitizeMessage(ex.Message),
                        dispatchCount));
                }

                dispatchCount++;

                if (!_timersByHandle.TryGetValue(timer.Handle, out timer))
                {
                    continue;
                }

                if (!timer.Repeating)
                {
                    RemoveTimer(timer, callbackFailed ? TimerLifecycleState.Failed : TimerLifecycleState.Completed);
                    continue;
                }

                timer.NextDueElapsed += timer.Interval;
            }
        }
        finally
        {
            _activeTickSequence = 0;
            _tickInProgress = false;
        }

        var overdueCount = CountOverdue(clock, tickSequence);
        if (overdueCount > 0)
        {
            EmitOverdueDiagnostic(clock, overdueCount, budgetExhausted);
        }

        return new TimerTickResult(
            clock,
            delta,
            effectiveDelta,
            dispatchCount,
            _timers.Count,
            overdueCount,
            budgetExhausted);
    }

    private TimerScheduleResult Schedule(
        TimeSpan delay,
        TimeSpan interval,
        bool repeating,
        TimerCallback callback,
        TimerScheduleOptions options,
        long earliestTickSequence = 0)
    {
        var handle = TimerHandle.New();
        var timer = new ScheduledTimer(
            handle,
            options.OwnerId,
            options.Clock,
            options.PausePolicy,
            options.Label,
            options.Priority,
            options.MaxCatchUpDispatchesPerTick,
            delay,
            interval,
            repeating,
            callback,
            _nextSequence++,
            earliestTickSequence);
        _timers.Add(timer);
        _timersByHandle.Add(handle, timer);
        return TimerScheduleResult.Scheduled(handle, delay, interval, repeating, options);
    }

    private ScheduledTimer? NextDueTimer(
        FrameworkClock clock,
        long tickSequence,
        IReadOnlyDictionary<TimerHandle, int> perTimerDispatchCount)
    {
        return _timers
            .Where(timer =>
                timer.Clock == clock &&
                IsDue(timer, tickSequence) &&
                (!perTimerDispatchCount.TryGetValue(timer.Handle, out var count) || count < timer.MaxCatchUpDispatchesPerTick))
            .OrderBy(timer => timer.NextDueElapsed)
            .ThenBy(timer => timer.Priority)
            .ThenBy(timer => timer.Sequence)
            .FirstOrDefault();
    }

    private bool HasDueTimer(FrameworkClock clock, long tickSequence)
    {
        return _timers.Any(timer => timer.Clock == clock && IsDue(timer, tickSequence));
    }

    private int CountOverdue(FrameworkClock clock, long tickSequence)
    {
        return _timers.Count(timer => timer.Clock == clock && IsDue(timer, tickSequence));
    }

    private int CountOverdueForHealthSnapshot()
    {
        var tickSequence = _tickInProgress ? _activeTickSequence : _nextTickSequence;
        return _timers.Count(timer => IsDue(timer, tickSequence));
    }

    private int PausedScopeCount()
    {
        return _pausedOwnerIds.Count + (_gameplayPaused ? 1 : 0);
    }

    private bool IsDue(ScheduledTimer timer, long tickSequence)
    {
        return timer.EarliestTickSequence <= tickSequence && !IsPaused(timer) && timer.Elapsed >= timer.NextDueElapsed;
    }

    private bool IsPaused(ScheduledTimer timer)
    {
        var ownerPaused = _pausedOwnerIds.Contains(timer.OwnerId) &&
                          timer.PausePolicy != TimerPausePolicy.RunUntilOwnerDisposed;
        var gameplayPaused = _gameplayPaused &&
                             timer.PausePolicy == TimerPausePolicy.PauseWithGameplay;
        return ownerPaused || gameplayPaused;
    }

    private TimeSpan EffectiveDelta(FrameworkClock clock, TimeSpan delta)
    {
        return clock == FrameworkClock.RealtimeUnscaled
            ? delta
            : TimeSpan.FromTicks((long)Math.Round(delta.Ticks * _gameplayTimeScale, MidpointRounding.AwayFromZero));
    }

    private TimerInfo ToInfo(ScheduledTimer timer)
    {
        var remaining = timer.NextDueElapsed > timer.Elapsed ? timer.NextDueElapsed - timer.Elapsed : TimeSpan.Zero;
        return new TimerInfo(
            timer.Handle,
            timer.OwnerId,
            timer.Clock,
            timer.PausePolicy,
            timer.Delay,
            timer.Interval,
            remaining,
            timer.Repeating,
            IsPaused(timer) ? TimerLifecycleState.Paused : timer.State,
            timer.Label);
    }

    private void RemoveTimer(ScheduledTimer timer, TimerLifecycleState terminalState)
    {
        timer.State = terminalState;
        _timersByHandle.Remove(timer.Handle);
        _timers.Remove(timer);
    }

    private void Publish<TEvent>(TEvent evt)
        where TEvent : notnull
    {
        _eventBus?.Publish(evt);
    }

    private static TimerCommandResult Applied(TimerHandle? handle, string? ownerId, double? gameplayTimeScale, string message)
    {
        return new TimerCommandResult(
            TimerCommandStatus.Applied,
            handle,
            ownerId,
            gameplayTimeScale,
            errorCode: null,
            message);
    }

    private void EmitCallbackFailureDiagnostic(ScheduledTimer timer, TimerCallbackContext context, Exception ex)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Error,
            "gf.timer.callback.failed",
            "Timer callback failed",
            "A timer callback threw an exception; scheduler isolated the failure and continued dispatching eligible timers.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["clock"] = timer.Clock.ToString(),
                ["dispatch_index"] = context.DispatchIndex.ToString(),
                ["exception_type"] = SanitizeExceptionType(ex),
                ["handle"] = timer.Handle.Id.ToString("N"),
                ["label"] = timer.Label ?? "",
                ["message"] = SanitizeMessage(ex.Message),
                ["owner_id"] = timer.OwnerId,
                ["repeating"] = timer.Repeating.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect timer owner callback",
                    "Inspect the owner callback identified by owner_id and label; keep timer callback failures isolated from unrelated scheduler work.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0005", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-015", "TR-systems-index-005", "TR-systems-index-017"]);
    }

    private void EmitOverdueDiagnostic(FrameworkClock clock, int overdueCount, bool callbackBudgetExhausted)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.timer.overdue.detected",
            "Timer scheduler has overdue work",
            "One or more timers remain due after a tick because catch-up or callback budget boundaries prevented unlimited dispatch.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["callback_budget_exhausted"] = callbackBudgetExhausted.ToString(),
                ["clock"] = clock.ToString(),
                ["overdue_count"] = overdueCount.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Review timer budget",
                    "Inspect timer catch-up limits, callback budget, and owner lifecycle to decide whether overdue work is expected.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-015", "TR-systems-index-017"]);
    }

    private void EmitActiveTimersCancelledOnShutdown(int activeTimerCount)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            "gf.timer.shutdown.cancelled_active",
            "Timer scheduler cancelled active timers during shutdown",
            "Framework shutdown cancelled active timers to prevent callbacks from running after the scheduler stopped.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["active_timer_count"] = activeTimerCount.ToString(),
                ["service"] = ServiceName
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect owner lifecycle",
                    "Cancel timers through CancelOwner when a procedure, UI form, or gameplay owner exits before framework shutdown.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0004", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-015", "TR-systems-index-004", "TR-systems-index-017"]);
    }

    private void EmitScheduleDiagnostic(TimerScheduleResult result, string title)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.timer.unknown",
            title,
            result.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["clock"] = result.Clock.ToString(),
                ["owner_id"] = result.OwnerId,
                ["repeating"] = result.Repeating.ToString(),
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Review timer schedule request",
                    "Verify the timer delay, interval, owner, callback, and scheduling policy before retrying.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-015"]);
    }

    private void EmitCommandDiagnostic(TimerCommandResult result, string title)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            result.ErrorCode ?? "gf.timer.unknown",
            title,
            result.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["owner_id"] = result.OwnerId ?? "",
                ["rejected_owner_id"] = result.RejectedOwnerId ?? "",
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Review timer command",
                    "Verify the timer handle, owner id, or gameplay time scale before retrying.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0003"],
            relatedTraceabilityIds: ["TR-systems-index-015"]);
    }

    private static string? SanitizeOptionalReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        return SanitizeMessage(reason);
    }

    private static string SanitizeExceptionType(Exception ex)
    {
        return ex.GetType().FullName ?? ex.GetType().Name;
    }

    private static string SanitizeMessage(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return string.Empty;
        }

        var trimmed = message.Trim();
        var sanitized = new string(trimmed.Select(character => char.IsControl(character) ? '?' : character).ToArray());
        return sanitized.Length <= 256 ? sanitized : sanitized[..256] + "...";
    }

    private sealed class ScheduledTimer
    {
        public ScheduledTimer(
            TimerHandle handle,
            string ownerId,
            FrameworkClock clock,
            TimerPausePolicy pausePolicy,
            string? label,
            int priority,
            int maxCatchUpDispatchesPerTick,
            TimeSpan delay,
            TimeSpan interval,
            bool repeating,
            TimerCallback callback,
            long sequence,
            long earliestTickSequence)
        {
            Handle = handle;
            OwnerId = ownerId;
            Clock = clock;
            PausePolicy = pausePolicy;
            Label = label;
            Priority = priority;
            MaxCatchUpDispatchesPerTick = maxCatchUpDispatchesPerTick;
            Delay = delay;
            Interval = interval;
            Repeating = repeating;
            Callback = callback;
            Sequence = sequence;
            EarliestTickSequence = earliestTickSequence;
            NextDueElapsed = delay;
        }

        public TimerHandle Handle { get; }

        public string OwnerId { get; }

        public FrameworkClock Clock { get; }

        public TimerPausePolicy PausePolicy { get; }

        public string? Label { get; }

        public int Priority { get; }

        public int MaxCatchUpDispatchesPerTick { get; }

        public TimeSpan Delay { get; }

        public TimeSpan Interval { get; }

        public bool Repeating { get; }

        public TimerCallback Callback { get; }

        public long Sequence { get; }

        public long EarliestTickSequence { get; }

        public TimeSpan Elapsed { get; set; }

        public TimeSpan NextDueElapsed { get; set; }

        public TimerLifecycleState State { get; set; } = TimerLifecycleState.Scheduled;
    }
}
