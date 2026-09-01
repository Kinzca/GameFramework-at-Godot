using GameFrameworkAtGodot.Core;

internal static class GameFrameworkRootBootStateTests
{
    public static void BootControllerStartsInNotBootedAndBootsDeterministically()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var observedStates = new List<FrameworkBootState>();
        FrameworkBootController? controller = null;
        controller = new FrameworkBootController(
            diagnostics,
            _ =>
            {
                observedStates.Add(controller!.BootState);
                return Task.CompletedTask;
            });

        TestAssert.Equal(FrameworkBootState.NotBooted, controller.BootState);

        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, observedStates.Count);
        TestAssert.Equal(FrameworkBootState.Booting, observedStates[0]);
        TestAssert.Equal(FrameworkBootState.Booted, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.booted", FrameworkDiagnosticSeverity.Info);
    }

    public static void BootControllerIgnoresDuplicateBootAfterBooted()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var bootCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            _ =>
            {
                bootCount++;
                return Task.CompletedTask;
            });

        controller.BootAsync().GetAwaiter().GetResult();
        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, bootCount);
        TestAssert.Equal(FrameworkBootState.Booted, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.duplicate_boot", FrameworkDiagnosticSeverity.Warning);
    }

    public static void BootControllerReusesInFlightBootTask()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var releaseBoot = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bootCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            _ =>
            {
                bootCount++;
                return releaseBoot.Task;
            });

        var firstBoot = controller.BootAsync();
        var secondBoot = controller.BootAsync();

        TestAssert.True(ReferenceEquals(firstBoot, secondBoot), "Concurrent boot calls should reuse the in-flight boot task.");
        TestAssert.Equal(1, bootCount);
        TestAssert.Equal(FrameworkBootState.Booting, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.boot_in_progress", FrameworkDiagnosticSeverity.Warning);

        releaseBoot.SetResult();
        firstBoot.GetAwaiter().GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, controller.BootState);
    }

    public static void BootControllerFailureRecordsFailedStateAndDiagnostics()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var bootCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            _ =>
            {
                bootCount++;
                throw new InvalidOperationException("required service missing");
            });

        TestAssert.Throws<InvalidOperationException>(() => controller.BootAsync().GetAwaiter().GetResult());

        TestAssert.Equal(FrameworkBootState.Failed, controller.BootState);
        TestAssert.Equal(1, bootCount);
        AssertDiagnostic(diagnostics, "gf.boot.boot_failed", FrameworkDiagnosticSeverity.Error);

        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, bootCount);
        TestAssert.Equal(FrameworkBootState.Failed, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.boot_after_failed", FrameworkDiagnosticSeverity.Error);
    }

    public static void DiagnosticsBufferDropsOldestRecordsAtCapacity()
    {
        var diagnostics = new BufferedFrameworkDiagnostics(capacity: 2);

        diagnostics.Info("gf.test.first", "first");
        diagnostics.Warn("gf.test.second", "second");
        diagnostics.Error("gf.test.third", "third");

        TestAssert.Equal(2, diagnostics.Records.Count);
        TestAssert.True(!diagnostics.Records.Any(record => record.Code == "gf.test.first"), "Diagnostics buffer should drop the oldest record when full.");
        AssertDiagnostic(diagnostics, "gf.test.second", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(diagnostics, "gf.test.third", FrameworkDiagnosticSeverity.Error);
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new BufferedFrameworkDiagnostics(capacity: 0));
    }

    public static void CancelledBootBeforeStartLeavesStateNotBooted()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var controller = new FrameworkBootController(diagnostics);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        TestAssert.Throws<OperationCanceledException>(() => controller.BootAsync(cancellation.Token).GetAwaiter().GetResult());

        TestAssert.Equal(FrameworkBootState.NotBooted, controller.BootState);
        TestAssert.Equal(0, diagnostics.Records.Count);
    }

    public static void ShutdownBeforeBootAndAfterShutdownIsDeterministic()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownCount = 0;
        FrameworkBootController? controller = null;
        controller = new FrameworkBootController(
            diagnostics,
            shutdownOperation: _ =>
            {
                shutdownCount++;
                TestAssert.Equal(FrameworkBootState.ShuttingDown, controller!.BootState);
                return Task.CompletedTask;
            });

        controller.ShutdownFrameworkAsync().GetAwaiter().GetResult();
        controller.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, shutdownCount);
        TestAssert.Equal(FrameworkBootState.ShutDown, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.shutdown_before_boot", FrameworkDiagnosticSeverity.Warning);
        AssertDiagnostic(diagnostics, "gf.boot.shutdown_after_shutdown", FrameworkDiagnosticSeverity.Warning);
    }

    public static void BootAfterShutdownEmitsDiagnosticWithoutRestarting()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var bootCount = 0;
        var shutdownCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            _ =>
            {
                bootCount++;
                return Task.CompletedTask;
            },
            _ =>
            {
                shutdownCount++;
                return Task.CompletedTask;
            });

        controller.BootAsync().GetAwaiter().GetResult();
        controller.ShutdownFrameworkAsync().GetAwaiter().GetResult();
        controller.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, bootCount);
        TestAssert.Equal(1, shutdownCount);
        TestAssert.Equal(FrameworkBootState.ShutDown, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.boot_after_shutdown", FrameworkDiagnosticSeverity.Error);
    }

    public static void ShutdownAfterFailedBootRunsShutdownStub()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            _ => throw new InvalidOperationException("boot failed"),
            _ =>
            {
                shutdownCount++;
                return Task.CompletedTask;
            });

        TestAssert.Throws<InvalidOperationException>(() => controller.BootAsync().GetAwaiter().GetResult());
        controller.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, shutdownCount);
        TestAssert.Equal(FrameworkBootState.ShutDown, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.shutdown_after_failed", FrameworkDiagnosticSeverity.Warning);
    }

    public static void ShutdownAfterBootRunsStubAndRootKeepsNoRemovalPath()
    {
        var diagnostics = new BufferedFrameworkDiagnostics();
        var shutdownCount = 0;
        var controller = new FrameworkBootController(
            diagnostics,
            shutdownOperation: _ =>
            {
                shutdownCount++;
                return Task.CompletedTask;
            });

        controller.BootAsync().GetAwaiter().GetResult();
        controller.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        TestAssert.Equal(1, shutdownCount);
        TestAssert.Equal(FrameworkBootState.ShutDown, controller.BootState);
        AssertDiagnostic(diagnostics, "gf.boot.shutdown_completed", FrameworkDiagnosticSeverity.Info);

        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "GameFramework.Runtime.Godot", "Runtime", "GameFrameworkRoot.cs"));
        TestAssert.True(!source.Contains("Free(", StringComparison.Ordinal), "GameFrameworkRoot shutdown must not call Free or QueueFree on the Autoload node.");
        TestAssert.True(!source.Contains("QueueFree(", StringComparison.Ordinal), "GameFrameworkRoot shutdown must not queue the Autoload node for deletion.");
    }

    private static void AssertDiagnostic(BufferedFrameworkDiagnostics diagnostics, string code, FrameworkDiagnosticSeverity severity)
    {
        TestAssert.True(
            diagnostics.Records.Any(record => record.Code == code && record.Severity == severity),
            $"Expected diagnostic {code} with severity {severity}.");
    }
}
