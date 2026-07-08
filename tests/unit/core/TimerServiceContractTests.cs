using System.Reflection;
using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class TimerServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "SceneTreeTimer",
        "SceneTree",
        "Node",
        "Callable",
        "Variant",
        "StringName",
        "Engine.TimeScale",
        "ProjectDefault",
        "FairyGUI",
        "SoundManager",
        "InputHelper",
        "PhantomCamera"
    ];

    public static void TimerContractExposesStablePlainLifecycleSurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(ITimerService)), "ITimerService should be lifecycle-compatible.");
        RequireProperty(typeof(ITimerService), nameof(ITimerService.FallbackStatus), typeof(TimerFallbackStatus));
        RequireProperty(typeof(ITimerService), nameof(ITimerService.TimeState), typeof(FrameworkTimeState));
        RequireProperty(typeof(ITimerService), nameof(ITimerService.ActiveTimers), typeof(IReadOnlyList<TimerInfo>));
        RequireProperty(typeof(ITimerService), nameof(ITimerService.HealthSnapshot), typeof(TimerHealthSnapshot));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.ScheduleOnce), typeof(TimerScheduleResult), typeof(TimeSpan), typeof(TimerCallback), typeof(TimerScheduleOptions));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.ScheduleRepeating), typeof(TimerScheduleResult), typeof(TimeSpan), typeof(TimerCallback), typeof(TimerScheduleOptions));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.ScheduleNextFrame), typeof(TimerScheduleResult), typeof(TimerCallback), typeof(TimerScheduleOptions));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.Cancel), typeof(TimerCommandResult), typeof(TimerHandle));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.CancelOwner), typeof(TimerCommandResult), typeof(string));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.SetGameplayPaused), typeof(TimerCommandResult), typeof(bool), typeof(string));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.SetOwnerPaused), typeof(TimerCommandResult), typeof(string), typeof(bool));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.SetGameplayTimeScale), typeof(TimerCommandResult), typeof(double), typeof(string));
        RequireMethod(typeof(ITimerService), nameof(ITimerService.TryGetInfo), typeof(bool), typeof(TimerHandle), typeof(TimerInfo).MakeByRefType());
        RequireMethod(typeof(ITimerService), nameof(ITimerService.TickAsync), typeof(ValueTask<TimerTickResult>), typeof(FrameworkClock), typeof(TimeSpan), typeof(CancellationToken));

        RequireProperty(typeof(TimerHandle), nameof(TimerHandle.Id), typeof(Guid));
        RequireProperty(typeof(TimerHandle), nameof(TimerHandle.IsValid), typeof(bool));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.OwnerId), typeof(string));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.PausePolicy), typeof(TimerPausePolicy));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.Label), typeof(string));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.Priority), typeof(int));
        RequireProperty(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.MaxCatchUpDispatchesPerTick), typeof(int));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Succeeded), typeof(bool));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Status), typeof(TimerScheduleStatus));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Handle), typeof(TimerHandle));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.PausePolicy), typeof(TimerPausePolicy));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.OwnerId), typeof(string));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Delay), typeof(TimeSpan));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Interval), typeof(TimeSpan));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Repeating), typeof(bool));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.ErrorCode), typeof(string));
        RequireProperty(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Message), typeof(string));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.Succeeded), typeof(bool));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.Status), typeof(TimerCommandStatus));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.Handle), typeof(TimerHandle));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.OwnerId), typeof(string));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.RejectedOwnerId), typeof(string));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.GameplayTimeScale), typeof(double));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.ErrorCode), typeof(string));
        RequireProperty(typeof(TimerCommandResult), nameof(TimerCommandResult.Message), typeof(string));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.Handle), typeof(TimerHandle));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.OwnerId), typeof(string));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.ScheduledDelay), typeof(TimeSpan));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.Elapsed), typeof(TimeSpan));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.Delta), typeof(TimeSpan));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.IsCatchUpDispatch), typeof(bool));
        RequireProperty(typeof(TimerCallbackContext), nameof(TimerCallbackContext.DispatchIndex), typeof(int));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Handle), typeof(TimerHandle));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.OwnerId), typeof(string));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.PausePolicy), typeof(TimerPausePolicy));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Delay), typeof(TimeSpan));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Interval), typeof(TimeSpan));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Remaining), typeof(TimeSpan));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Repeating), typeof(bool));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.State), typeof(TimerLifecycleState));
        RequireProperty(typeof(TimerInfo), nameof(TimerInfo.Label), typeof(string));
        RequireProperty(typeof(FrameworkTimeState), nameof(FrameworkTimeState.GameplayPaused), typeof(bool));
        RequireProperty(typeof(FrameworkTimeState), nameof(FrameworkTimeState.GameplayTimeScale), typeof(double));
        RequireProperty(typeof(FrameworkTimeState), nameof(FrameworkTimeState.PausedOwnerIds), typeof(IReadOnlyList<string>));
        RequireProperty(typeof(FrameworkTimeState), nameof(FrameworkTimeState.FallbackStatus), typeof(TimerFallbackStatus));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.Delta), typeof(TimeSpan));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.EffectiveDelta), typeof(TimeSpan));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.DispatchCount), typeof(int));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.ActiveTimerCount), typeof(int));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.OverdueTimerCount), typeof(int));
        RequireProperty(typeof(TimerTickResult), nameof(TimerTickResult.CallbackBudgetExhausted), typeof(bool));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.ActiveTimerCount), typeof(int));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.PausedOwnerCount), typeof(int));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.PausedScopeCount), typeof(int));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.GameplayPaused), typeof(bool));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.GameplayTimeScale), typeof(double));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.OverdueTimerCount), typeof(int));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.CallbackFailureCount), typeof(int));
        RequireProperty(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.FallbackStatus), typeof(TimerFallbackStatus));
        RequireProperty(typeof(TimerGameplayPauseChangedEvent), nameof(TimerGameplayPauseChangedEvent.Paused), typeof(bool));
        RequireProperty(typeof(TimerGameplayPauseChangedEvent), nameof(TimerGameplayPauseChangedEvent.Reason), typeof(string));
        RequireProperty(typeof(TimerGameplayPauseChangedEvent), nameof(TimerGameplayPauseChangedEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(TimerOwnerPauseChangedEvent), nameof(TimerOwnerPauseChangedEvent.OwnerId), typeof(string));
        RequireProperty(typeof(TimerOwnerPauseChangedEvent), nameof(TimerOwnerPauseChangedEvent.Paused), typeof(bool));
        RequireProperty(typeof(TimerOwnerPauseChangedEvent), nameof(TimerOwnerPauseChangedEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(TimerGameplayTimeScaleChangedEvent), nameof(TimerGameplayTimeScaleChangedEvent.PreviousTimeScale), typeof(double));
        RequireProperty(typeof(TimerGameplayTimeScaleChangedEvent), nameof(TimerGameplayTimeScaleChangedEvent.GameplayTimeScale), typeof(double));
        RequireProperty(typeof(TimerGameplayTimeScaleChangedEvent), nameof(TimerGameplayTimeScaleChangedEvent.Reason), typeof(string));
        RequireProperty(typeof(TimerGameplayTimeScaleChangedEvent), nameof(TimerGameplayTimeScaleChangedEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(TimerOwnerCancelledEvent), nameof(TimerOwnerCancelledEvent.OwnerId), typeof(string));
        RequireProperty(typeof(TimerOwnerCancelledEvent), nameof(TimerOwnerCancelledEvent.CancelledCount), typeof(int));
        RequireProperty(typeof(TimerOwnerCancelledEvent), nameof(TimerOwnerCancelledEvent.DiagnosticCode), typeof(string));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.Handle), typeof(TimerHandle));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.OwnerId), typeof(string));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.Clock), typeof(FrameworkClock));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.ErrorCode), typeof(string));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.ExceptionType), typeof(string));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.Message), typeof(string));
        RequireProperty(typeof(TimerCallbackFailedEvent), nameof(TimerCallbackFailedEvent.DispatchIndex), typeof(int));

        var options = new TimerScheduleOptions(" procedure.boot ", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause, " Boot wait ", priority: -10, maxCatchUpDispatchesPerTick: 2);
        var handle = TimerHandle.New();
        var scheduled = TimerScheduleResult.Scheduled(handle, TimeSpan.FromMilliseconds(10), TimeSpan.Zero, repeating: false, options);
        var callbackContext = new TimerCallbackContext(handle, "procedure.boot", FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(1), isCatchUpDispatch: false, dispatchIndex: 0);
        var timerInfo = new TimerInfo(handle, "procedure.boot", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause, TimeSpan.FromMilliseconds(10), TimeSpan.Zero, TimeSpan.FromMilliseconds(5), repeating: false, TimerLifecycleState.Scheduled, "boot");
        var timeState = new FrameworkTimeState(gameplayPaused: true, gameplayTimeScale: 0.5d, ["ui.loading", "procedure.boot", "ui.loading"], TimerFallbackStatus.ConcreteScheduler);
        var tickResult = new TimerTickResult(FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(16), TimeSpan.FromMilliseconds(16), dispatchCount: 1, activeTimerCount: 0, overdueTimerCount: 0, callbackBudgetExhausted: false);
        var health = new TimerHealthSnapshot(
            activeTimerCount: 1,
            pausedOwnerCount: 1,
            pausedScopeCount: 2,
            gameplayPaused: true,
            gameplayTimeScale: 0.5d,
            overdueTimerCount: 0,
            callbackFailureCount: 0,
            TimerFallbackStatus.ConcreteScheduler);
        var pauseEvent = new TimerGameplayPauseChangedEvent(Paused: true, "test", "gf.timer.gameplay_pause.changed");
        var ownerPauseEvent = new TimerOwnerPauseChangedEvent("procedure.boot", Paused: true, "gf.timer.owner_pause.changed");
        var scaleEvent = new TimerGameplayTimeScaleChangedEvent(1d, 0.5d, "test", "gf.timer.time_scale.changed");
        var cancelEvent = new TimerOwnerCancelledEvent("procedure.boot", 1, "gf.timer.owner.cancelled");
        var failureEvent = new TimerCallbackFailedEvent(handle, "procedure.boot", FrameworkClock.RealtimeUnscaled, "gf.timer.callback.failed", typeof(InvalidOperationException).FullName!, "failed", 0);

        TestAssert.Equal("procedure.boot", options.OwnerId);
        TestAssert.Equal(-10, options.Priority);
        TestAssert.Equal(2, options.MaxCatchUpDispatchesPerTick);
        TestAssert.True(handle.IsValid, "New timer handles should be valid.");
        TestAssert.True(scheduled.Succeeded, "Scheduled timer result should report success.");
        TestAssert.Equal(handle, scheduled.Handle);
        TestAssert.Equal("procedure.boot", callbackContext.OwnerId);
        TestAssert.Equal(TimerLifecycleState.Scheduled, timerInfo.State);
        TestAssert.Equal(2, timeState.PausedOwnerIds.Count);
        TestAssert.Equal("procedure.boot", timeState.PausedOwnerIds[0]);
        TestAssert.Equal(1, tickResult.DispatchCount);
        TestAssert.Equal(1, health.ActiveTimerCount);
        TestAssert.Equal(2, health.PausedScopeCount);
        TestAssert.Equal("gf.timer.gameplay_pause.changed", pauseEvent.DiagnosticCode);
        TestAssert.Equal("procedure.boot", ownerPauseEvent.OwnerId);
        TestAssert.Equal(1d, scaleEvent.PreviousTimeScale);
        TestAssert.Equal(1, cancelEvent.CancelledCount);
        TestAssert.Equal("gf.timer.callback.failed", failureEvent.ErrorCode);
        TestAssert.True(!tickResult.CallbackBudgetExhausted, "A tick within budget should not report exhaustion.");
        TestAssert.True(!TimerScheduleOptions.TryNormalizeOwner("Procedure.Boot", out _), "Uppercase owner ids should be rejected.");
        TestAssert.True(!TimerScheduleOptions.TryNormalizeOwner("procedure/boot", out _), "Path-like owner ids should be rejected.");
        TestAssert.Throws<ArgumentException>(() => new TimerScheduleOptions("Procedure.Boot"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new TimerScheduleOptions(maxCatchUpDispatchesPerTick: 0));
        TestAssert.Throws<ArgumentException>(() => new TimerHandle(Guid.Empty));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new TimerCallbackContext(handle, "procedure.boot", FrameworkClock.GameplayScaled, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.FromMilliseconds(-1), false, 0));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new FrameworkTimeState(false, double.PositiveInfinity, [], TimerFallbackStatus.ConcreteScheduler));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new TimerHealthSnapshot(-1, 0, 0, false, 1d, 0, 0, TimerFallbackStatus.ConcreteScheduler));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new TimerHealthSnapshot(0, 0, 0, false, double.NaN, 0, 0, TimerFallbackStatus.ConcreteScheduler));

        foreach (var type in TimerPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void TimerResultsRejectInvalidInvariants()
    {
        RequireNoPublicSetter(typeof(TimerScheduleOptions), nameof(TimerScheduleOptions.OwnerId));
        RequireNoPublicSetter(typeof(TimerScheduleResult), nameof(TimerScheduleResult.Status));
        RequireNoPublicSetter(typeof(TimerCommandResult), nameof(TimerCommandResult.Status));
        RequireNoPublicSetter(typeof(TimerInfo), nameof(TimerInfo.State));
        RequireNoPublicSetter(typeof(FrameworkTimeState), nameof(FrameworkTimeState.FallbackStatus));
        RequireNoPublicSetter(typeof(TimerHealthSnapshot), nameof(TimerHealthSnapshot.FallbackStatus));

        var handle = TimerHandle.New();
        var options = new TimerScheduleOptions("core.timer");
        var scheduled = TimerScheduleResult.Scheduled(handle, TimeSpan.FromMilliseconds(1), TimeSpan.Zero, false, options);
        var fallback = TimerScheduleResult.FallbackUnavailable(TimeSpan.FromMilliseconds(1), TimeSpan.Zero, false, options);
        var shutdown = TimerScheduleResult.SchedulerShutdown(TimeSpan.Zero, TimeSpan.Zero, false, options);
        var invalidInterval = TimerScheduleResult.InvalidInterval(TimeSpan.FromMilliseconds(-1), TimeSpan.Zero, false, options);
        var invalidCallback = TimerScheduleResult.InvalidCallback(TimeSpan.Zero, TimeSpan.Zero, false, options);
        var fallbackCommand = TimerCommandResult.FallbackUnavailable(handle, "core.timer");
        var invalidHandle = TimerCommandResult.InvalidHandle(default);
        var invalidOwner = TimerCommandResult.InvalidOwner("Procedure.Boot");
        var invalidTimeScale = TimerCommandResult.InvalidTimeScale(-1d);

        TestAssert.Equal(TimerScheduleStatus.Scheduled, scheduled.Status);
        TestAssert.True(scheduled.ErrorCode is null, "Scheduled timer results should not include error codes.");
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, fallback.Status);
        TestAssert.Equal("gf.timer.scheduler.unavailable", fallback.ErrorCode);
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, shutdown.Status);
        TestAssert.Equal("gf.timer.scheduler.shutdown", shutdown.ErrorCode);
        TestAssert.Equal(TimerScheduleStatus.InvalidInterval, invalidInterval.Status);
        TestAssert.Equal(TimerScheduleStatus.InvalidCallback, invalidCallback.Status);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, fallbackCommand.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidHandle, invalidHandle.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidOwner, invalidOwner.Status);
        TestAssert.True(invalidOwner.OwnerId is null, "Invalid owner results should not pretend a normalized owner was supplied.");
        TestAssert.Equal("Procedure.Boot", invalidOwner.RejectedOwnerId);
        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, invalidTimeScale.Status);

        TestAssert.Throws<ArgumentException>(() => new TimerScheduleResult(
            TimerScheduleStatus.Scheduled,
            default,
            FrameworkClock.GameplayScaled,
            TimerPausePolicy.PauseWithGameplay,
            "core.timer",
            TimeSpan.Zero,
            TimeSpan.Zero,
            repeating: false,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new TimerScheduleResult(
            TimerScheduleStatus.FallbackUnavailable,
            default,
            FrameworkClock.GameplayScaled,
            TimerPausePolicy.PauseWithGameplay,
            "core.timer",
            TimeSpan.Zero,
            TimeSpan.Zero,
            repeating: false,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new TimerCommandResult(
            TimerCommandStatus.Applied,
            handle,
            "core.timer",
            gameplayTimeScale: null,
            "gf.timer.invalid_success",
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new TimerCommandResult(
            TimerCommandStatus.FallbackUnavailable,
            handle,
            "core.timer",
            gameplayTimeScale: null,
            errorCode: null,
            "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new TimerCommandResult(
            TimerCommandStatus.FallbackUnavailable,
            handle,
            "core.timer",
            gameplayTimeScale: null,
            "gf.timer.invalid_rejected_owner",
            "Invalid.",
            rejectedOwnerId: "Procedure.Boot"));
    }

    public static void FallbackTimerServiceReturnsNoOpDiagnosticsWithoutBlocking()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new FallbackTimerService();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<ITimerService>(
            service,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: false, replaceableAdapterSlot: true));
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        TimerCallback callback = (_, _) => ValueTask.CompletedTask;
        var once = service.ScheduleOnce(TimeSpan.FromMilliseconds(100), callback, new TimerScheduleOptions("procedure.boot", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        var repeating = service.ScheduleRepeating(TimeSpan.FromSeconds(1), callback);
        var nextFrame = service.ScheduleNextFrame(callback);
        var invalidInterval = service.ScheduleRepeating(TimeSpan.Zero, callback);
        var invalidCallback = service.ScheduleOnce(TimeSpan.Zero, null!);
        var cancel = service.Cancel(TimerHandle.New());
        var cancelInvalid = service.Cancel(default);
        var ownerCancel = service.CancelOwner("procedure.boot");
        var ownerPause = service.SetOwnerPaused("procedure.boot", paused: true);
        var invalidOwnerCancel = service.CancelOwner("Procedure.Boot");
        var invalidOwnerPause = service.SetOwnerPaused("procedure/boot", paused: true);
        var gameplayPause = service.SetGameplayPaused(paused: true, "test");
        var timeScale = service.SetGameplayTimeScale(0.5d, "test");
        var invalidTimeScale = service.SetGameplayTimeScale(double.NaN);
        var found = service.TryGetInfo(TimerHandle.New(), out var info);

        TestAssert.Equal(TimerFallbackStatus.FallbackActive, service.FallbackStatus);
        TestAssert.Equal(TimerFallbackStatus.FallbackActive, service.TimeState.FallbackStatus);
        TestAssert.Equal(TimerFallbackStatus.FallbackActive, service.HealthSnapshot.FallbackStatus);
        TestAssert.Equal(0, service.ActiveTimers.Count);
        TestAssert.Equal(0, service.HealthSnapshot.ActiveTimerCount);
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, once.Status);
        TestAssert.Equal(FrameworkClock.RealtimeUnscaled, once.Clock);
        TestAssert.Equal(TimerPausePolicy.RunDuringGameplayPause, once.PausePolicy);
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, repeating.Status);
        TestAssert.True(repeating.Repeating, "Repeating fallback result should preserve the repeating flag.");
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, nextFrame.Status);
        TestAssert.Equal(TimerScheduleStatus.InvalidInterval, invalidInterval.Status);
        TestAssert.Equal(TimerScheduleStatus.InvalidCallback, invalidCallback.Status);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, cancel.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidHandle, cancelInvalid.Status);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, ownerCancel.Status);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, ownerPause.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidOwner, invalidOwnerCancel.Status);
        TestAssert.True(invalidOwnerCancel.OwnerId is null, "Invalid owner cancel should not report the default owner.");
        TestAssert.Equal("Procedure.Boot", invalidOwnerCancel.RejectedOwnerId);
        TestAssert.Equal(TimerCommandStatus.InvalidOwner, invalidOwnerPause.Status);
        TestAssert.True(invalidOwnerPause.OwnerId is null, "Invalid owner pause should not report the default owner.");
        TestAssert.Equal("procedure/boot", invalidOwnerPause.RejectedOwnerId);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, gameplayPause.Status);
        TestAssert.Equal(TimerCommandStatus.FallbackUnavailable, timeScale.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, invalidTimeScale.Status);
        TestAssert.True(!found, "Fallback timer service should not claim timer info.");
        TestAssert.True(info is null, "Fallback timer info should not expose fake timer state.");

        AssertDiagnostic(diagnostics, "gf.timer.scheduler.unavailable", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.timer.interval.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.timer.callback.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertDiagnostic(diagnostics, "gf.timer.handle.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        AssertInvalidOwnerDiagnostic(diagnostics, "Procedure.Boot");
        AssertInvalidOwnerDiagnostic(diagnostics, "procedure/boot");
        AssertDiagnostic(diagnostics, "gf.timer.time_scale.invalid", FrameworkDiagnosticSeverity.Warning, blocksBoot: false);
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.timer.interval.invalid"));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.timer.callback.invalid"));

        _ = service.ScheduleOnce(TimeSpan.FromMilliseconds(100), callback, new TimerScheduleOptions("procedure.boot", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        _ = service.ScheduleRepeating(TimeSpan.Zero, callback);
        _ = service.SetGameplayTimeScale(double.NaN);

        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.timer.interval.invalid"));
        TestAssert.Equal(1, CountDiagnostics(diagnostics, "gf.timer.time_scale.invalid"));
    }

    public static void TimerContractSourceAvoidsGodotAndMiddlewareLeakage()
    {
        foreach (var path in TimerContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden timer boundary token {token}.");
            }
        }
    }

    private static IEnumerable<Type> TimerPublicTypes()
    {
        yield return typeof(ITimerService);
        yield return typeof(FrameworkClock);
        yield return typeof(TimerPausePolicy);
        yield return typeof(TimerFallbackStatus);
        yield return typeof(TimerScheduleStatus);
        yield return typeof(TimerCommandStatus);
        yield return typeof(TimerLifecycleState);
        yield return typeof(TimerHandle);
        yield return typeof(TimerScheduleOptions);
        yield return typeof(TimerCallback);
        yield return typeof(TimerCallbackContext);
        yield return typeof(TimerInfo);
        yield return typeof(FrameworkTimeState);
        yield return typeof(TimerHealthSnapshot);
        yield return typeof(TimerScheduleResult);
        yield return typeof(TimerCommandResult);
        yield return typeof(TimerTickResult);
        yield return typeof(TimerGameplayPauseChangedEvent);
        yield return typeof(TimerOwnerPauseChangedEvent);
        yield return typeof(TimerGameplayTimeScaleChangedEvent);
        yield return typeof(TimerOwnerCancelledEvent);
        yield return typeof(TimerCallbackFailedEvent);
        yield return typeof(TimerService);
        yield return typeof(FallbackTimerService);
    }

    private static IEnumerable<string> TimerContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "ITimerService.cs"),
            Path.Combine(runtime, "FrameworkClock.cs"),
            Path.Combine(runtime, "TimerPausePolicy.cs"),
            Path.Combine(runtime, "TimerFallbackStatus.cs"),
            Path.Combine(runtime, "TimerScheduleStatus.cs"),
            Path.Combine(runtime, "TimerCommandStatus.cs"),
            Path.Combine(runtime, "TimerLifecycleState.cs"),
            Path.Combine(runtime, "TimerHandle.cs"),
            Path.Combine(runtime, "TimerScheduleOptions.cs"),
            Path.Combine(runtime, "TimerCallback.cs"),
            Path.Combine(runtime, "TimerCallbackContext.cs"),
            Path.Combine(runtime, "TimerInfo.cs"),
            Path.Combine(runtime, "FrameworkTimeState.cs"),
            Path.Combine(runtime, "TimerHealthSnapshot.cs"),
            Path.Combine(runtime, "TimerScheduleResult.cs"),
            Path.Combine(runtime, "TimerCommandResult.cs"),
            Path.Combine(runtime, "TimerTickResult.cs"),
            Path.Combine(runtime, "TimerGameplayPauseChangedEvent.cs"),
            Path.Combine(runtime, "TimerOwnerPauseChangedEvent.cs"),
            Path.Combine(runtime, "TimerGameplayTimeScaleChangedEvent.cs"),
            Path.Combine(runtime, "TimerOwnerCancelledEvent.cs"),
            Path.Combine(runtime, "TimerCallbackFailedEvent.cs"),
            Path.Combine(runtime, "TimerService.cs"),
            Path.Combine(runtime, "FallbackTimerService.cs")
        ];
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity,
        bool blocksBoot)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-TIMER", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.Equal(blocksBoot, diagnostic.BlocksBoot);
        TestAssert.True(diagnostic.Actions.Count > 0, "Timer fallback diagnostics should include an actionable remediation.");
        return diagnostic;
    }

    private static int CountDiagnostics(IDiagnosticsService diagnostics, string code)
    {
        return diagnostics.Recent().Count(record => record.Code == code);
    }

    private static void AssertInvalidOwnerDiagnostic(IDiagnosticsService diagnostics, string rejectedOwnerId)
    {
        var diagnostic = diagnostics.Recent().Single(record =>
            record.Code == "gf.timer.owner.invalid" &&
            record.Context.TryGetValue("rejected_owner_id", out var actualRejectedOwnerId) &&
            actualRejectedOwnerId == rejectedOwnerId);

        TestAssert.Equal("GF-TIMER", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Invalid owner diagnostics should not block Core boot.");
        TestAssert.True(diagnostic.Context.TryGetValue("owner_id", out var ownerId), "Invalid owner diagnostics should include an owner_id field.");
        TestAssert.Equal(string.Empty, ownerId);
        TestAssert.True(diagnostic.Actions.Count > 0, "Invalid owner diagnostics should include an actionable remediation.");
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType)
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static void RequireNoPublicSetter(Type owner, string name)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        TestAssert.True(property!.SetMethod is null, $"{owner.Name}.{name} should not expose a public setter.");
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("SceneTree", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Callable", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Variant", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("StringName", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
