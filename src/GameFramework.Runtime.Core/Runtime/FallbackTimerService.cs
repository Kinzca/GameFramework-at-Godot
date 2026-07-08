namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback timer service that preserves boot when no concrete scheduler is installed.
/// </summary>
public sealed class FallbackTimerService : ITimerService
{
    private static readonly IReadOnlyList<TimerInfo> EmptyTimers = Array.Empty<TimerInfo>();
    private readonly object _diagnosticSync = new();
    private readonly HashSet<string> _emittedDiagnosticKeys = new(StringComparer.Ordinal);
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();

    /// <inheritdoc />
    public string ServiceName => "GF-TIMER";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [];

    /// <inheritdoc />
    public TimerFallbackStatus FallbackStatus => TimerFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public FrameworkTimeState TimeState => FrameworkTimeState.Fallback();

    /// <inheritdoc />
    public IReadOnlyList<TimerInfo> ActiveTimers => EmptyTimers;

    /// <inheritdoc />
    public TimerHealthSnapshot HealthSnapshot => TimerHealthSnapshot.Fallback();

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        lock (_diagnosticSync)
        {
            _emittedDiagnosticKeys.Clear();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public TimerScheduleResult ScheduleOnce(TimeSpan delay, TimerCallback callback, TimerScheduleOptions? options = null)
    {
        var effectiveOptions = options ?? new TimerScheduleOptions();
        if (callback is null)
        {
            var invalidCallback = TimerScheduleResult.InvalidCallback(delay, interval: TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(invalidCallback, "Timer schedule rejected");
            return invalidCallback;
        }

        if (delay < TimeSpan.Zero)
        {
            var invalidInterval = TimerScheduleResult.InvalidInterval(delay, interval: TimeSpan.Zero, repeating: false, effectiveOptions);
            EmitScheduleDiagnostic(invalidInterval, "Timer schedule rejected");
            return invalidInterval;
        }

        var result = TimerScheduleResult.FallbackUnavailable(delay, interval: TimeSpan.Zero, repeating: false, effectiveOptions);
        EmitScheduleDiagnostic(result, "Timer schedule fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public TimerScheduleResult ScheduleRepeating(TimeSpan interval, TimerCallback callback, TimerScheduleOptions? options = null)
    {
        var effectiveOptions = options ?? new TimerScheduleOptions();
        if (callback is null)
        {
            var invalidCallback = TimerScheduleResult.InvalidCallback(delay: interval, interval, repeating: true, effectiveOptions);
            EmitScheduleDiagnostic(invalidCallback, "Timer schedule rejected");
            return invalidCallback;
        }

        if (interval <= TimeSpan.Zero)
        {
            var invalidInterval = TimerScheduleResult.InvalidInterval(delay: interval, interval, repeating: true, effectiveOptions);
            EmitScheduleDiagnostic(invalidInterval, "Timer schedule rejected");
            return invalidInterval;
        }

        var result = TimerScheduleResult.FallbackUnavailable(interval, interval, repeating: true, effectiveOptions);
        EmitScheduleDiagnostic(result, "Timer schedule fallback no-op");
        return result;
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

        var result = TimerScheduleResult.FallbackUnavailable(TimeSpan.Zero, TimeSpan.Zero, repeating: false, effectiveOptions);
        EmitScheduleDiagnostic(result, "Timer next-frame fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public TimerCommandResult Cancel(TimerHandle handle)
    {
        if (!handle.IsValid)
        {
            var invalid = TimerCommandResult.InvalidHandle(handle);
            EmitCommandDiagnostic(invalid, "Timer command rejected");
            return invalid;
        }

        var result = TimerCommandResult.FallbackUnavailable(handle, ownerId: null);
        EmitCommandDiagnostic(result, "Timer cancel fallback no-op");
        return result;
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

        var result = TimerCommandResult.FallbackUnavailable(handle: null, normalizedOwnerId);
        EmitCommandDiagnostic(result, "Timer owner cancel fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public TimerCommandResult SetGameplayPaused(bool paused, string? reason = null)
    {
        _ = paused;
        _ = reason;
        var result = TimerCommandResult.FallbackUnavailable(handle: null, ownerId: null);
        EmitCommandDiagnostic(result, "Timer gameplay pause fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public TimerCommandResult SetOwnerPaused(string ownerId, bool paused)
    {
        _ = paused;
        if (!TimerScheduleOptions.TryNormalizeOwner(ownerId, out var normalizedOwnerId))
        {
            var invalid = TimerCommandResult.InvalidOwner(ownerId);
            EmitCommandDiagnostic(invalid, "Timer owner command rejected");
            return invalid;
        }

        var result = TimerCommandResult.FallbackUnavailable(handle: null, normalizedOwnerId);
        EmitCommandDiagnostic(result, "Timer owner pause fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public TimerCommandResult SetGameplayTimeScale(double timeScale, string? reason = null)
    {
        _ = reason;
        if (double.IsNaN(timeScale) || double.IsInfinity(timeScale) || timeScale < 0d || timeScale > TimerService.MaxGameplayTimeScale)
        {
            var invalid = TimerCommandResult.InvalidTimeScale(timeScale);
            EmitCommandDiagnostic(invalid, "Timer time scale rejected");
            return invalid;
        }

        var result = TimerCommandResult.FallbackUnavailable(handle: null, ownerId: null, timeScale);
        EmitCommandDiagnostic(result, "Timer time scale fallback no-op");
        return result;
    }

    /// <inheritdoc />
    public bool TryGetInfo(TimerHandle handle, out TimerInfo info)
    {
        info = default!;
        if (!handle.IsValid)
        {
            EmitCommandDiagnostic(TimerCommandResult.InvalidHandle(handle), "Timer info query rejected");
            return false;
        }

        EmitCommandDiagnostic(TimerCommandResult.FallbackUnavailable(handle, ownerId: null), "Timer info query fallback no-op");
        return false;
    }

    /// <inheritdoc />
    public ValueTask<TimerTickResult> TickAsync(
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
        return ValueTask.FromResult(new TimerTickResult(
            clock,
            delta,
            TimeSpan.Zero,
            dispatchCount: 0,
            activeTimerCount: 0,
            overdueTimerCount: 0,
            callbackBudgetExhausted: false));
    }

    private void EmitScheduleDiagnostic(TimerScheduleResult result, string title)
    {
        Emit(
            result.ErrorCode ?? "gf.timer.unknown",
            title,
            result.Message,
            FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["clock"] = result.Clock.ToString(),
                ["owner_id"] = result.OwnerId,
                ["repeating"] = result.Repeating.ToString(),
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void EmitCommandDiagnostic(TimerCommandResult result, string title)
    {
        Emit(
            result.ErrorCode ?? "gf.timer.unknown",
            title,
            result.Message,
            FrameworkDiagnosticSeverity.Warning,
            new Dictionary<string, string>
            {
                ["owner_id"] = result.OwnerId ?? "",
                ["rejected_owner_id"] = result.RejectedOwnerId ?? "",
                ["service"] = ServiceName,
                ["status"] = result.Status.ToString()
            });
    }

    private void Emit(
        string code,
        string title,
        string message,
        FrameworkDiagnosticSeverity severity,
        IReadOnlyDictionary<string, string> context)
    {
        var dedupeKey = code + "|" + string.Join("|", context.OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
        lock (_diagnosticSync)
        {
            if (!_emittedDiagnosticKeys.Add(dedupeKey))
            {
                return;
            }
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            severity,
            code,
            title,
            message,
            blocksBoot: false,
            context: context,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Install or register timer scheduler",
                    "Register a concrete ITimerService scheduler before relying on delayed callbacks, repeating timers, pause, or time-scale commands.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0013-timer-scheduler-pause-time-scale-policy.md")
            ],
            relatedAdrIds: ["ADR-0013", "ADR-0003", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-015", "TR-systems-index-003", "TR-systems-index-017"]);
    }
}
