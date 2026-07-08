using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class TimerSchedulerTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "SceneTreeTimer",
        "SceneTree",
        "CreateTimer",
        "Node",
        "Callable",
        "Variant",
        "StringName",
        "Engine.TimeScale"
    ];

    public static void OneShotTimersDispatchOnlyWhenDue()
    {
        var service = CreateService();
        var contexts = new List<TimerCallbackContext>();
        TimerCallback callback = (context, _) =>
        {
            contexts.Add(context);
            return ValueTask.CompletedTask;
        };

        var schedule = service.ScheduleOnce(
            TimeSpan.FromSeconds(1),
            callback,
            new TimerScheduleOptions("timer.test", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));

        var first = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(500));
        TestAssert.Equal(TimerScheduleStatus.Scheduled, schedule.Status);
        TestAssert.Equal(0, contexts.Count);
        TestAssert.Equal(0, first.DispatchCount);
        TestAssert.True(service.TryGetInfo(schedule.Handle, out var beforeDue), "Timer should remain active before due time.");
        TestAssert.Equal(TimeSpan.FromMilliseconds(500), beforeDue.Remaining);

        var second = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(500));
        TestAssert.Equal(1, contexts.Count);
        TestAssert.Equal(1, second.DispatchCount);
        TestAssert.True(!service.TryGetInfo(schedule.Handle, out _), "One-shot timer should be removed after dispatch.");

        _ = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));
        TestAssert.Equal(1, contexts.Count);

        var zeroDelay = service.ScheduleOnce(TimeSpan.Zero, callback, new TimerScheduleOptions("timer.test", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        TestAssert.Equal(TimerScheduleStatus.Scheduled, zeroDelay.Status);
        TestAssert.Equal(1, contexts.Count);
        _ = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);
        TestAssert.Equal(2, contexts.Count);

        var invalid = service.ScheduleOnce(TimeSpan.FromMilliseconds(-1), callback);
        TestAssert.Equal(TimerScheduleStatus.InvalidInterval, invalid.Status);
    }

    public static void RepeatingTimersRespectIntervalCatchUpAndBudget()
    {
        var service = CreateService();
        var dispatches = new List<TimerCallbackContext>();
        TimerCallback callback = (context, _) =>
        {
            dispatches.Add(context);
            return ValueTask.CompletedTask;
        };

        var repeating = service.ScheduleRepeating(
            TimeSpan.FromMilliseconds(200),
            callback,
            new TimerScheduleOptions(
                "timer.repeat",
                FrameworkClock.RealtimeUnscaled,
                TimerPausePolicy.RunDuringGameplayPause,
                maxCatchUpDispatchesPerTick: 1));

        var longFrame = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));
        TestAssert.Equal(TimerScheduleStatus.Scheduled, repeating.Status);
        TestAssert.Equal(1, dispatches.Count);
        TestAssert.Equal(1, longFrame.DispatchCount);
        TestAssert.Equal(1, longFrame.OverdueTimerCount);
        TestAssert.True(service.TryGetInfo(repeating.Handle, out var overdue), "Repeating timer should remain active when catch-up is bounded.");
        TestAssert.Equal(TimeSpan.Zero, overdue.Remaining);

        _ = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);
        TestAssert.Equal(2, dispatches.Count);
        TestAssert.True(dispatches[1].IsCatchUpDispatch, "Second same-overdue repeating callback should report catch-up dispatch.");

        var budgeted = CreateService(maxCallbacksPerTick: 1);
        var order = new List<string>();
        TimerCallback firstCallback = (_, _) =>
        {
            order.Add("first");
            return ValueTask.CompletedTask;
        };
        TimerCallback secondCallback = (_, _) =>
        {
            order.Add("second");
            return ValueTask.CompletedTask;
        };

        _ = budgeted.ScheduleOnce(TimeSpan.Zero, firstCallback, new TimerScheduleOptions("timer.budget", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        _ = budgeted.ScheduleOnce(TimeSpan.Zero, secondCallback, new TimerScheduleOptions("timer.budget", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        var budgetResult = Tick(budgeted, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);

        TestAssert.Equal(1, order.Count);
        TestAssert.Equal(1, budgetResult.DispatchCount);
        TestAssert.True(budgetResult.CallbackBudgetExhausted, "Global callback budget should report exhaustion when due timers remain.");
        TestAssert.Equal(1, budgetResult.OverdueTimerCount);
    }

    public static void NextFrameTimersDispatchOnNextSchedulerTick()
    {
        var service = CreateService();
        var order = new List<string>();
        var options = new TimerScheduleOptions("timer.next", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause);
        TimerCallback nestedCallback = (_, _) =>
        {
            order.Add("nested");
            return ValueTask.CompletedTask;
        };
        TimerCallback callback = (_, _) =>
        {
            order.Add("parent");
            var nested = service.ScheduleNextFrame(nestedCallback, options);
            TestAssert.Equal(TimerScheduleStatus.Scheduled, nested.Status);
            return ValueTask.CompletedTask;
        };

        var result = service.ScheduleNextFrame(callback, options);

        TestAssert.Equal(TimerScheduleStatus.Scheduled, result.Status);
        TestAssert.Equal(0, order.Count);
        var firstTick = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);
        TestAssert.Equal("parent", string.Join(",", order));
        TestAssert.Equal(1, firstTick.DispatchCount);

        var secondTick = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.Zero);
        TestAssert.Equal("parent,nested", string.Join(",", order));
        TestAssert.Equal(1, secondTick.DispatchCount);
    }

    public static void CancelledTimersDoNotDispatchAndRepeatedCancellationIsDeterministic()
    {
        var service = CreateService();
        var count = 0;
        TimerCallback callback = (_, _) =>
        {
            count++;
            return ValueTask.CompletedTask;
        };

        var once = service.ScheduleOnce(TimeSpan.FromMilliseconds(1), callback);
        var cancel = service.Cancel(once.Handle);
        var cancelAgain = service.Cancel(once.Handle);
        _ = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromMilliseconds(1));

        TestAssert.Equal(TimerCommandStatus.Applied, cancel.Status);
        TestAssert.Equal(TimerCommandStatus.InvalidHandle, cancelAgain.Status);
        TestAssert.Equal(0, count);
        TestAssert.Equal(TimerCommandStatus.InvalidHandle, service.Cancel(default).Status);

        TimerHandle repeatingHandle = default;
        TimerCallback cancelDuringCallback = (context, _) =>
        {
            count++;
            repeatingHandle = context.Handle;
            var selfCancel = service.Cancel(context.Handle);
            TestAssert.Equal(TimerCommandStatus.Applied, selfCancel.Status);
            return ValueTask.CompletedTask;
        };

        var repeating = service.ScheduleRepeating(TimeSpan.FromMilliseconds(1), cancelDuringCallback);
        _ = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromMilliseconds(1));
        _ = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromMilliseconds(10));

        TestAssert.Equal(repeating.Handle, repeatingHandle);
        TestAssert.Equal(1, count);
        TestAssert.True(!service.TryGetInfo(repeating.Handle, out _), "Repeating timer cancelled during callback should not reschedule.");
    }

    public static void DueTimersDispatchInDeterministicOrder()
    {
        var service = CreateService();
        var order = new List<string>();

        TimerCallback Capture(string value)
        {
            return (_, _) =>
            {
                order.Add(value);
                return ValueTask.CompletedTask;
            };
        }

        _ = service.ScheduleOnce(TimeSpan.FromMilliseconds(200), Capture("late-low"), Options("timer.order", priority: 10));
        _ = service.ScheduleOnce(TimeSpan.FromMilliseconds(100), Capture("early"), Options("timer.order", priority: 100));
        _ = service.ScheduleOnce(TimeSpan.FromMilliseconds(200), Capture("late-high-a"), Options("timer.order", priority: -1));
        _ = service.ScheduleOnce(TimeSpan.FromMilliseconds(200), Capture("late-high-b"), Options("timer.order", priority: -1));

        var result = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromMilliseconds(200));

        TestAssert.Equal(4, result.DispatchCount);
        TestAssert.Equal("early,late-high-a,late-high-b,late-low", string.Join(",", order));
    }

    public static void ClockAndTimeScaleSemanticsAreDeterministic()
    {
        var service = CreateService();
        var callbacks = new List<string>();
        TimerCallback Capture(string value)
        {
            return (_, _) =>
            {
                callbacks.Add(value);
                return ValueTask.CompletedTask;
            };
        }

        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), Capture("gameplay-half"), new TimerScheduleOptions("timer.scale", FrameworkClock.GameplayScaled));
        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), Capture("realtime"), new TimerScheduleOptions("timer.scale", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        var half = service.SetGameplayTimeScale(0.5d, "test");

        var gameplayFirst = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));
        var realtime = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));
        var gameplaySecond = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));

        TestAssert.Equal(TimerCommandStatus.Applied, half.Status);
        TestAssert.Equal(TimeSpan.FromMilliseconds(500), gameplayFirst.EffectiveDelta);
        TestAssert.Equal(0, gameplayFirst.DispatchCount);
        TestAssert.Equal(1, realtime.DispatchCount);
        TestAssert.Equal(1, gameplaySecond.DispatchCount);
        TestAssert.Equal("realtime,gameplay-half", string.Join(",", callbacks));

        var doubleScale = service.SetGameplayTimeScale(2d, "test");
        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), Capture("gameplay-double"), new TimerScheduleOptions("timer.scale", FrameworkClock.GameplayScaled));
        var scaled = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromMilliseconds(500));
        TestAssert.Equal(TimerCommandStatus.Applied, doubleScale.Status);
        TestAssert.Equal(TimeSpan.FromSeconds(1), scaled.EffectiveDelta);
        TestAssert.Equal(1, scaled.DispatchCount);
        TestAssert.True(callbacks.Contains("gameplay-double"), "Gameplay timers should use framework gameplay time scale.");

        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, service.SetGameplayTimeScale(double.NaN).Status);
        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, service.SetGameplayTimeScale(double.PositiveInfinity).Status);
        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, service.SetGameplayTimeScale(-0.1d).Status);
        TestAssert.Equal(TimerCommandStatus.InvalidTimeScale, service.SetGameplayTimeScale(8.1d).Status);
        TestAssert.Equal(2d, service.TimeState.GameplayTimeScale);
    }

    public static void DefaultClockPausePoliciesMatchAdr()
    {
        var gameplayOptions = new TimerScheduleOptions("timer.default", FrameworkClock.GameplayScaled);
        var realtimeOptions = new TimerScheduleOptions("timer.default", FrameworkClock.RealtimeUnscaled);
        var physicsOptions = new TimerScheduleOptions("timer.default", FrameworkClock.PhysicsScaled);
        TestAssert.Equal(TimerPausePolicy.PauseWithGameplay, gameplayOptions.PausePolicy);
        TestAssert.Equal(TimerPausePolicy.RunDuringGameplayPause, realtimeOptions.PausePolicy);
        TestAssert.Equal(TimerPausePolicy.PauseWithGameplay, physicsOptions.PausePolicy);

        var service = CreateService();
        var callbacks = new List<string>();
        TimerCallback Capture(string value)
        {
            return (_, _) =>
            {
                callbacks.Add(value);
                return ValueTask.CompletedTask;
            };
        }

        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), Capture("gameplay"), gameplayOptions);
        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), Capture("realtime"), realtimeOptions);
        _ = service.SetGameplayPaused(true, "test");
        var pausedGameplay = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));
        var pausedRealtime = Tick(service, FrameworkClock.RealtimeUnscaled, TimeSpan.FromSeconds(1));

        TestAssert.Equal(0, pausedGameplay.DispatchCount);
        TestAssert.Equal(1, pausedRealtime.DispatchCount);
        TestAssert.Equal("realtime", string.Join(",", callbacks));

        _ = service.SetGameplayPaused(false, "test");
        var resumedGameplay = Tick(service, FrameworkClock.GameplayScaled, TimeSpan.FromSeconds(1));
        TestAssert.Equal(1, resumedGameplay.DispatchCount);
        TestAssert.Equal("realtime,gameplay", string.Join(",", callbacks));
    }

    public static void TimerSchedulerStaysPureCoreAndLifecycleClean()
    {
        var service = CreateService();
        _ = service.ScheduleOnce(TimeSpan.FromSeconds(1), (_, _) => ValueTask.CompletedTask);
        TestAssert.Equal(1, service.ActiveTimers.Count);
        service.ShutdownAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(0, service.ActiveTimers.Count);
        TestAssert.Equal(1d, service.TimeState.GameplayTimeScale);

        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        foreach (var fileName in new[] { "TimerService.cs", "TimerTickResult.cs" })
        {
            var source = File.ReadAllText(Path.Combine(runtime, fileName));
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{fileName} should not contain forbidden timer scheduler token {token}.");
            }
        }
    }

    private static TimerService CreateService(int maxCallbacksPerTick = TimerService.DefaultMaxTimerCallbacksPerTick)
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var context = new FrameworkContext(registry, diagnostics);
        var service = new TimerService(maxCallbacksPerTick);
        service.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();
        return service;
    }

    private static TimerTickResult Tick(TimerService service, FrameworkClock clock, TimeSpan delta)
    {
        return service.TickAsync(clock, delta, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static TimerScheduleOptions Options(string ownerId, int priority)
    {
        return new TimerScheduleOptions(
            ownerId,
            FrameworkClock.RealtimeUnscaled,
            TimerPausePolicy.RunDuringGameplayPause,
            priority: priority);
    }
}
