namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback camera service that preserves boot when no concrete adapter is installed.
/// </summary>
public sealed class FallbackCameraService : ICameraService
{
    private readonly object _diagnosticSync = new();
    private readonly HashSet<string> _emittedDiagnosticCodes = new(StringComparer.Ordinal);
    private readonly object _stateSync = new();
    private CameraState _state = CameraState.Fallback();
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;

    /// <inheritdoc />
    public string ServiceName => "GF-CAMERA";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus)];

    /// <inheritdoc />
    public CameraState State
    {
        get
        {
            lock (_stateSync)
            {
                return _state;
            }
        }
    }

    /// <inheritdoc />
    public CameraFallbackStatus FallbackStatus => CameraFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus) ? eventBus : null;
        lock (_diagnosticSync)
        {
            _emittedDiagnosticCodes.Clear();
        }

        lock (_stateSync)
        {
            _state = CameraState.Fallback();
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
    public Task<CameraCommandResult> ActivateAsync(
        string cameraKey,
        CameraActivationOptions? options,
        CancellationToken cancellationToken)
    {
        _ = options;

        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey, targetKey: null, "Camera activation was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("activate", cancelled);
            return Task.FromResult(cancelled);
        }

        if (!CameraKey.TryNormalize(cameraKey, out var normalizedKey))
        {
            var invalid = CameraCommandResult.InvalidCameraKey(cameraKey, TimeSpan.Zero);
            EmitInvalidKey(invalid.CameraKey ?? "[redacted]", "Camera activation rejected", invalid.Message);
            PublishCommandFailed("activate", invalid);
            return Task.FromResult(invalid);
        }

        var result = CameraCommandResult.FallbackUnavailableForCamera(normalizedKey, TimeSpan.Zero);
        EmitAdapterUnavailable(
            new Dictionary<string, string>
            {
                ["camera_key"] = result.CameraKey ?? normalizedKey,
                ["command"] = "activate",
                ["service"] = ServiceName
            },
            "Camera activation fallback no-op",
            result.Message);
        PublishCommandFailed("activate", result);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<CameraCommandResult> FollowAsync(
        string targetKey,
        CameraFollowOptions? options,
        CancellationToken cancellationToken)
    {
        _ = options;

        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey, "Camera follow was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("follow", cancelled);
            return Task.FromResult(cancelled);
        }

        if (!CameraTargetKey.TryNormalize(targetKey, out var normalizedKey))
        {
            var invalid = CameraCommandResult.InvalidTargetKey(targetKey, TimeSpan.Zero);
            EmitInvalidTargetKey(invalid.TargetKey ?? "[redacted]", "Camera follow rejected", invalid.Message);
            PublishCommandFailed("follow", invalid);
            return Task.FromResult(invalid);
        }

        var result = CameraCommandResult.FallbackUnavailableForTarget(normalizedKey, TimeSpan.Zero);
        EmitAdapterUnavailable(
            new Dictionary<string, string>
            {
                ["target_key"] = result.TargetKey ?? normalizedKey,
                ["command"] = "follow",
                ["service"] = ServiceName
            },
            "Camera follow fallback no-op",
            result.Message);
        PublishCommandFailed("follow", result);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<CameraCommandResult> MoveToAsync(
        CameraPose pose,
        CameraMoveOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        _ = options;

        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera move was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("move_to", cancelled);
            return Task.FromResult(cancelled);
        }

        var result = CameraCommandResult.FallbackUnavailableForPose(pose, TimeSpan.Zero);
        EmitAdapterUnavailable(
            new Dictionary<string, string>
            {
                ["command"] = "move_to",
                ["service"] = ServiceName
            },
            "Camera move fallback no-op",
            result.Message);
        PublishCommandFailed("move_to", result);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<CameraCommandResult> ShakeAsync(
        CameraShakeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera shake was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("shake", cancelled);
            return Task.FromResult(cancelled);
        }

        var result = CameraCommandResult.FallbackUnavailable(TimeSpan.Zero);
        EmitAdapterUnavailable(
            new Dictionary<string, string>
            {
                ["shake_key"] = request.ShakeKey,
                ["command"] = "shake",
                ["service"] = ServiceName
            },
            "Camera shake fallback no-op",
            result.Message);
        PublishCommandFailed("shake", result);
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task<CameraCommandResult> ClearTargetAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera clear target was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("clear_target", cancelled);
            return Task.FromResult(cancelled);
        }

        var result = CameraCommandResult.FallbackUnavailable(TimeSpan.Zero);
        EmitAdapterUnavailable(
            new Dictionary<string, string>
            {
                ["command"] = "clear_target",
                ["service"] = ServiceName
            },
            "Camera clear target fallback no-op",
            result.Message);
        PublishCommandFailed("clear_target", result);
        return Task.FromResult(result);
    }

    private void PublishCommandFailed(string commandName, CameraCommandResult result)
    {
        if (_eventBus is null || result.Succeeded || result.ErrorCode is null)
        {
            return;
        }

        _eventBus.Publish(new CameraCommandFailedEvent(
            commandName,
            result.CameraKey,
            result.TargetKey,
            result.Status,
            result.ErrorCode,
            result.Message,
            CameraDiagnosticActions(result.ErrorCode),
            result.Elapsed));
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> CameraDiagnosticActions(string errorCode)
    {
        var (label, description) = errorCode switch
        {
            "gf.camera.key.invalid" or "gf.camera.target.invalid" => (
                "Use stable camera identifiers",
                "Use lowercase dotted camera or target keys and avoid raw paths, scene node paths, and middleware object names."),
            "gf.camera.target_missing" => (
                "Register camera target",
                "Register the target key before issuing follow commands, or delay the command until the target exists."),
            "gf.camera.transition_failed" => (
                "Inspect camera transition adapter",
                "Check the active camera adapter transition implementation and keep failure details in plain diagnostics."),
            "gf.camera.cancelled" => (
                "Retry camera command",
                "The command was cancelled before completion; retry from the caller if the camera state is still desired."),
            _ => (
                "Register camera adapter",
                "Register a Project Default or Optional camera adapter before gameplay needs live camera movement.")
        };

        return
        [
            new FrameworkDiagnosticAction(
                label,
                description,
                command: null,
                documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
        ];
    }

    private void EmitInvalidKey(string cameraKey, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.key.invalid",
            title,
            message,
            new Dictionary<string, string>
            {
                ["camera_key"] = cameraKey,
                ["service"] = ServiceName
            },
            "Use stable camera keys",
            "Pass lowercase dotted camera keys registered by the active camera adapter or resource catalog.");
    }

    private void EmitInvalidTargetKey(string targetKey, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.target.invalid",
            title,
            message,
            new Dictionary<string, string>
            {
                ["target_key"] = targetKey,
                ["service"] = ServiceName
            },
            "Use stable target keys",
            "Pass lowercase dotted target keys registered by gameplay or scene adapter code.");
    }

    private void EmitAdapterUnavailable(
        IReadOnlyDictionary<string, string> context,
        string title,
        string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.adapter.unavailable",
            title,
            message,
            context,
            "Register camera adapter",
            "Register a Project Default or Optional camera adapter before gameplay needs live camera movement.");
    }

    private void Emit(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        IReadOnlyDictionary<string, string> context,
        string actionLabel,
        string actionDescription)
    {
        if (!ShouldEmitDiagnostic(code))
        {
            return;
        }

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
                    actionLabel,
                    actionDescription,
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0009-ui-audio-camera-adapter-contracts.md")
            ],
            relatedAdrIds: ["ADR-0009", "ADR-0002", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-012", "TR-systems-index-017", "TR-game-concept-003", "TR-game-concept-008"]);
    }

    private bool ShouldEmitDiagnostic(string code)
    {
        lock (_diagnosticSync)
        {
            return _emittedDiagnosticCodes.Add(code);
        }
    }
}
