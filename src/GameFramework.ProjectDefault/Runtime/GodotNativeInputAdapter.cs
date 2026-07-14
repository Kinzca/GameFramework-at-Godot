using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default input adapter backed by Godot-native Input and InputMap reads.
/// </summary>
public sealed class GodotNativeInputAdapter : IInputService, IInputFrameUpdater
{
    private readonly object _sync = new();
    private readonly object _frameUpdateSync = new();
    private readonly HashSet<string> _emittedDiagnosticKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, InputActionState> _snapshot = new(StringComparer.Ordinal);
    private readonly GodotNativeInputActionMap _actionMap;
    private readonly IGodotNativeInputHost _host;
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private ISettingsService? _settingsService;
    private IEventBus? _eventBus;
    private string _activeProfileId;
    private InputDeviceFamily _currentDeviceFamily = InputDeviceFamily.Unknown;
    private long _lastSampledFrameId = -1;
    private long _snapshotVersion;

    /// <summary>Creates a Godot-native input adapter.</summary>
    public GodotNativeInputAdapter(
        GodotNativeInputActionMap actionMap,
        IGodotNativeInputHost host)
    {
        _actionMap = actionMap ?? throw new ArgumentNullException(nameof(actionMap));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _activeProfileId = actionMap.Profile.ProfileId;
    }

