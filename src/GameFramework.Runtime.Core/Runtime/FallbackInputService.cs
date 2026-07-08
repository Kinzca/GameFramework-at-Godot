namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core fallback input service that preserves boot when no concrete adapter is installed.
/// </summary>
public sealed class FallbackInputService : IInputService
{
    private static readonly IReadOnlySet<string> KnownProfileIds = new HashSet<string>(StringComparer.Ordinal)
    {
        InputSettingsKeys.DefaultProfileId
    };

    private readonly object _diagnosticSync = new();
    private readonly HashSet<string> _emittedDiagnosticCodes = new(StringComparer.Ordinal);
    private readonly object _stateSync = new();
    private IFrameworkDiagnostics _diagnostics = new NoOpFrameworkDiagnostics();
    private ISettingsService? _settingsService;
    private string _activeProfileId = InputSettingsKeys.DefaultProfileId;

    /// <inheritdoc />
    public string ServiceName => "GF-INPUT";

    /// <inheritdoc />
    public IReadOnlyList<Type> RequiredServices => [typeof(IDiagnosticsService)];

    /// <inheritdoc />
    public IReadOnlyList<Type> OptionalServices => [typeof(ISettingsService)];

    /// <inheritdoc />
    public string ActiveProfileId
    {
        get
        {
            lock (_stateSync)
            {
                return _activeProfileId;
            }
        }
    }

    /// <inheritdoc />
    public InputDeviceFamily CurrentDeviceFamily => InputDeviceFamily.Unknown;

    /// <inheritdoc />
    public InputFallbackStatus FallbackStatus => InputFallbackStatus.FallbackActive;

    /// <inheritdoc />
    public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        _diagnostics = context.Diagnostics;
        _settingsService = context.Services.TryGet<ISettingsService>(out var settings) ? settings : null;
        lock (_diagnosticSync)
        {
            _emittedDiagnosticCodes.Clear();
        }

        LoadActiveProfileFromSettings();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public InputActionState GetActionState(string actionKey)
    {
        if (!InputActionKey.TryNormalize(actionKey, out var normalizedKey))
        {
            var invalid = InputActionState.InvalidKey(actionKey);
            EmitInvalidActionKey(invalid.ActionKey, "Input action rejected", invalid.Message);
            return invalid;
        }

        var fallback = InputActionState.FallbackUnavailable(normalizedKey);
        EmitAdapterUnavailable(normalizedKey, "Input action fallback no-op", fallback.Message);
        return fallback;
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
        return positive.Strength - negative.Strength;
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
        if (!InputActionKey.TryNormalize(actionKey, out var normalizedKey))
        {
            EmitInvalidActionKey("[redacted]", "Input prompt glyph rejected", "Input action key is invalid.");
            return false;
        }

        EmitPromptGlyphUnavailable(normalizedKey);
        return false;
    }

    /// <inheritdoc />
    public InputValidationReport ValidateProfile(InputProfileDescriptor profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var report = InputProfileValidation.Validate(profile);
        foreach (var issue in report.Issues)
        {
            EmitProfileValidationIssue(profile.ProfileId, issue);
        }

        return report;
    }

    /// <inheritdoc />
    public Task<InputProfileApplyResult> ApplyProfileAsync(string profileId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!InputActionKey.TryNormalize(profileId, out var normalizedProfileId))
        {
            var invalid = InputProfileApplyResult.InvalidProfile(profileId);
            EmitInvalidProfile(invalid.ProfileId, "Input profile rejected", invalid.Message);
            return Task.FromResult(invalid);
        }

        if (!KnownProfileIds.Contains(normalizedProfileId))
        {
            var unknown = InputProfileApplyResult.UnknownProfile(normalizedProfileId);
            EmitUnknownProfile(normalizedProfileId, "Input profile is not registered", unknown.Message);
            return Task.FromResult(unknown);
        }

        SetActiveProfile(normalizedProfileId);
        _settingsService?.Set(InputSettingsKeys.ActiveProfileId, normalizedProfileId);

