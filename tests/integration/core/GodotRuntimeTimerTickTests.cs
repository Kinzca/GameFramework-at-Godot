using GameFrameworkAtGodot.Core;
using TimerCallback = GameFrameworkAtGodot.Core.TimerCallback;

internal static class GodotRuntimeTimerTickTests
{
    private static readonly string[] ForbiddenTimerContractTokens =
    [
        "using Godot",
        "SceneTreeTimer",
        "SceneTree",
        "Node",
        "Callable",
        "Variant",
        "StringName",
        "Engine.TimeScale"
    ];

    public static void ProcessTickAdvancesRealtimeAndGameplayClocksAfterBoot()
    {
        var runtime = CreateRuntime();
        runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var timer = runtime.GetService<ITimerService>();
        var callbacks = new List<string>();

        _ = timer.ScheduleOnce(
            TimeSpan.FromSeconds(1),
            Capture(callbacks, "realtime"),
            new TimerScheduleOptions("timer.runtime.process", FrameworkClock.RealtimeUnscaled, TimerPausePolicy.RunDuringGameplayPause));
        _ = timer.ScheduleOnce(
            TimeSpan.FromSeconds(1),
            Capture(callbacks, "gameplay"),
            new TimerScheduleOptions("timer.runtime.process", FrameworkClock.GameplayScaled, TimerPausePolicy.PauseWithGameplay));

        runtime.TickProcessTimersAsync(TimeSpan.FromMilliseconds(500), CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(0, callbacks.Count);

        runtime.TickProcessTimersAsync(TimeSpan.FromMilliseconds(500), CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(TimerFallbackStatus.ConcreteScheduler, timer.FallbackStatus);
        TestAssert.Equal("realtime,gameplay", string.Join(",", callbacks));
        TestAssert.Equal(0, timer.ActiveTimers.Count);
    }

    public static void PhysicsTickAdvancesOnlyPhysicsClock()
    {
        var runtime = CreateRuntime();
        runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var timer = runtime.GetService<ITimerService>();
        var callbacks = new List<string>();

        _ = timer.ScheduleOnce(
            TimeSpan.FromSeconds(1),
            Capture(callbacks, "physics"),
            new TimerScheduleOptions("timer.runtime.physics", FrameworkClock.PhysicsScaled));
        _ = timer.ScheduleOnce(
            TimeSpan.FromSeconds(1),
            Capture(callbacks, "gameplay"),
            new TimerScheduleOptions("timer.runtime.physics", FrameworkClock.GameplayScaled));

        runtime.TickProcessTimersAsync(TimeSpan.FromSeconds(1), CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal("gameplay", string.Join(",", callbacks));
        TestAssert.True(
            timer.TryGetInfo(timer.ActiveTimers.Single().Handle, out var physicsTimer) &&
            physicsTimer.Clock == FrameworkClock.PhysicsScaled,
            "Process ticks should not advance physics-only timers.");

        var physicsTick = runtime.TickPhysicsTimersAsync(TimeSpan.FromSeconds(1), CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(1, physicsTick.DispatchCount);
        TestAssert.Equal("gameplay,physics", string.Join(",", callbacks));
        TestAssert.Equal(0, timer.ActiveTimers.Count);
    }

    public static void RuntimeTicksSkipBeforeBootFailedBootAndAfterShutdown()
    {
        var timer = new TimerService();
        var runtime = CreateRuntime(timer);
        var callbacks = new List<string>();
        _ = timer.ScheduleOnce(TimeSpan.Zero, Capture(callbacks, "before-boot"));

        runtime.TickProcessTimersAsync(TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(0, callbacks.Count);

        runtime.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        runtime.TickProcessTimersAsync(TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal("before-boot", string.Join(",", callbacks));

        _ = timer.ScheduleOnce(TimeSpan.Zero, Capture(callbacks, "after-shutdown"));
        runtime.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
        runtime.TickProcessTimersAsync(TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();
        _ = runtime.TickPhysicsTimersAsync(TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal("before-boot", string.Join(",", callbacks));

        var failedTimer = new TimerService();
        var failedRegistry = new ServiceRegistry();
        var failedRuntime = new FrameworkRootRuntime(
            new FrameworkContext(failedRegistry, new BufferedFrameworkDiagnostics()),
            timerService: failedTimer);
        failedRegistry.Register<IFailingTimerBootProbe>(
            new FailingTimerBootProbe(),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        var failedCallbacks = new List<string>();
        _ = failedTimer.ScheduleOnce(TimeSpan.Zero, Capture(failedCallbacks, "failed-boot"));

        TestAssert.Throws<InvalidOperationException>(() => failedRuntime.BootAsync(CancellationToken.None).GetAwaiter().GetResult());
        failedRuntime.TickProcessTimersAsync(TimeSpan.Zero, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Failed, failedRuntime.BootState);
        TestAssert.Equal(0, failedCallbacks.Count);
    }

    public static void GameFrameworkRootDrivesTimerTicksWithoutHotPathRegistryLookup()
    {
        var source = ReadRuntimeSource("GameFrameworkRoot.cs");
        var runtimeSource = ReadRuntimeSource("FrameworkRootRuntime.cs");
        var processBody = ExtractMethodBody(source, "public override void _Process");
        var physicsBody = ExtractMethodBody(source, "public override void _PhysicsProcess");
        var dispatchGateBody = ExtractMethodBody(runtimeSource, "private bool CanDispatchRuntimeTimerTicks");

        TestAssert.True(source.Contains("ProcessMode = ProcessModeEnum.Always;", StringComparison.Ordinal), "GameFrameworkRoot should configure pause-safe process mode.");
        TestAssert.True(source.Contains("SetProcess(true);", StringComparison.Ordinal), "GameFrameworkRoot should explicitly enable process ticking.");
        TestAssert.True(source.Contains("SetPhysicsProcess(true);", StringComparison.Ordinal), "GameFrameworkRoot should explicitly enable physics ticking.");
        TestAssert.True(processBody.Contains("CompleteProcessTimerTickAsync", StringComparison.Ordinal), "_Process should drive the process timer bridge.");
        TestAssert.True(physicsBody.Contains("CompletePhysicsTimerTickAsync", StringComparison.Ordinal), "_PhysicsProcess should drive the physics timer bridge.");
        TestAssert.True(!processBody.Contains("GetService", StringComparison.Ordinal), "_Process must not resolve services every frame.");
        TestAssert.True(!processBody.Contains("TryGetService", StringComparison.Ordinal), "_Process must not query services every frame.");
        TestAssert.True(!physicsBody.Contains("GetService", StringComparison.Ordinal), "_PhysicsProcess must not resolve services every frame.");
        TestAssert.True(!physicsBody.Contains("TryGetService", StringComparison.Ordinal), "_PhysicsProcess must not query services every frame.");
        TestAssert.True(!dispatchGateBody.Contains("Descriptors", StringComparison.Ordinal), "Runtime timer dispatch gate must not scan registry descriptors every frame.");
        TestAssert.True(!dispatchGateBody.Contains("Get<", StringComparison.Ordinal), "Runtime timer dispatch gate must not resolve services every frame.");
    }

    public static void PublicTimerContractsRemainGodotFree()
    {
        foreach (var fileName in new[]
        {
            "ITimerService.cs",
            "FrameworkClock.cs",
            "TimerTickResult.cs",
            "TimerService.cs",
            "FallbackTimerService.cs"
        })
        {
            var source = ReadRuntimeSource(fileName);
            foreach (var token in ForbiddenTimerContractTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{fileName} should not leak Godot timer or node token {token}.");
            }
        }
    }

    private static TimerCallback Capture(ICollection<string> callbacks, string value)
    {
        return (_, _) =>
        {
            callbacks.Add(value);
            return ValueTask.CompletedTask;
        };
    }

    private static FrameworkRootRuntime CreateRuntime(ITimerService? timerService = null)
    {
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            timerService: timerService);
    }

    private static string ReadRuntimeSource(string fileName)
    {
        var module = fileName.Equals("GameFrameworkRoot.cs", StringComparison.Ordinal)
            ? "GameFramework.Runtime.Godot"
            : "GameFramework.Runtime.Core";
        var path = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "src",
            module,
            "Runtime",
            fileName);
        TestAssert.True(File.Exists(path), "Expected runtime source file to exist: " + fileName);
        return File.ReadAllText(path);
    }

    private static string ExtractMethodBody(string source, string signature)
    {
        var signatureIndex = source.IndexOf(signature, StringComparison.Ordinal);
        TestAssert.True(signatureIndex >= 0, "Expected method signature in source: " + signature);
        var openBrace = source.IndexOf('{', signatureIndex);
        TestAssert.True(openBrace >= 0, "Expected method open brace for: " + signature);
        var depth = 0;
        for (var index = openBrace; index < source.Length; index++)
        {
            if (source[index] == '{')
            {
                depth++;
            }
            else if (source[index] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return source[openBrace..(index + 1)];
                }
            }
        }

        throw new InvalidOperationException("Method body was not closed: " + signature);
    }

    private interface IFailingTimerBootProbe : IFrameworkService
    {
    }

    private sealed class FailingTimerBootProbe : IFailingTimerBootProbe
    {
        public string ServiceName => "GF-TIMER-BOOT-FAILURE-PROBE";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            _ = context;
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("timer boot probe failure");
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