    /// <inheritdoc />
    public string ServiceName => "GF-DEFAULT-INPUT";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(ISettingsService), typeof(IEventBus)];

    /// <summary>Gets the adapter-local host name for evidence.</summary>
    public string HostName => _host.HostName;

    /// <summary>Gets the adapter action map.</summary>
    public GodotNativeInputActionMap ActionMap => _actionMap;

    /// <inheritdoc />
    public string ActiveProfileId
    {
        get
        {
            lock (_sync)
            {
                return _activeProfileId;
            }
        }
    }

    /// <inheritdoc />
    public InputDeviceFamily CurrentDeviceFamily
    {
        get
        {
            lock (_sync)
            {
                return _currentDeviceFamily;
            }
        }
    }

    /// <inheritdoc />
    public InputFallbackStatus FallbackStatus => InputFallbackStatus.ConcreteAdapter;

    /// <inheritdoc />
    public long SnapshotVersion
    {
        get
        {
            lock (_sync)
            {
                return _snapshotVersion;
            }
        }
    }

    /// <inheritdoc />
    public long LastUpdatedFrameId
    {
        get
        {
            lock (_sync)
            {
                return _lastSampledFrameId;
            }
        }
    }

    /// <summary>
    /// Returns whether every framework action in the active map resolves to an action installed in the Godot InputMap.
    /// This preflight is side-effect free and is used before Project Default reports the adapter as Ready.
    /// </summary>
    public bool HasAllMappedActions()
    {
        try
        {
            return _actionMap.ActionKeys.All(actionKey =>
                _actionMap.TryGetGodotActionName(actionKey, out var godotActionName) &&
                _host.HasAction(godotActionName));
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _settingsService = context.Services.TryGet<ISettingsService>(out var settingsService)
            ? settingsService
            : null;
        _eventBus = context.Services.TryGet<IEventBus>(out var eventBus)
            ? eventBus
            : null;

        lock (_sync)
        {
            _emittedDiagnosticKeys.Clear();
        }

        LoadActiveProfileFromSettings();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_frameUpdateSync)
        {
            lock (_sync)
            {
                _snapshot.Clear();
                _lastSampledFrameId = -1;
                _snapshotVersion = 0;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Returns the latest engine-frame snapshot without sampling Godot input.
    /// Only <see cref="IInputFrameUpdater.UpdateFrame"/> may advance the snapshot.
    /// </summary>
    public IReadOnlyList<InputActionState> SampleSnapshot()
    {
        lock (_sync)
        {
            return Array.AsReadOnly(_snapshot.Values.OrderBy(state => state.ActionKey, StringComparer.Ordinal).ToArray());
        }
    }

    /// <inheritdoc />
    public InputFrameUpdateResult UpdateFrame(long frameId)
    {
        if (frameId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frameId), "Input frame id cannot be negative.");
        }

        lock (_frameUpdateSync)
        {
            lock (_sync)
            {
                if (frameId == _lastSampledFrameId)
                {
                    return InputFrameUpdateResult.Reused(frameId, _snapshotVersion);
                }

                if (frameId < _lastSampledFrameId)
                {
                    return InputFrameUpdateResult.Rejected(
                        frameId,
                        _snapshotVersion,
                        "gf.input.frame.stale",
                        "Input frame update rejected a stale frame id and preserved the current snapshot.");
                }
            }

            return SampleNewFrame(frameId);
        }
    }

    private InputFrameUpdateResult SampleNewFrame(long frameId)
    {
        var nextSnapshot = new Dictionary<string, InputActionState>(StringComparer.Ordinal);
        var triggeredEvents = new List<InputActionTriggeredEvent>();
        InputDeviceChangedEvent? deviceChangedEvent = null;
        InputDeviceFamily hostDeviceFamily;
        try
        {
            hostDeviceFamily = _host.CurrentDeviceFamily;
        }
        catch (Exception ex)
        {
            EmitFrameSampleFailure(ex);
            return InputFrameUpdateResult.Rejected(
                frameId,
                SnapshotVersion,
                "gf.input.godot.frame_sample_failed",
                "Godot-native input frame sampling failed and preserved the previous snapshot.");
        }

        foreach (var actionKey in _actionMap.ActionKeys)
        {
            var state = SampleAction(actionKey, out var hostReadFailed);
            if (hostReadFailed)
            {
                return InputFrameUpdateResult.Rejected(
                    frameId,
                    SnapshotVersion,
                    "gf.input.godot.frame_sample_failed",
                    "Godot-native input frame sampling failed and preserved the previous snapshot.");
            }

            nextSnapshot[actionKey] = state;
            if (state.Status == InputActionStatus.Available && state.PressedThisFrame)
            {
                triggeredEvents.Add(new InputActionTriggeredEvent(actionKey, hostDeviceFamily, state.Strength));
            }
        }

        lock (_sync)
        {
            if (_currentDeviceFamily != hostDeviceFamily)
            {
                deviceChangedEvent = new InputDeviceChangedEvent(_currentDeviceFamily, hostDeviceFamily);
            }

            _currentDeviceFamily = hostDeviceFamily;
            _snapshot.Clear();
            foreach (var pair in nextSnapshot)
            {
                _snapshot[pair.Key] = pair.Value;
            }

            _lastSampledFrameId = frameId;
            _snapshotVersion++;
        }

        if (deviceChangedEvent is not null)
        {
            _eventBus?.Publish(deviceChangedEvent);
        }

        foreach (var triggeredEvent in triggeredEvents)
        {
            _eventBus?.Publish(triggeredEvent);
        }

        return InputFrameUpdateResult.Updated(frameId, SnapshotVersion);
    }

    /// <inheritdoc />
    public InputActionState GetActionState(string actionKey)
    {
        if (!InputActionKey.TryNormalize(actionKey, out var normalizedActionKey))
        {
            var invalid = InputActionState.InvalidKey(actionKey);
            EmitInvalidActionKey(invalid.ActionKey);
            return invalid;
        }

        lock (_sync)
        {
            if (_snapshot.TryGetValue(normalizedActionKey, out var state))
            {
                return state;
            }
        }

        if (!_actionMap.TryGetGodotActionName(normalizedActionKey, out var godotActionName))
        {
            EmitMappingMissing(normalizedActionKey);
            return MissingActionState(
                normalizedActionKey,
                "gf.input.godot.mapping_missing",
                "Godot-native input adapter has no mapping for this framework action key.");
        }

        EmitActionMissing(normalizedActionKey, godotActionName);
        return MissingActionState(
            normalizedActionKey,
            "gf.input.godot.action_missing",
            "Godot InputMap action is missing for this framework action key.");
    }

    /// <inheritdoc />
    public bool IsActionPressed(string actionKey)
    {
        return GetActionState(actionKey).Pressed;
    }

    /// <inheritdoc />
    public bool WasActionPressedThisFrame(string actionKey)
    {
        return GetActionState(actionKey).PressedThisFrame;
    }

    /// <inheritdoc />
    public bool WasActionReleasedThisFrame(string actionKey)
    {
        return GetActionState(actionKey).ReleasedThisFrame;
    }

    /// <inheritdoc />
    public float GetAxis(string negativeActionKey, string positiveActionKey)
    {
        var negative = GetActionState(negativeActionKey);
        var positive = GetActionState(positiveActionKey);
        return Math.Clamp(positive.Strength - negative.Strength, -1f, 1f);
    }

    /// <inheritdoc />
    public InputVector2 GetVector(
        string leftActionKey,
        string rightActionKey,
        string upActionKey,
        string downActionKey)
    {
        return new InputVector2(
            GetAxis(leftActionKey, rightActionKey),
            GetAxis(downActionKey, upActionKey));
    }

    /// <inheritdoc />
    public bool TryGetPromptGlyphKey(string actionKey, out string glyphKey)
    {
        glyphKey = string.Empty;
        if (!InputActionKey.TryNormalize(actionKey, out var normalizedActionKey))
        {
            EmitInvalidActionKey("[redacted]");
            return false;
        }

        return _actionMap.Profile.PromptGlyphKeys.TryGetValue(normalizedActionKey, out glyphKey!);
    }

    /// <inheritdoc />
    public InputValidationReport ValidateProfile(InputProfileDescriptor profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var report = InputProfileValidation.Validate(profile);
        foreach (var issue in report.Issues)
        {
            EmitProfileIssue(profile.ProfileId, issue);
        }

        return report;
    }

    /// <inheritdoc />
    public Task<InputProfileApplyResult> ApplyProfileAsync(
        string profileId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!InputActionKey.TryNormalize(profileId, out var normalizedProfileId))
        {
            var invalid = InputProfileApplyResult.InvalidProfile(profileId);
            EmitProfileApplyFailure(invalid.ProfileId, invalid.ErrorCode!, invalid.Message);
            return Task.FromResult(invalid);
        }

        if (!string.Equals(normalizedProfileId, _actionMap.Profile.ProfileId, StringComparison.Ordinal))
        {
            var unknown = InputProfileApplyResult.UnknownProfile(normalizedProfileId);
            EmitProfileApplyFailure(normalizedProfileId, unknown.ErrorCode!, unknown.Message);
            return Task.FromResult(unknown);
        }

        var report = InputProfileValidation.Validate(_actionMap.Profile);
        if (!report.Succeeded)
        {
            var failed = new InputProfileApplyResult(
                normalizedProfileId,
                InputProfileApplyStatus.Failed,
                "gf.input.godot.profile_invalid",
                "Godot-native input profile failed Core validation.");
            EmitProfileApplyFailure(normalizedProfileId, failed.ErrorCode!, failed.Message);
            return Task.FromResult(failed);
        }

        string previousProfileId;
        lock (_sync)
        {
            previousProfileId = _activeProfileId;
            _activeProfileId = normalizedProfileId;
        }

        _settingsService?.Set(InputSettingsKeys.ActiveProfileId, normalizedProfileId);
        _eventBus?.Publish(new InputProfileChangedEvent(
            previousProfileId,
            normalizedProfileId,
            InputProfileApplyStatus.Applied));

        return Task.FromResult(new InputProfileApplyResult(
            normalizedProfileId,
            InputProfileApplyStatus.Applied,
            errorCode: null,
            "Godot-native input profile applied."));
    }

    private InputActionState SampleAction(string actionKey, out bool hostReadFailed)
    {
        hostReadFailed = false;
        if (!_actionMap.TryGetGodotActionName(actionKey, out var godotActionName))
        {
            EmitMappingMissing(actionKey);
            return MissingActionState(
                actionKey,
                "gf.input.godot.mapping_missing",
                "Godot-native input adapter has no mapping for this framework action key.");
        }

        bool hasAction;
        try
        {
            hasAction = _host.HasAction(godotActionName);
        }
        catch (Exception ex)
        {
            hostReadFailed = true;
            EmitHostReadFailed(actionKey, godotActionName, ex);
            return MissingActionState(
                actionKey,
                "gf.input.godot.host_failed",
                "Godot-native input host failed while checking this action key.");
        }

        if (!hasAction)
        {
            EmitActionMissing(actionKey, godotActionName);
            return MissingActionState(
                actionKey,
                "gf.input.godot.action_missing",
                "Godot InputMap action is missing for this framework action key.");
        }

        GodotNativeInputHostActionState hostState;
        try
        {
            hostState = _host.ReadAction(godotActionName);
        }
        catch (Exception ex)
        {
            hostReadFailed = true;
            EmitHostReadFailed(actionKey, godotActionName, ex);
            return MissingActionState(
                actionKey,
                "gf.input.godot.host_failed",
                "Godot-native input host failed while reading this action key.");
        }

        var strength = ApplyDeadzone(actionKey, hostState.Strength);
        var pressed = hostState.Pressed && strength > 0f;
        return new InputActionState(
            actionKey,
            pressed,
            pressedThisFrame: hostState.PressedThisFrame && pressed,
            releasedThisFrame: hostState.ReleasedThisFrame,
            strength,
            InputActionStatus.Available,
            errorCode: null,
            "Godot-native input action available.");
    }

    private float ApplyDeadzone(string actionKey, float strength)
    {
        if (_actionMap.Profile.Deadzones.TryGetValue(actionKey, out var deadzone) &&
            strength <= deadzone)
        {
            return 0f;
        }

        return Math.Clamp(strength, 0f, 1f);
    }

    private void LoadActiveProfileFromSettings()
    {
        if (_settingsService is null ||
            !_settingsService.TryGet<string>(InputSettingsKeys.ActiveProfileId, out var savedProfileId))
        {
            SetActiveProfile(_actionMap.Profile.ProfileId);
            _settingsService?.Set(InputSettingsKeys.ActiveProfileId, _actionMap.Profile.ProfileId);
            return;
        }

        if (InputActionKey.TryNormalize(savedProfileId, out var normalizedProfileId) &&
            string.Equals(normalizedProfileId, _actionMap.Profile.ProfileId, StringComparison.Ordinal))
        {
            SetActiveProfile(normalizedProfileId);
            _settingsService.Set(InputSettingsKeys.ActiveProfileId, normalizedProfileId);
            return;
        }

        SetActiveProfile(_actionMap.Profile.ProfileId);
        _settingsService.Set(InputSettingsKeys.ActiveProfileId, _actionMap.Profile.ProfileId);
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.godot.profile.saved_invalid",
            "Saved input profile recovered to Godot-native default",
            "The saved active input profile is invalid or not registered in the Godot-native input adapter.",
            new Dictionary<string, string>
            {
                ["saved_profile_id"] = "[redacted]",
                ["active_profile_id"] = _actionMap.Profile.ProfileId,
                ["setting_key"] = InputSettingsKeys.ActiveProfileId,
                ["service"] = ServiceName
            });
    }

    private void SetActiveProfile(string profileId)
    {
        lock (_sync)
        {
            _activeProfileId = profileId;
        }
    }

    private static InputActionState MissingActionState(
        string actionKey,
        string errorCode,
        string message)
    {
        return new InputActionState(
            actionKey,
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 0f,
            InputActionStatus.FallbackUnavailable,
            errorCode,
            message);
    }

    private void EmitInvalidActionKey(string actionKey)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.action.invalid",
            "Godot-native input action rejected",
            "Input action key is invalid and was not sent to Godot InputMap.",
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["map_id"] = _actionMap.MapId,
                ["service"] = ServiceName
            });
    }

    private void EmitMappingMissing(string actionKey)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.godot.mapping_missing",
            "Godot-native input mapping is missing",
            "The Godot-native input adapter has no adapter-local InputMap action name for this framework action key.",
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["map_id"] = _actionMap.MapId,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            });
    }

    private void EmitActionMissing(string actionKey, string godotActionName)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.godot.action_missing",
            "Godot InputMap action is missing",
            "The adapter-local Godot InputMap action does not exist; input reads degrade without blocking Core boot.",
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["godot_action_name"] = godotActionName,
                ["map_id"] = _actionMap.MapId,
                ["host_name"] = _host.HostName,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            });
    }

    private void EmitHostReadFailed(string actionKey, string godotActionName, Exception exception)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.godot.host_failed",
            "Godot-native input host failed",
            "The Godot-native input host threw while reading an InputMap action: " + exception.GetType().Name + ".",
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["godot_action_name"] = godotActionName,
                ["exception_type"] = exception.GetType().Name,
                ["host_name"] = _host.HostName,
                ["service"] = ServiceName
            });
    }

    private void EmitFrameSampleFailure(Exception exception)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.godot.frame_sample_failed",
            "Godot-native input frame sampling failed",
            "The Godot-native input host threw before the next snapshot could be committed: " + exception.GetType().Name + ".",
            new Dictionary<string, string>
            {
                ["exception_type"] = exception.GetType().Name,
                ["host_name"] = _host.HostName,
                ["service"] = ServiceName
            });
    }

    private void EmitProfileIssue(string profileId, InputValidationIssue issue)
    {
        EmitDiagnostic(
            issue.Severity == InputValidationSeverity.Error
                ? FrameworkDiagnosticSeverity.Warning
                : FrameworkDiagnosticSeverity.Info,
            issue.Code,
            "Godot-native input profile validation issue",
            issue.Message,
            new Dictionary<string, string>
            {
                ["profile_id"] = InputActionKey.TryNormalize(profileId, out var normalizedProfileId)
                    ? normalizedProfileId
                    : "[redacted]",
                ["map_id"] = _actionMap.MapId,
                ["service"] = ServiceName
            });
    }

    private void EmitProfileApplyFailure(string profileId, string code, string message)
    {
        EmitDiagnostic(
            FrameworkDiagnosticSeverity.Warning,
            code,
            "Godot-native input profile apply failed",
            message,
            new Dictionary<string, string>
            {
                ["profile_id"] = profileId,
                ["active_profile_id"] = ActiveProfileId,
                ["map_id"] = _actionMap.MapId,
                ["service"] = ServiceName
            });
    }

    private void EmitDiagnostic(
        FrameworkDiagnosticSeverity severity,
        string code,
        string title,
        string message,
        IReadOnlyDictionary<string, string> context)
    {
        var diagnosticKey = code + ":" + string.Join("|", context
            .Where(pair => pair.Key is "action_key" or "profile_id" or "godot_action_name")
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
            "GF-INPUT",
            title,
            message,
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Inspect Godot InputMap",
                    "Verify Project Default input action names are installed or keep this adapter disabled until input is needed.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0011-input-contract-and-default-adapter-strategy.md")
            ],
            context,
            relatedAdrIds: ["ADR-0011", "ADR-0003", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-011", "TR-systems-index-021", "TR-game-concept-008"],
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
}
