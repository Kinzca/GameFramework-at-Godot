using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default camera service backed by adapter-local Godot-native camera hosts.
/// </summary>
public sealed class GodotNativeCameraAdapter : ICameraService
{
    private readonly object _sync = new();
    private readonly HashSet<string> _emittedDiagnosticKeys = new(StringComparer.Ordinal);
    private readonly IGodotNativeCameraHost _host;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private IEventBus? _eventBus;
    private CameraState _state = ConcreteIdleState();

    /// <summary>Creates a Godot-native camera adapter.</summary>
    public GodotNativeCameraAdapter(IGodotNativeCameraHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public string ServiceName => "GF-DEFAULT-CAMERA";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(IEventBus)];

    /// <summary>Gets the adapter-local host name for evidence and diagnostics.</summary>
    public string HostName => _host.HostName;

    /// <inheritdoc />
    public CameraState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    /// <inheritdoc />
    public CameraFallbackStatus FallbackStatus => CameraFallbackStatus.ConcreteAdapter;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus) ? eventBus : null;
        lock (_sync)
        {
            _emittedDiagnosticKeys.Clear();
            _state = ConcreteIdleState();
        }

        if (!_host.IsAvailable)
        {
            EmitDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.camera.godot.host_unavailable",
                "Godot-native camera host unavailable",
                "The Godot-native camera adapter could not access a scene host; camera commands will degrade without blocking Core boot.",
                new Dictionary<string, string>
                {
                    ["host_name"] = _host.HostName,
                    ["service"] = ServiceName
                });
        }

        foreach (var issue in _host.MappingIssues)
        {
            EmitMappingIssue(issue);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _host.ShutdownAsync(cancellationToken).ConfigureAwait(false);
        lock (_sync)
        {
            _state = ConcreteIdleState();
        }
    }

    /// <inheritdoc />
    public async Task<CameraCommandResult> ActivateAsync(
        string cameraKey,
        CameraActivationOptions? options,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey, targetKey: null, "Camera activation was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("activate", cancelled);
            return cancelled;
        }

        if (!CameraKey.TryNormalize(cameraKey, out var normalizedCameraKey))
        {
            var invalid = CameraCommandResult.InvalidCameraKey(cameraKey, ElapsedSince(startedAt));
            EmitInvalidCameraKey(invalid.CameraKey ?? "[redacted]");
            PublishCommandFailed("activate", invalid);
            return invalid;
        }

        if (!_host.IsAvailable)
        {
            var unavailable = CameraCommandResult.AdapterUnavailable(
                normalizedCameraKey,
                targetKey: null,
                "Godot-native camera host is unavailable.",
                ElapsedSince(startedAt));
            EmitHostUnavailable(normalizedCameraKey, targetKey: null, commandName: "activate");
            PublishCommandFailed("activate", unavailable);
            return unavailable;
        }

        var hostResult = await InvokeHostAsync(
                () => _host.ActivateAsync(normalizedCameraKey, options ?? new CameraActivationOptions(), cancellationToken),
                normalizedCameraKey,
                targetKey: null,
                commandName: "activate")
            .ConfigureAwait(false);

        return ApplyHostResult("activate", hostResult, startedAt, CameraMode.Camera);
    }

    /// <inheritdoc />
    public async Task<CameraCommandResult> FollowAsync(
        string targetKey,
        CameraFollowOptions? options,
        CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey, "Camera follow was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("follow", cancelled);
            return cancelled;
        }

        if (!CameraTargetKey.TryNormalize(targetKey, out var normalizedTargetKey))
        {
            var invalid = CameraCommandResult.InvalidTargetKey(targetKey, ElapsedSince(startedAt));
            EmitInvalidTargetKey(invalid.TargetKey ?? "[redacted]");
            PublishCommandFailed("follow", invalid);
            return invalid;
        }

        var activeCameraKey = State.ActiveCameraKey;
        if (string.IsNullOrWhiteSpace(activeCameraKey))
        {
            var noActive = CameraCommandResult.AdapterUnavailable(
                cameraKey: null,
                normalizedTargetKey,
                "Godot-native camera adapter has no active camera to follow from.",
                ElapsedSince(startedAt));
            EmitDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.camera.godot.no_active_camera",
                "Camera follow has no active camera",
                "Activate a camera key before issuing a follow command.",
                new Dictionary<string, string>
                {
                    ["target_key"] = normalizedTargetKey,
                    ["host_name"] = _host.HostName,
                    ["service"] = ServiceName
                });
            PublishCommandFailed("follow", noActive);
            return noActive;
        }

        if (!_host.IsAvailable)
        {
            var unavailable = CameraCommandResult.AdapterUnavailable(
                activeCameraKey,
                normalizedTargetKey,
                "Godot-native camera host is unavailable.",
                ElapsedSince(startedAt));
            EmitHostUnavailable(activeCameraKey, normalizedTargetKey, "follow");
            PublishCommandFailed("follow", unavailable);
            return unavailable;
        }

        var hostResult = await InvokeHostAsync(
                () => _host.FollowAsync(activeCameraKey, normalizedTargetKey, options ?? new CameraFollowOptions(), cancellationToken),
                activeCameraKey,
                normalizedTargetKey,
                "follow")
            .ConfigureAwait(false);

        return ApplyHostResult("follow", hostResult, startedAt, CameraMode.FollowTarget);
    }

    /// <inheritdoc />
    public async Task<CameraCommandResult> MoveToAsync(
        CameraPose pose,
        CameraMoveOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        var startedAt = DateTimeOffset.UtcNow;
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera move was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("move_to", cancelled);
            return cancelled;
        }

        var activeCameraKey = State.ActiveCameraKey;
        if (string.IsNullOrWhiteSpace(activeCameraKey))
        {
            var noActive = CameraCommandResult.AdapterUnavailable(
                cameraKey: null,
                targetKey: null,
                "Godot-native camera adapter has no active camera to move.",
                ElapsedSince(startedAt));
            EmitDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.camera.godot.no_active_camera",
                "Camera move has no active camera",
                "Activate a camera key before issuing a move command.",
                new Dictionary<string, string>
                {
                    ["host_name"] = _host.HostName,
                    ["service"] = ServiceName
                });
            PublishCommandFailed("move_to", noActive);
            return noActive;
        }

        var hostResult = await InvokeHostAsync(
                () => _host.MoveToAsync(activeCameraKey, pose, options ?? new CameraMoveOptions(), cancellationToken),
                activeCameraKey,
                targetKey: null,
                "move_to")
            .ConfigureAwait(false);

        return ApplyHostResult("move_to", hostResult, startedAt, CameraMode.Pose);
    }

    /// <inheritdoc />
    public async Task<CameraCommandResult> ShakeAsync(
        CameraShakeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var startedAt = DateTimeOffset.UtcNow;
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera shake was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("shake", cancelled);
            return cancelled;
        }

        var activeCameraKey = State.ActiveCameraKey;
        if (string.IsNullOrWhiteSpace(activeCameraKey))
        {
            var noActive = CameraCommandResult.AdapterUnavailable(
                cameraKey: null,
                targetKey: null,
                "Godot-native camera adapter has no active camera to shake.",
                ElapsedSince(startedAt));
            EmitDiagnostic(
                FrameworkDiagnosticSeverity.Warning,
                "gf.camera.godot.no_active_camera",
                "Camera shake has no active camera",
                "Activate a camera key before issuing a shake command.",
                new Dictionary<string, string>
                {
                    ["shake_key"] = request.ShakeKey,
                    ["host_name"] = _host.HostName,
                    ["service"] = ServiceName
                });
            PublishCommandFailed("shake", noActive);
            return noActive;
        }

        var hostResult = await InvokeHostAsync(
                () => _host.ShakeAsync(activeCameraKey, request, cancellationToken),
                activeCameraKey,
                targetKey: null,
                "shake")
            .ConfigureAwait(false);

        return ApplyHostResult("shake", hostResult, startedAt, State.Mode);
    }

    /// <inheritdoc />
    public Task<CameraCommandResult> ClearTargetAsync(CancellationToken cancellationToken)
    {
        var startedAt = DateTimeOffset.UtcNow;
        if (cancellationToken.IsCancellationRequested)
        {
            var cancelled = CameraCommandResult.Cancelled(cameraKey: null, targetKey: null, "Camera clear target was cancelled.", TimeSpan.Zero);
            PublishCommandFailed("clear_target", cancelled);
            return Task.FromResult(cancelled);
        }

        CameraState next;
        string? previousTargetKey;
        lock (_sync)
        {
            previousTargetKey = _state.TargetKey;
            next = new CameraState(
                _state.ActiveCameraKey,
                targetKey: null,
                _state.Pose,
                string.IsNullOrWhiteSpace(_state.ActiveCameraKey) ? CameraMode.Idle : CameraMode.Camera,
                CameraTransitionState.Idle,
                CameraFallbackStatus.ConcreteAdapter,
                CameraAdapterKind.Concrete);
            _state = next;
        }

        if (!string.IsNullOrWhiteSpace(previousTargetKey))
        {
            _eventBus?.Publish(new CameraTargetChangedEvent(
                next.ActiveCameraKey,
                previousTargetKey,
                targetKey: null,
                "gf.camera.target_cleared",
                "Camera follow target cleared."));
        }

        return Task.FromResult(CameraCommandResult.Applied(
            next.ActiveCameraKey,
            targetKey: null,
            next.Pose,
            ElapsedSince(startedAt)));
    }

    private CameraCommandResult ApplyHostResult(
        string commandName,
        GodotNativeCameraHostResult hostResult,
        DateTimeOffset startedAt,
        CameraMode successMode)
    {
        ArgumentNullException.ThrowIfNull(hostResult);
        var elapsed = ElapsedSince(startedAt);
        if (hostResult.Succeeded)
        {
            var pose = hostResult.Pose ?? State.Pose;
            CameraState previous;
            CameraState next;
            lock (_sync)
            {
                previous = _state;
                next = new CameraState(
                    hostResult.CameraKey ?? _state.ActiveCameraKey,
                    successMode == CameraMode.FollowTarget ? hostResult.TargetKey : _state.TargetKey,
                    pose,
                    successMode,
                    CameraTransitionState.Idle,
                    CameraFallbackStatus.ConcreteAdapter,
                    CameraAdapterKind.Concrete);
                _state = next;
            }

            if (commandName == "activate" && next.ActiveCameraKey is not null)
            {
                _eventBus?.Publish(new CameraActivatedEvent(next.ActiveCameraKey, next.TargetKey, next.Pose, elapsed));
            }
            else if (commandName == "follow")
            {
                _eventBus?.Publish(new CameraTargetChangedEvent(
                    next.ActiveCameraKey,
                    previous.TargetKey,
                    next.TargetKey,
                    "gf.camera.target_changed",
                    "Camera follow target changed."));
            }

            return CameraCommandResult.Applied(next.ActiveCameraKey, next.TargetKey, next.Pose, elapsed);
        }

        EmitHostFailure(commandName, hostResult);
        var result = ToCameraCommandResult(hostResult, elapsed);
        PublishCommandFailed(commandName, result);
        return result;
    }

    private async Task<GodotNativeCameraHostResult> InvokeHostAsync(
        Func<Task<GodotNativeCameraHostResult>> invoke,
        string? cameraKey,
        string? targetKey,
        string commandName)
    {
        try
        {
            return await invoke().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return GodotNativeCameraHostResult.Failed(
                cameraKey,
                targetKey,
                "gf.camera.godot.host_exception",
                $"Godot-native camera host threw during {commandName}: {ex.GetType().Name}.");
        }
    }

    private CameraCommandResult ToCameraCommandResult(
        GodotNativeCameraHostResult hostResult,
        TimeSpan elapsed)
    {
        return hostResult.Status switch
        {
            GodotNativeCameraHostResultStatus.CameraMissing => CameraCommandResult.AdapterUnavailable(
                hostResult.CameraKey,
                hostResult.TargetKey,
                hostResult.Message,
                elapsed),
            GodotNativeCameraHostResultStatus.TargetMissing => CameraCommandResult.TargetMissing(
                hostResult.TargetKey ?? "[redacted]",
                elapsed),
            GodotNativeCameraHostResultStatus.HostUnavailable => CameraCommandResult.AdapterUnavailable(
                hostResult.CameraKey,
                hostResult.TargetKey,
                hostResult.Message,
                elapsed),
            _ => CameraCommandResult.TransitionFailed(
                hostResult.CameraKey,
                hostResult.TargetKey,
                hostResult.ErrorCode,
                hostResult.Message,
                elapsed)
        };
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

    private void EmitInvalidCameraKey(string cameraKey)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.key.invalid",
            "Godot-native camera key rejected",
            "Camera key is invalid and was not sent to the Godot-native camera host.",
            new Dictionary<string, string>
            {
                ["camera_key"] = cameraKey,
                ["host_name"] = _host.HostName,
                ["service"] = ServiceName
            });
    }

    private void EmitInvalidTargetKey(string targetKey)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.target.invalid",
            "Godot-native camera target key rejected",
            "Camera target key is invalid and was not sent to the Godot-native camera host.",
            new Dictionary<string, string>
            {
                ["target_key"] = targetKey,
                ["host_name"] = _host.HostName,
                ["service"] = ServiceName
            });
    }

    private void EmitHostUnavailable(string? cameraKey, string? targetKey, string commandName)
    {
        var context = CameraDiagnosticContext(cameraKey, targetKey, commandName);
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.camera.godot.host_unavailable",
            "Godot-native camera host unavailable",
            "The Godot-native camera host cannot access the scene camera surface.",
            context);
    }

    private void EmitHostFailure(string commandName, GodotNativeCameraHostResult hostResult)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            hostResult.ErrorCode ?? "gf.camera.godot.host_failed",
            "Godot-native camera host command failed",
            hostResult.Message,
            CameraDiagnosticContext(hostResult.CameraKey, hostResult.TargetKey, commandName));
    }

    private void EmitMappingIssue(GodotNativeCameraHostMappingIssue issue)
    {
        var context = new Dictionary<string, string>
        {
            ["mapping_kind"] = issue.Kind == GodotNativeCameraHostMappingKind.Camera ? "camera" : "target",
            ["mapping_key"] = issue.RawKey,
            ["host_name"] = _host.HostName,
            ["service"] = ServiceName
        };

        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            issue.ErrorCode,
            "Godot-native camera mapping rejected",
            issue.Message,
            context);
    }

    private Dictionary<string, string> CameraDiagnosticContext(string? cameraKey, string? targetKey, string commandName)
    {
        var context = new Dictionary<string, string>
        {
            ["command"] = commandName,
            ["host_name"] = _host.HostName,
            ["service"] = ServiceName
        };

        if (!string.IsNullOrWhiteSpace(cameraKey))
        {
            context["camera_key"] = cameraKey;
        }

        if (!string.IsNullOrWhiteSpace(targetKey))
        {
            context["target_key"] = targetKey;
        }

        return context;
    }

    private void EmitDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        IReadOnlyDictionary<string, string> context)
    {
        var diagnosticKey = code + ":" + string.Join("|", context
            .Where(pair => pair.Key is "camera_key" or "target_key" or "command" or "mapping_kind" or "mapping_key")
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key + "=" + pair.Value));

        lock (_sync)
        {
            if (!_emittedDiagnosticKeys.Add(diagnosticKey))
            {
                return;
            }
        }

        var record = new FrameworkDiagnosticRecord(
            severity,
            code,
            "GF-CAMERA",
            title,
            message,
            CameraDiagnosticActions(code),
            context,
            ["ADR-0009", "ADR-0003", "ADR-0016"],
            ["TR-systems-index-012", "TR-systems-index-017", "TR-systems-index-021", "TR-game-concept-008"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);

        switch (_diagnostics)
        {
            case IDiagnosticsService diagnosticsService:
                diagnosticsService.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                _diagnostics.Warn(code, message);
                break;
        }
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> CameraDiagnosticActions(string code)
    {
        var (label, description) = code switch
        {
            "gf.camera.key.invalid" => (
                "Use stable camera key",
                "Use a lowercase dotted camera key registered by the Project Default camera adapter."),
            "gf.camera.target.invalid" => (
                "Use stable camera target key",
                "Use a lowercase dotted target key registered by gameplay or scene adapter code."),
            "gf.camera.godot.camera_missing" => (
                "Author camera node mapping",
                "Add a Camera2D or Camera3D node to the scene and map it to the requested framework camera key."),
            "gf.camera.godot.target_missing" or "gf.camera.target_missing" => (
                "Author target node mapping",
                "Add a target node mapping for the requested framework target key before issuing follow commands."),
            "gf.camera.godot.no_active_camera" => (
                "Activate camera first",
                "Activate a camera key before follow, move, or shake commands."),
            "gf.camera.godot.host_unavailable" => (
                "Attach camera host",
                "Create the Godot-native camera host from a live scene root before enabling the adapter."),
            "gf.camera.godot.invalid_camera_mapping" or "gf.camera.godot.duplicate_camera_mapping" => (
                "Fix camera mapping",
                "Use unique lowercase dotted camera keys in the Project Default Godot-native camera mapping."),
            "gf.camera.godot.invalid_target_mapping" or "gf.camera.godot.duplicate_target_mapping" => (
                "Fix target mapping",
                "Use unique lowercase dotted target keys in the Project Default Godot-native camera mapping."),
            "gf.camera.godot.invalid_camera_mapping_path" or "gf.camera.godot.invalid_target_mapping_path" => (
                "Fix mapping path",
                "Assign a valid adapter-local Godot NodePath for every Project Default camera or target mapping."),
            _ => (
                "Inspect camera adapter",
                "Inspect the Project Default Godot-native camera adapter mapping and rerun the GF-CAMERA tests.")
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

    private static CameraState ConcreteIdleState()
    {
        return new CameraState(
            activeCameraKey: null,
            targetKey: null,
            CameraPose.Origin,
            CameraMode.Idle,
            CameraTransitionState.Idle,
            CameraFallbackStatus.ConcreteAdapter,
            CameraAdapterKind.Concrete);
    }

    private static TimeSpan ElapsedSince(DateTimeOffset startedAt)
    {
        var elapsed = DateTimeOffset.UtcNow - startedAt;
        return elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }
}
