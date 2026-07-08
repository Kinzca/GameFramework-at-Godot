using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class TimerLifecycleDiagnosticsTests
{
    public static void OwnerCancellationCleansOwnedTimersAndProcedureStyleExit()
    {
        var harness = CreateHarness();
        var cancelledEvents = new List<TimerOwnerCancelledEvent>();
        var eventOwner = new object();
        harness.Events.Subscribe<TimerOwnerCancelledEvent>(eventOwner, cancelledEvents.Add);
        var ownerDispatchCount = 0;
        var unrelatedDispatchCount = 0;
        TimerCallback ownerCallback = (_, _) =>
        {
            ownerDispatchCount++;
            return ValueTask.CompletedTask;
        };
        TimerCallback unrelatedCallback = (_, _) =>
        {
            unrelatedDispatchCount++;
            return ValueTask.CompletedTask;
        };

        _ = harness.Timer.ScheduleOnce(TimeSpan.FromMilliseconds(1), ownerCallback, Options("procedure.boot"));
        _ = harness.Timer.ScheduleRepeating(TimeSpan.FromMilliseconds(1), ownerCallback, Options("procedure.boot"));
        _ = harness.Timer.ScheduleOnce(TimeSpan.FromMilliseconds(1), unrelatedCallback, Options("procedure.enter_main"));

        var cancel = harness.Timer.CancelOwner("procedure.boot");
        var tick = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(1));
        var unknownOwner = harness.Timer.CancelOwner("procedure.missing");
        var invalidOwner = harness.Timer.CancelOwner("Procedure.Boot");

        TestAssert.Equal(TimerCommandStatus.Applied, cancel.Status);
        TestAssert.Equal("procedure.boot", cancel.OwnerId);
        TestAssert.Equal(1, cancelledEvents.Count);
        TestAssert.Equal("procedure.boot", cancelledEvents[0].OwnerId);
        TestAssert.Equal(2, cancelledEvents[0].CancelledCount);
        TestAssert.Equal("gf.timer.owner.cancelled", cancelledEvents[0].DiagnosticCode);
        TestAssert.Equal(1, tick.DispatchCount);
        TestAssert.Equal(0, ownerDispatchCount);
        TestAssert.Equal(1, unrelatedDispatchCount);
        TestAssert.Equal(TimerCommandStatus.Applied, unknownOwner.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidOwner, invalidOwner.Status);
        TestAssert.True(
            harness.Diagnostics.Recent().Any(record =>
                record.Code == "gf.timer.owner.invalid" &&
                record.Context.TryGetValue("rejected_owner_id", out var rejected) &&
                rejected == "Procedure.Boot"),
            "Invalid owner cancellation should emit a sanitized GF-TIMER diagnostic.");
    }

    public static void PausePoliciesRespectGameplayOwnerAndTimeScaleState()
    {
        var gameplayHarness = CreateHarness();
        var gameplayEvents = new List<TimerGameplayPauseChangedEvent>();
        gameplayHarness.Events.Subscribe<TimerGameplayPauseChangedEvent>(new object(), gameplayEvents.Add);
        var gameplayCallbacks = new List<string>();

        _ = gameplayHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(gameplayCallbacks, "pause-with-gameplay"), Options("timer.pause_a", FrameworkClock.GameplayScaled, TimerPausePolicy.PauseWithGameplay));
        _ = gameplayHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(gameplayCallbacks, "run-during-gameplay-pause"), Options("timer.pause_b", FrameworkClock.GameplayScaled, TimerPausePolicy.RunDuringGameplayPause));
        _ = gameplayHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(gameplayCallbacks, "pause-with-owner-only"), Options("timer.pause_c", FrameworkClock.GameplayScaled, TimerPausePolicy.PauseWithOwnerOnly));
        _ = gameplayHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(gameplayCallbacks, "run-until-owner-disposed"), Options("timer.pause_d", FrameworkClock.GameplayScaled, TimerPausePolicy.RunUntilOwnerDisposed));

        var pause = gameplayHarness.Timer.SetGameplayPaused(paused: true, "story-003");
        var pausedTick = Tick(gameplayHarness.Timer, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));
        var resume = gameplayHarness.Timer.SetGameplayPaused(paused: false, "story-003");
        var resumedTick = Tick(gameplayHarness.Timer, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));

        TestAssert.Equal(TimerCommandStatus.Applied, pause.Status);
        TestAssert.Equal(TimerCommandStatus.Applied, resume.Status);
        TestAssert.Equal(2, gameplayEvents.Count);
        TestAssert.True(gameplayEvents[0].Paused, "First gameplay pause event should report paused.");
        TestAssert.Equal("story-003", gameplayEvents[0].Reason);
        TestAssert.Equal(3, pausedTick.DispatchCount);
        TestAssert.Equal(1, resumedTick.DispatchCount);
        AssertSequence(gameplayCallbacks, "run-during-gameplay-pause", "pause-with-owner-only", "run-until-owner-disposed", "pause-with-gameplay");

        var ownerHarness = CreateHarness();
        var ownerEvents = new List<TimerOwnerPauseChangedEvent>();
        ownerHarness.Events.Subscribe<TimerOwnerPauseChangedEvent>(new object(), ownerEvents.Add);
        var ownerCallbacks = new List<string>();
        _ = ownerHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(ownerCallbacks, "pause-with-gameplay"), Options("timer.owner", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.PauseWithGameplay));
        _ = ownerHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(ownerCallbacks, "run-during-gameplay-pause"), Options("timer.owner", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        _ = ownerHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(ownerCallbacks, "pause-with-owner-only"), Options("timer.owner", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.PauseWithOwnerOnly));
        _ = ownerHarness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), Capture(ownerCallbacks, "run-until-owner-disposed"), Options("timer.owner", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunUntilOwnerDisposed));

        var ownerPause = ownerHarness.Timer.SetOwnerPaused("timer.owner", paused: true);
        var ownerPausedSnapshot = ownerHarness.Timer.HealthSnapshot;
        var ownerPausedTick = Tick(ownerHarness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));
        var ownerResume = ownerHarness.Timer.SetOwnerPaused("timer.owner", paused: false);
        var ownerResumedTick = Tick(ownerHarness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));

        TestAssert.Equal(TimerCommandStatus.Applied, ownerPause.Status);
        TestAssert.Equal(TimerCommandStatus.Applied, ownerResume.Status);
        TestAssert.Equal(2, ownerEvents.Count);
        TestAssert.Equal("timer.owner", ownerEvents[0].OwnerId);
        TestAssert.True(ownerEvents[0].Paused, "Owner pause event should report paused.");
        TestAssert.Equal(1, ownerPausedSnapshot.PausedScopeCount);
        TestAssert.Equal(1, ownerPausedTick.DispatchCount);
        TestAssert.Equal(3, ownerResumedTick.DispatchCount);
        AssertSequence(ownerCallbacks, "run-until-owner-disposed", "pause-with-gameplay", "run-during-gameplay-pause", "pause-with-owner-only");
    }

    public static void CallbackExceptionsAreDiagnosedAndDoNotBlockUnrelatedTimers()
    {
        var harness = CreateHarness();
        var failures = new List<TimerCallbackFailedEvent>();
        harness.Events.Subscribe<TimerCallbackFailedEvent>(new object(), failures.Add);
        var order = new List<string>();
        TimerCallback throwingCallback = (_, _) =>
        {
            order.Add("throwing");
            throw new InvalidOperationException("expected callback failure");
        };

        _ = harness.Timer.ScheduleOnce(TimeSpan.Zero, Capture(order, "first"), Options("timer.failure_first"));
        _ = harness.Timer.ScheduleOnce(TimeSpan.Zero, throwingCallback, Options("timer.failure_throwing", label: "throwing timer"));
        _ = harness.Timer.ScheduleOnce(TimeSpan.Zero, Capture(order, "third"), Options("timer.failure_third"));
        var tick = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);

        TestAssert.Equal(3, tick.DispatchCount);
        AssertSequence(order, "first", "throwing", "third");
        TestAssert.Equal(1, failures.Count);
        TestAssert.Equal("timer.failure_throwing", failures[0].OwnerId);
        TestAssert.Equal("gf.timer.callback.failed", failures[0].ErrorCode);
        TestAssert.True(
            failures[0].ExceptionType.Contains(nameof(InvalidOperationException), StringComparison.Ordinal),
            "Failure event should include the plain exception type.");
        TestAssert.Equal(1, harness.Timer.HealthSnapshot.CallbackFailureCount);
        AssertTimerDiagnostic(harness.Diagnostics, "gf.timer.callback.failed", FrameworkDiagnosticSeverity.Error);

        var repeating = harness.Timer.ScheduleRepeating(TimeSpan.FromMilliseconds(1), throwingCallback, Options("timer.failure_repeating"));
        var secondTick = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(1));

        TestAssert.Equal(TimerScheduleStatus.Scheduled, repeating.Status);
        TestAssert.Equal(1, secondTick.DispatchCount);
        TestAssert.True(harness.Timer.TryGetInfo(repeating.Handle, out var info), "Repeating timer should remain scheduled after isolated callback failure.");
        TestAssert.Equal(TimerLifecycleState.Scheduled, info.State);
        TestAssert.Equal(2, harness.Timer.HealthSnapshot.CallbackFailureCount);
    }

    public static void ShutdownCancelsActiveTimersAndPreventsStaleCallbacks()
    {
        var harness = CreateHarness();
        var dispatchCount = 0;
        TimerCallback callback = (_, _) =>
        {
            dispatchCount++;
            return ValueTask.CompletedTask;
        };

        _ = harness.Timer.ScheduleOnce(TimeSpan.FromMilliseconds(1), callback, Options("timer.shutdown"));
        _ = harness.Timer.ScheduleRepeating(TimeSpan.FromMilliseconds(1), callback, Options("timer.shutdown"));
        harness.Timer.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
        var tickAfterShutdown = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));
        var scheduleAfterShutdown = harness.Timer.ScheduleOnce(TimeSpan.Zero, callback, Options("timer.shutdown"));

        TestAssert.Equal(0, dispatchCount);
        TestAssert.Equal(0, tickAfterShutdown.DispatchCount);
        TestAssert.Equal(0, harness.Timer.ActiveTimers.Count);
        TestAssert.Equal(0, harness.Timer.HealthSnapshot.ActiveTimerCount);
        TestAssert.Equal(TimerScheduleStatus.FallbackUnavailable, scheduleAfterShutdown.Status);
        TestAssert.Equal("gf.timer.scheduler.shutdown", scheduleAfterShutdown.ErrorCode);
        AssertTimerDiagnostic(harness.Diagnostics, "gf.timer.shutdown.cancelled_active", FrameworkDiagnosticSeverity.Warning);

        var shutdownDuringCallback = CreateHarness();
        var order = new List<string>();
        TimerCallback shutdownCallback = (_, _) =>
        {
            order.Add("shutdown");
            shutdownDuringCallback.Timer.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
            return ValueTask.CompletedTask;
        };

        _ = shutdownDuringCallback.Timer.ScheduleOnce(TimeSpan.Zero, shutdownCallback, Options("timer.shutdown"));
        _ = shutdownDuringCallback.Timer.ScheduleOnce(TimeSpan.Zero, Capture(order, "after-shutdown"), Options("timer.shutdown_other"));
        var shutdownTick = Tick(shutdownDuringCallback.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);

        TestAssert.Equal(1, shutdownTick.DispatchCount);
        AssertSequence(order, "shutdown");
        TestAssert.Equal(0, shutdownDuringCallback.Timer.ActiveTimers.Count);
    }

    public static void HealthSnapshotReportsOverdueLeakAndPausedCountsWithoutMutation()
    {
        var harness = CreateHarness(maxCallbacksPerTick: 1);
        var callbacks = 0;
        TimerCallback callback = (_, _) =>
        {
            callbacks++;
            return ValueTask.CompletedTask;
        };

        var repeating = harness.Timer.ScheduleRepeating(
            TimeSpan.FromMilliseconds(1),
            callback,
            Options("timer.health", maxCatchUpDispatchesPerTick: 1));

        _ = harness.Timer.SetOwnerPaused("timer.paused", paused: true);
        _ = harness.Timer.SetGameplayPaused(paused: true, "health snapshot");
        _ = harness.Timer.SetGameplayTimeScale(0.5d, "health snapshot");
        var pausedSnapshot = harness.Timer.HealthSnapshot;
        _ = harness.Timer.SetGameplayPaused(paused: false, "health snapshot");
        var tick = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(5));
        var firstSnapshot = harness.Timer.HealthSnapshot;
        var secondSnapshot = harness.Timer.HealthSnapshot;

        TestAssert.Equal(1, pausedSnapshot.PausedOwnerCount);
        TestAssert.Equal(2, pausedSnapshot.PausedScopeCount);
        TestAssert.True(pausedSnapshot.GameplayPaused, "Snapshot should report gameplay pause without mutating scheduler state.");
        TestAssert.Equal(0.5d, pausedSnapshot.GameplayTimeScale);
        TestAssert.Equal(1, tick.DispatchCount);
        TestAssert.Equal(1, tick.OverdueTimerCount);
        TestAssert.Equal(1, callbacks);
        TestAssert.Equal(1, firstSnapshot.ActiveTimerCount);
        TestAssert.Equal(1, firstSnapshot.OverdueTimerCount);
        TestAssert.Equal(firstSnapshot.ActiveTimerCount, secondSnapshot.ActiveTimerCount);
        TestAssert.Equal(firstSnapshot.OverdueTimerCount, secondSnapshot.OverdueTimerCount);
        TestAssert.True(harness.Timer.TryGetInfo(repeating.Handle, out _), "Health snapshots must not remove active timers.");
        AssertTimerDiagnostic(harness.Diagnostics, "gf.timer.overdue.detected", FrameworkDiagnosticSeverity.Warning);
    }

    public static void TimerEventsUseTypedPlainPayloadsThroughEventBus()
    {
        var harness = CreateHarness();
        var eventOwner = new object();
        var events = new List<object>();
        harness.Events.Subscribe<TimerGameplayPauseChangedEvent>(eventOwner, evt => events.Add(evt));
        harness.Events.Subscribe<TimerOwnerPauseChangedEvent>(eventOwner, evt => events.Add(evt));
        harness.Events.Subscribe<TimerGameplayTimeScaleChangedEvent>(eventOwner, evt => events.Add(evt));
        harness.Events.Subscribe<TimerOwnerCancelledEvent>(eventOwner, evt => events.Add(evt));
        harness.Events.Subscribe<TimerCallbackFailedEvent>(eventOwner, evt => events.Add(evt));

        _ = harness.Timer.SetGameplayPaused(paused: true, "typed payload");
        _ = harness.Timer.SetOwnerPaused("timer.events", paused: true);
        _ = harness.Timer.SetGameplayTimeScale(0.25d, "typed payload");
        _ = harness.Timer.ScheduleOnce(TimeSpan.Zero, (_, _) => throw new InvalidOperationException("typed payload failure"), Options("timer.failure_event"));
        _ = harness.Timer.ScheduleOnce(TimeSpan.FromSeconds(1), (_, _) => ValueTask.CompletedTask, Options("timer.cancel_event"));
        _ = harness.Timer.CancelOwner("timer.cancel_event");
        _ = Tick(harness.Timer, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);

        TestAssert.Equal(5, events.Count);
        TestAssert.True(events[0] is TimerGameplayPauseChangedEvent, "First timer event should be gameplay pause.");
        TestAssert.True(events[1] is TimerOwnerPauseChangedEvent, "Second timer event should be owner pause.");
        TestAssert.True(events[2] is TimerGameplayTimeScaleChangedEvent, "Third timer event should be time-scale.");
        TestAssert.True(events[3] is TimerOwnerCancelledEvent, "Fourth timer event should be owner cancellation.");
        TestAssert.True(events[4] is TimerCallbackFailedEvent, "Fifth timer event should be callback failure.");
        TestAssert.Equal(typeof(TimerCallbackFailedEvent).FullName, harness.Events.LastDispatchReport?.EventType);
        TestAssert.Equal(1, harness.Events.LastDispatchReport?.HandlerCount);
        TestAssert.Equal(0, harness.Events.LastDispatchReport?.FailureCount);

        foreach (var evt in events)
        {
            AssertPlainEventPayload(evt);
        }
    }

    private static TimerHarness CreateHarness(int maxCallbacksPerTick = TimerService.DefaultMaxTimerCallbacksPerTick)
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var eventBus = new EventBus();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IEventBus>(
            eventBus,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var context = new FrameworkContext(registry, diagnostics);
        eventBus.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        var timer = new TimerService(maxCallbacksPerTick);
        timer.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return new TimerHarness(timer, diagnostics, eventBus);
    }

    private static TimerTickResult Tick(TimerService timer, FrameworkClock clock, TimeSpan delta)
    {
        return timer.TickAsync(clock, delta, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static TimerCallback Capture(List<string> values, string value)
    {
        return (_, _) =>
        {
            values.Add(value);
            return ValueTask.CompletedTask;
        };
    }

    private static TimerScheduleOptions Options(
        string ownerId,
        FrameworkClock clock = FrameworkClock.RealtimeUnscaled,
        TimerPausePolicy pausePolicy = TimerPausePolicy.RunDuringGameplayPause,
        string? label = null,
        int maxCatchUpDispatchesPerTick = TimerScheduleOptions.DefaultMaxCatchUpDispatchesPerTick)
    {
        return new TimerScheduleOptions(
            ownerId,
            clock,
            pausePolicy,
            label,
            maxCatchUpDispatchesPerTick: maxCatchUpDispatchesPerTick);
    }

    private static void AssertTimerDiagnostic(
        IDiagnosticsService diagnostics,
        string code,
        FrameworkDiagnosticSeverity severity)
    {
        var diagnostic = diagnostics.Recent().Last(record => record.Code == code);
        TestAssert.Equal("GF-TIMER", diagnostic.SystemId);
        TestAssert.Equal(severity, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include remediation actions.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0013"), $"{code} should link ADR-0013.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), $"{code} should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-015"), $"{code} should link GF-TIMER traceability.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), $"{code} should link diagnostics traceability.");
    }

    private static void AssertPlainEventPayload(object evt)
    {
        var type = evt.GetType();
        foreach (var property in type.GetProperties())
        {
            var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            TestAssert.True(
                propertyType.IsPrimitive ||
                propertyType == typeof(string) ||
                propertyType == typeof(TimeSpan) ||
                propertyType == typeof(TimerHandle) ||
                propertyType.IsEnum,
                $"{type.Name}.{property.Name} should remain a plain timer event payload type.");
        }
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private sealed record TimerHarness(
        TimerService Timer,
        DiagnosticsService Diagnostics,
        EventBus Events);
}