        var fallback = InputProfileApplyResult.Fallback(normalizedProfileId);
        EmitProfileFallback(normalizedProfileId, "Input profile apply fallback", fallback.Message);
        return Task.FromResult(fallback);
    }

    private void LoadActiveProfileFromSettings()
    {
        if (_settingsService is null)
        {
            SetActiveProfile(InputSettingsKeys.DefaultProfileId);
            return;
        }

        if (!_settingsService.TryGet<string>(InputSettingsKeys.ActiveProfileId, out var savedProfileId))
        {
            SetActiveProfile(InputSettingsKeys.DefaultProfileId);
            _settingsService.Set(InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);
            return;
        }

        if (InputActionKey.TryNormalize(savedProfileId, out var normalizedProfileId) &&
            KnownProfileIds.Contains(normalizedProfileId))
        {
            SetActiveProfile(normalizedProfileId);
            _settingsService.Set(InputSettingsKeys.ActiveProfileId, normalizedProfileId);
            return;
        }

        SetActiveProfile(InputSettingsKeys.DefaultProfileId);
        _settingsService.Set(InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);
        EmitSavedProfileRecovered(savedProfileId);
    }

    private void SetActiveProfile(string profileId)
    {
        lock (_stateSync)
        {
            _activeProfileId = profileId;
        }
    }

    private void EmitInvalidActionKey(string actionKey, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.action.invalid",
            title,
            message,
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["service"] = ServiceName
            },
            "Use stable action keys",
            "Pass lowercase dotted framework action keys such as default.confirm or default.move.x.");
    }

    private void EmitAdapterUnavailable(string actionKey, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.adapter.unavailable",
            title,
            message,
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            },
            "Register input adapter",
            "Register a Project Default or Optional input adapter before gameplay or UI needs live input.");
    }

    private void EmitPromptGlyphUnavailable(string actionKey)
    {
        Emit(
            FrameworkDiagnosticSeverity.Info,
            "gf.input.glyph.unavailable",
            "Input prompt glyph fallback no-op",
            "No concrete input adapter is registered to provide prompt glyph metadata.",
            new Dictionary<string, string>
            {
                ["action_key"] = actionKey,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            },
            "Register prompt glyph provider",
            "Register a concrete input adapter or profile that maps framework action keys to prompt glyph keys.");
    }

    private void EmitInvalidProfile(string profileId, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.profile.invalid",
            title,
            message,
            new Dictionary<string, string>
            {
                ["profile_id"] = profileId,
                ["service"] = ServiceName
            },
            "Use stable profile ids",
            "Pass lowercase dotted input profile ids and keep profile validation in Core-owned plain models.");
    }

    private void EmitUnknownProfile(string profileId, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.profile.unknown",
            title,
            message,
            new Dictionary<string, string>
            {
                ["profile_id"] = profileId,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            },
            "Use registered profile",
            "Apply a registered profile id or let the fallback profile remain active.");
    }

    private void EmitSavedProfileRecovered(string savedProfileId)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.profile.saved_invalid",
            "Saved input profile recovered to fallback",
            "The saved active input profile is invalid or unknown; Core recovered to the deterministic fallback profile.",
            new Dictionary<string, string>
            {
                ["saved_profile_id"] = InputActionKey.TryNormalize(savedProfileId, out var normalized) &&
                                      KnownProfileIds.Contains(normalized)
                    ? normalized
                    : "[redacted]",
                ["active_profile_id"] = ActiveProfileId,
                ["setting_key"] = InputSettingsKeys.ActiveProfileId,
                ["service"] = ServiceName
            },
            "Fix saved input profile",
            "Persist a registered lowercase dotted profile id through GF-SETTINGS.");
    }

    private void EmitProfileValidationIssue(string profileId, InputValidationIssue issue)
    {
        Emit(
            issue.Severity == InputValidationSeverity.Error
                ? FrameworkDiagnosticSeverity.Warning
                : FrameworkDiagnosticSeverity.Info,
            issue.Code,
            "Input profile validation issue",
            issue.Message,
            new Dictionary<string, string>
            {
                ["profile_id"] = InputActionKey.TryNormalize(profileId, out var normalized) ? normalized : "[redacted]",
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            },
            "Fix input profile",
            "Use lowercase dotted action/profile keys, valid deadzones, and plain adapter-neutral profile payloads.");
    }

    private void EmitProfileFallback(string profileId, string title, string message)
    {
        Emit(
            FrameworkDiagnosticSeverity.Warning,
            "gf.input.profile.fallback",
            title,
            message,
            new Dictionary<string, string>
            {
                ["profile_id"] = profileId,
                ["active_profile_id"] = ActiveProfileId,
                ["service"] = ServiceName
            },
            "Register profile-capable input adapter",
            "Register a Project Default or Optional input adapter before applying runtime input profiles.");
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
                    documentPath: "ccgs-data/project-docs/architecture/adr-0011-input-contract-and-default-adapter-strategy.md")
            ],
            relatedAdrIds: ["ADR-0011", "ADR-0002", "ADR-0008", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-011", "TR-game-concept-003", "TR-game-concept-008"]);
    }

    private bool ShouldEmitDiagnostic(string code)
    {
        lock (_diagnosticSync)
        {
            return _emittedDiagnosticCodes.Add(code);
        }
    }
}
