namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure C# state machine behind the framework root boot and shutdown contract.
/// </summary>
public sealed class FrameworkBootController
{
    private readonly object _sync = new();
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly Func<CancellationToken, Task> _bootOperation;
    private readonly Func<CancellationToken, Task> _shutdownOperation;
    private FrameworkBootState _bootState = FrameworkBootState.NotBooted;
    private Task? _bootTask;
    private Task? _shutdownTask;

    /// <summary>Creates a boot controller with optional boot and shutdown stubs.</summary>
    public FrameworkBootController(
        IFrameworkDiagnostics diagnostics,
        Func<CancellationToken, Task>? bootOperation = null,
        Func<CancellationToken, Task>? shutdownOperation = null)
    {
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _bootOperation = bootOperation ?? (_ => Task.CompletedTask);
        _shutdownOperation = shutdownOperation ?? (_ => Task.CompletedTask);
    }

    /// <summary>Gets the current deterministic boot state.</summary>
    public FrameworkBootState BootState
    {
        get
        {
            lock (_sync)
            {
                return _bootState;
            }
        }
    }

    /// <summary>Starts bootstrap exactly once or reports a deterministic invalid-state diagnostic.</summary>
    public Task BootAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var operation = PrepareBoot(cancellationToken);
        Emit(operation.Diagnostic);
        return operation.Task;
    }

    /// <summary>Shuts down boot-owned services or stubs without removing the root node.</summary>
    public Task ShutdownFrameworkAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var operation = PrepareShutdown(cancellationToken);
        Emit(operation.Diagnostic);
        return operation.Task;
    }

    private PendingOperation PrepareBoot(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            return _bootState switch
            {
                FrameworkBootState.NotBooted => StartBoot(cancellationToken),
                FrameworkBootState.Booting => BootInProgress(),
                FrameworkBootState.Booted => InvalidBoot(
                    FrameworkDiagnosticSeverity.Warning,
                    "gf.boot.duplicate_boot",
                    "BootAsync was called after bootstrap had already completed.",
                    _bootState,
                    blocksBoot: false),
                FrameworkBootState.Failed => InvalidBoot(
                    FrameworkDiagnosticSeverity.Error,
                    "gf.boot.boot_after_failed",
                    "BootAsync was called after bootstrap had failed.",
                    _bootState,
                    blocksBoot: true),
                FrameworkBootState.ShuttingDown => InvalidBoot(
                    FrameworkDiagnosticSeverity.Error,
                    "gf.boot.boot_during_shutdown",
                    "BootAsync was called while framework shutdown is running.",
                    _bootState,
                    blocksBoot: true),
                FrameworkBootState.ShutDown => InvalidBoot(
                    FrameworkDiagnosticSeverity.Error,
                    "gf.boot.boot_after_shutdown",
                    "BootAsync was called after framework shutdown had completed.",
                    _bootState,
                    blocksBoot: true),
                _ => throw new InvalidOperationException($"Unsupported boot state: {_bootState}")
            };
        }
    }

    private PendingOperation PrepareShutdown(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            return _bootState switch
            {
                FrameworkBootState.NotBooted => StartShutdown(
                    cancellationToken,
                    PendingDiagnostic.Warn(
                        "gf.boot.shutdown_before_boot",
                        "ShutdownFrameworkAsync was called before bootstrap started.")),
                FrameworkBootState.Booting => InvalidShutdown(
                    FrameworkDiagnosticSeverity.Error,
                    "gf.boot.shutdown_while_booting",
                    "ShutdownFrameworkAsync was called while bootstrap is still running.",
                    _bootState),
                FrameworkBootState.Booted => StartShutdown(cancellationToken),
                FrameworkBootState.Failed => StartShutdown(
                    cancellationToken,
                    PendingDiagnostic.Warn(
                        "gf.boot.shutdown_after_failed",
                        "ShutdownFrameworkAsync was called after bootstrap failed.")),
                FrameworkBootState.ShuttingDown => ShutdownInProgress(),
                FrameworkBootState.ShutDown => InvalidShutdown(
                    FrameworkDiagnosticSeverity.Warning,
                    "gf.boot.shutdown_after_shutdown",
                    "ShutdownFrameworkAsync was called after shutdown had already completed.",
                    _bootState),
                _ => throw new InvalidOperationException($"Unsupported boot state: {_bootState}")
            };
        }
    }

    private PendingOperation StartBoot(CancellationToken cancellationToken)
    {
        _bootState = FrameworkBootState.Booting;
        _bootTask = RunBootAsync(cancellationToken);
        return new PendingOperation(_bootTask, null);
    }

    private PendingOperation StartShutdown(CancellationToken cancellationToken, PendingDiagnostic? diagnostic = null)
    {
        _bootState = FrameworkBootState.ShuttingDown;
        _shutdownTask = RunShutdownAsync(cancellationToken);
        return new PendingOperation(_shutdownTask, diagnostic);
    }

    private PendingOperation BootInProgress()
    {
        var diagnostic = PendingDiagnostic.Warn(
            "gf.boot.boot_in_progress",
            "BootAsync was called while bootstrap is already running.",
            new Dictionary<string, string>
            {
                ["boot_state"] = FrameworkBootState.Booting.ToString()
            });
        return new PendingOperation(_bootTask ?? Task.CompletedTask, diagnostic);
    }

    private static PendingOperation InvalidBoot(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        FrameworkBootState bootState,
        bool blocksBoot)
    {
        return new PendingOperation(
            Task.CompletedTask,
            PendingDiagnostic.Create(
                severity,
                code,
                message,
                blocksBoot,
                new Dictionary<string, string>
                {
                    ["boot_state"] = bootState.ToString()
                }));
    }

    private PendingOperation ShutdownInProgress()
    {
        var diagnostic = PendingDiagnostic.Warn(
            "gf.boot.shutdown_in_progress",
            "ShutdownFrameworkAsync was called while shutdown is already running.",
            new Dictionary<string, string>
            {
                ["boot_state"] = FrameworkBootState.ShuttingDown.ToString()
            });
        return new PendingOperation(_shutdownTask ?? Task.CompletedTask, diagnostic);
    }

    private static PendingOperation InvalidShutdown(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message,
        FrameworkBootState bootState)
    {
        return new PendingOperation(
            Task.CompletedTask,
            PendingDiagnostic.Create(
                severity,
                code,
                message,
                blocksBoot: false,
                new Dictionary<string, string>
                {
                    ["boot_state"] = bootState.ToString()
                }));
    }

    private async Task RunBootAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _bootOperation(cancellationToken).ConfigureAwait(false);

            lock (_sync)
            {
                _bootState = FrameworkBootState.Booted;
            }

            FrameworkDiagnosticsEmitter.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Info,
                "gf.boot.booted",
                "Framework bootstrap completed",
                "Framework bootstrap completed.",
                blocksBoot: false,
                context: new Dictionary<string, string>
                {
                    ["boot_state"] = FrameworkBootState.Booted.ToString()
                });
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                _bootState = FrameworkBootState.Failed;
            }

            FrameworkDiagnosticsEmitter.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.boot.boot_failed",
                "Framework bootstrap failed",
                $"Framework bootstrap failed: {ex.GetType().Name}: {ex.Message}",
                blocksBoot: true,
                context: new Dictionary<string, string>
                {
                    ["boot_state"] = FrameworkBootState.Failed.ToString(),
                    ["exception_type"] = ex.GetType().Name,
                    ["exception_message"] = ex.Message
                },
                actions:
                [
                    new FrameworkDiagnosticAction(
                        "Inspect blocking diagnostics",
                        "Read recent GF-BOOT and GF-SERVICES diagnostics to find the first boot-blocking service or dependency failure.",
                        command: null,
                        documentPath: "ccgs-data/project-docs/architecture/adr-0016-diagnostics-and-runtime-debugger-strategy.md")
                ]);
            throw;
        }
    }

    private async Task RunShutdownAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _shutdownOperation(cancellationToken).ConfigureAwait(false);

            lock (_sync)
            {
                _bootState = FrameworkBootState.ShutDown;
            }

            FrameworkDiagnosticsEmitter.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Info,
                "gf.boot.shutdown_completed",
                "Framework shutdown completed",
                "Framework shutdown completed.",
                blocksBoot: false,
                context: new Dictionary<string, string>
                {
                    ["boot_state"] = FrameworkBootState.ShutDown.ToString()
                });
        }
        catch (Exception ex)
        {
            lock (_sync)
            {
                _bootState = FrameworkBootState.Failed;
            }

            FrameworkDiagnosticsEmitter.Emit(
                _diagnostics,
                FrameworkDiagnosticSeverity.Error,
                "gf.boot.shutdown_failed",
                "Framework shutdown failed",
                $"Framework shutdown failed: {ex.GetType().Name}: {ex.Message}",
                blocksBoot: false,
                context: new Dictionary<string, string>
                {
                    ["boot_state"] = FrameworkBootState.Failed.ToString(),
                    ["exception_type"] = ex.GetType().Name,
                    ["exception_message"] = ex.Message
                },
                actions:
                [
                    new FrameworkDiagnosticAction(
                        "Inspect shutdown diagnostics",
                        "Read service shutdown diagnostics and verify each ready service can clean up idempotently.",
                        command: null,
                        documentPath: "ccgs-data/project-docs/architecture/adr-0003-service-registry-and-dependency-lifecycle.md")
                ]);
            throw;
        }
    }

    private void Emit(PendingDiagnostic? diagnostic)
    {
        if (diagnostic is not { } value)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            value.Severity,
            value.Code,
            value.Code,
            value.Message,
            value.BlocksBoot,
            context: value.Context);
    }

    private readonly record struct PendingDiagnostic(
        FrameworkDiagnosticSeverity Severity,
        string Code,
        string Message,
        bool BlocksBoot,
        IReadOnlyDictionary<string, string>? Context)
    {
        public static PendingDiagnostic Create(
            FrameworkDiagnosticSeverity severity,
            string code,
            string message,
            bool blocksBoot = false,
            IReadOnlyDictionary<string, string>? context = null)
        {
            return new PendingDiagnostic(severity, code, message, blocksBoot, context);
        }

        public static PendingDiagnostic Warn(
            string code,
            string message,
            IReadOnlyDictionary<string, string>? context = null)
        {
            return new PendingDiagnostic(FrameworkDiagnosticSeverity.Warning, code, message, BlocksBoot: false, context);
        }

        public static PendingDiagnostic Error(string code, string message)
        {
            return new PendingDiagnostic(FrameworkDiagnosticSeverity.Error, code, message, BlocksBoot: true, Context: null);
        }
    }

    private readonly record struct PendingOperation(Task Task, PendingDiagnostic? Diagnostic);
}
