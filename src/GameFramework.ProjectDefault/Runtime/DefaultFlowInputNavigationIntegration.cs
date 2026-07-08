using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Result status for Default Flow input-driven FairyGUI navigation.
/// </summary>
public enum DefaultFlowInputNavigationStatus
{
    /// <summary>The input navigation route completed.</summary>
    Completed,

    /// <summary>The initial Loading/Home route failed before input navigation could run.</summary>
    StartupFailed,

    /// <summary>The Home to Guide navigation failed.</summary>
    GuideFailed,

    /// <summary>The Guide back to Home navigation failed.</summary>
    BackFailed
}

/// <summary>
/// Trigger source for a Default Flow input navigation action.
/// </summary>
public enum DefaultFlowInputNavigationTrigger
{
    /// <summary>The action was triggered by an available input service action snapshot.</summary>
    InputAction,

    /// <summary>The existing generated UI button/click route was used because live input was unavailable.</summary>
    FallbackButtonRoute
}

/// <summary>
/// Plain record of one input navigation decision.
/// </summary>
public sealed record DefaultFlowInputNavigationActionRecord
{
    /// <summary>Creates an input navigation action record.</summary>
    public DefaultFlowInputNavigationActionRecord(
        string actionKey,
        string sourceRouteId,
        string targetRouteId,
        InputActionStatus inputStatus,
        InputFallbackStatus fallbackStatus,
        bool pressedThisFrame,
        DefaultFlowInputNavigationTrigger trigger,
        bool navigationSucceeded,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRouteId);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetRouteId);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (!Enum.IsDefined(inputStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(inputStatus), "Input status must be defined.");
        }

        if (!Enum.IsDefined(fallbackStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(fallbackStatus), "Fallback status must be defined.");
        }

        if (!Enum.IsDefined(trigger))
        {
            throw new ArgumentOutOfRangeException(nameof(trigger), "Navigation trigger must be defined.");
        }

        ActionKey = InputActionKey.Require(actionKey);
        SourceRouteId = sourceRouteId.Trim();
        TargetRouteId = targetRouteId.Trim();
        InputStatus = inputStatus;
        FallbackStatus = fallbackStatus;
        PressedThisFrame = pressedThisFrame;
        Trigger = trigger;
        NavigationSucceeded = navigationSucceeded;
        Message = message.Trim();
    }

    /// <summary>Gets the stable framework action key.</summary>
    public string ActionKey { get; }

    /// <summary>Gets the source route id.</summary>
    public string SourceRouteId { get; }

    /// <summary>Gets the target route id.</summary>
    public string TargetRouteId { get; }

    /// <summary>Gets the input action read status.</summary>
    public InputActionStatus InputStatus { get; }

    /// <summary>Gets the input service fallback status.</summary>
    public InputFallbackStatus FallbackStatus { get; }

    /// <summary>Gets whether the action was pressed in the active input snapshot.</summary>
    public bool PressedThisFrame { get; }

    /// <summary>Gets how navigation was triggered.</summary>
    public DefaultFlowInputNavigationTrigger Trigger { get; }

    /// <summary>Gets whether navigation succeeded.</summary>
    public bool NavigationSucceeded { get; }

    /// <summary>Gets a readable result message.</summary>
    public string Message { get; }
}

/// <summary>
/// Plain result for Default Flow input-driven FairyGUI navigation evidence.
/// </summary>
public sealed record DefaultFlowInputNavigationResult
{
    /// <summary>Creates an input navigation result.</summary>
    public DefaultFlowInputNavigationResult(
        DefaultFlowInputNavigationStatus status,
        string message,
        IReadOnlyList<string> visualPath,
        IReadOnlyList<DefaultFlowInputNavigationActionRecord> actionRecords,
        string fallbackDecision,
        string? firstFailureStage = null,
        string? firstFailureCode = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Input navigation status must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentNullException.ThrowIfNull(visualPath);
        ArgumentNullException.ThrowIfNull(actionRecords);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackDecision);
        if (status != DefaultFlowInputNavigationStatus.Completed &&
            (string.IsNullOrWhiteSpace(firstFailureStage) || string.IsNullOrWhiteSpace(firstFailureCode)))
        {
            throw new ArgumentException("Failed input navigation results require a first failure stage and code.");
        }

        Status = status;
        Message = message.Trim();
        VisualPath = Array.AsReadOnly(visualPath.ToArray());
        ActionRecords = Array.AsReadOnly(actionRecords.ToArray());
        FallbackDecision = fallbackDecision.Trim();
        FirstFailureStage = string.IsNullOrWhiteSpace(firstFailureStage) ? null : firstFailureStage.Trim();
        FirstFailureCode = string.IsNullOrWhiteSpace(firstFailureCode) ? null : firstFailureCode.Trim();
    }

    /// <summary>Gets whether the route completed.</summary>
    public bool Succeeded => Status == DefaultFlowInputNavigationStatus.Completed;

    /// <summary>Gets the input navigation status.</summary>
    public DefaultFlowInputNavigationStatus Status { get; }

    /// <summary>Gets a readable result message.</summary>
    public string Message { get; }

    /// <summary>Gets the observed visual route.</summary>
    public IReadOnlyList<string> VisualPath { get; }

    /// <summary>Gets the input action records captured for evidence.</summary>
    public IReadOnlyList<DefaultFlowInputNavigationActionRecord> ActionRecords { get; }

    /// <summary>Gets the explicit fallback decision.</summary>
    public string FallbackDecision { get; }

    /// <summary>Gets the first failing route stage, when any.</summary>
    public string? FirstFailureStage { get; }

    /// <summary>Gets the first failure diagnostic code, when any.</summary>
    public string? FirstFailureCode { get; }
}

/// <summary>
/// Bridges framework input actions into the Project Default FairyGUI Home/Guide route.
/// </summary>
public sealed class DefaultFlowInputNavigationIntegration
{
    private readonly FairyGuiUiFormTemplateStackIntegration _templateStack;
    private readonly IInputService? _inputService;
    private readonly IFrameworkDiagnostics _diagnostics;
    private readonly Action<string> _probeSink;

    /// <summary>Creates an input navigation integration.</summary>
    public DefaultFlowInputNavigationIntegration(
        FairyGuiUiFormTemplateStackIntegration templateStack,
        IInputService? inputService,
        IFrameworkDiagnostics? diagnostics = null,
        Action<string>? probeSink = null)
    {
        _templateStack = templateStack ?? throw new ArgumentNullException(nameof(templateStack));
        _inputService = inputService;
        _diagnostics = diagnostics ?? new NoOpFrameworkDiagnostics();
        _probeSink = probeSink ?? Console.WriteLine;
    }

    /// <summary>
    /// Runs Loading/Home, then drives Home to Guide and Guide back to Home through framework input actions.
    /// </summary>
    public async Task<DefaultFlowInputNavigationResult> RunHomeGuideHomeAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var visualPath = new List<string>();
        var actionRecords = new List<DefaultFlowInputNavigationActionRecord>();
        var usedFallback = false;

        var startup = await _templateStack
            .RunAsync(runAutomatedNavigation: false, cancellationToken)
            .ConfigureAwait(false);
        visualPath.AddRange(startup.VisualPath);
        if (!startup.Succeeded)
        {
            return Failed(
                DefaultFlowInputNavigationStatus.StartupFailed,
                startup.FirstFailureStage ?? "Startup",
                startup.FirstFailureCode ?? "gf.input.default_flow.startup_failed",
                startup.Message,
                visualPath,
                actionRecords,
                usedFallback);
        }

        var guide = await NavigateByActionAsync(
            InputDefaultActionKeys.Confirm,
            FairyGuiUiFormTemplateStackIntegration.HomeRouteId,
            FairyGuiUiFormTemplateStackIntegration.GuideRouteId,
            FrameworkHomeBinding.UiKey,
            FrameworkGuideBinding.UiKey,
            () => _templateStack.NavigateHomeToGuideAsync(cancellationToken),
            actionRecords,
            cancellationToken).ConfigureAwait(false);
        usedFallback |= guide.UsedFallback;
        if (!guide.Navigation.Succeeded)
        {
            return Failed(
                DefaultFlowInputNavigationStatus.GuideFailed,
                "Home -> Guide",
                guide.Navigation.ErrorCode ?? "gf.input.default_flow.guide_failed",
                guide.Navigation.Message,
                visualPath,
                actionRecords,
                usedFallback);
        }

        visualPath.Add("Guide");
        var home = await NavigateByActionAsync(
            InputDefaultActionKeys.Cancel,
            FairyGuiUiFormTemplateStackIntegration.GuideRouteId,
            FairyGuiUiFormTemplateStackIntegration.HomeRouteId,
            FrameworkGuideBinding.UiKey,
            FrameworkHomeBinding.UiKey,
            () => _templateStack.NavigateGuideToHomeAsync(cancellationToken),
            actionRecords,
            cancellationToken).ConfigureAwait(false);
        usedFallback |= home.UsedFallback;
        if (!home.Navigation.Succeeded)
        {
            return Failed(
                DefaultFlowInputNavigationStatus.BackFailed,
                "Guide -> Home",
                home.Navigation.ErrorCode ?? "gf.input.default_flow.back_failed",
                home.Navigation.Message,
                visualPath,
                actionRecords,
                usedFallback);
        }

        visualPath.Add("Home");
        EmitRouteCompleted(actionRecords, usedFallback);
        return new DefaultFlowInputNavigationResult(
            DefaultFlowInputNavigationStatus.Completed,
            "Default Flow input navigation completed.",
            visualPath,
            actionRecords,
            FallbackDecision(usedFallback));
    }

    private async Task<NavigationDecision> NavigateByActionAsync(
        string actionKey,
        string sourceRouteId,
        string targetRouteId,
        string sourceUiKey,
        string targetUiKey,
        Func<Task<FairyGuiTemplateUiFormNavigationResult>> navigateAsync,
        List<DefaultFlowInputNavigationActionRecord> actionRecords,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var actionState = ReadActionState(actionKey);
        var fallbackStatus = _inputService?.FallbackStatus ?? InputFallbackStatus.FallbackActive;
        var useFallbackRoute = _inputService is null ||
            fallbackStatus == InputFallbackStatus.FallbackActive ||
            actionState.Status != InputActionStatus.Available;
        var shouldNavigate = actionState.PressedThisFrame || useFallbackRoute;
        var trigger = useFallbackRoute
            ? DefaultFlowInputNavigationTrigger.FallbackButtonRoute
            : DefaultFlowInputNavigationTrigger.InputAction;

        if (!shouldNavigate)
        {
            var ignored = new FairyGuiTemplateUiFormNavigationResult(
                FairyGuiTemplateUiFormNavigationStatus.OpenFailed,
                sourceUiKey,
                targetUiKey,
                "gf.input.default_flow.action_not_triggered",
                $"Input action `{actionKey}` was available but not pressed in the current snapshot.");
            actionRecords.Add(CreateRecord(
                actionKey,
                sourceRouteId,
                targetRouteId,
                actionState,
                fallbackStatus,
                trigger,
                navigationSucceeded: false,
                ignored.Message));
            EmitActionRecord(actionRecords[^1]);
            return new NavigationDecision(ignored, false);
        }

        var navigation = await navigateAsync().ConfigureAwait(false);
        var message = useFallbackRoute
            ? "Input unavailable; existing generated UI route used as fallback."
            : "Input action triggered generated UI route.";
        actionRecords.Add(CreateRecord(
            actionKey,
            sourceRouteId,
            targetRouteId,
            actionState,
            fallbackStatus,
            trigger,
            navigation.Succeeded,
            message));
        EmitActionRecord(actionRecords[^1]);
        return new NavigationDecision(navigation, useFallbackRoute);
    }

    private InputActionState ReadActionState(string actionKey)
    {
        return _inputService?.GetActionState(actionKey) ?? InputActionState.FallbackUnavailable(actionKey);
    }

    private static DefaultFlowInputNavigationActionRecord CreateRecord(
        string actionKey,
        string sourceRouteId,
        string targetRouteId,
        InputActionState actionState,
        InputFallbackStatus fallbackStatus,
        DefaultFlowInputNavigationTrigger trigger,
        bool navigationSucceeded,
        string message)
    {
        return new DefaultFlowInputNavigationActionRecord(
            actionKey,
            sourceRouteId,
            targetRouteId,
            actionState.Status,
            fallbackStatus,
            actionState.PressedThisFrame,
            trigger,
            navigationSucceeded,
            message);
    }

    private DefaultFlowInputNavigationResult Failed(
        DefaultFlowInputNavigationStatus status,
        string stage,
        string errorCode,
        string message,
        IReadOnlyList<string> visualPath,
        IReadOnlyList<DefaultFlowInputNavigationActionRecord> actionRecords,
        bool usedFallback)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            errorCode,
            "Default Flow input navigation failed",
            message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["stage"] = stage,
                ["route"] = "fairygui-uiform-input",
                ["fallback_decision"] = FallbackDecision(usedFallback)
            },
            relatedAdrIds: ["ADR-0011", "ADR-0005", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-021", "TR-game-concept-004", "TR-game-concept-008"]);

        return new DefaultFlowInputNavigationResult(
            status,
            message,
            visualPath,
            actionRecords,
            FallbackDecision(usedFallback),
            stage,
            errorCode);
    }

    private void EmitActionRecord(DefaultFlowInputNavigationActionRecord record)
    {
        _probeSink(
            "GF_INPUT_NAV:" +
            $"action_key={record.ActionKey};" +
            $"source={record.SourceRouteId};" +
            $"target={record.TargetRouteId};" +
            $"input_status={record.InputStatus};" +
            $"fallback_status={record.FallbackStatus};" +
            $"trigger={record.Trigger};" +
            $"pressed_this_frame={record.PressedThisFrame.ToString(System.Globalization.CultureInfo.InvariantCulture)};" +
            $"navigation_succeeded={record.NavigationSucceeded.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
    }

    private void EmitRouteCompleted(
        IReadOnlyList<DefaultFlowInputNavigationActionRecord> actionRecords,
        bool usedFallback)
    {
        FrameworkDiagnosticsEmitter.Emit(
            _diagnostics,
            FrameworkDiagnosticSeverity.Info,
            "gf.input.default_flow.navigation_completed",
            "Default Flow input navigation completed",
            "Project Default routed Home/Guide navigation through framework input action evidence.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["route"] = "fairygui-uiform-input",
                ["visual_path"] = "Loading -> Home -> Guide -> Home",
                ["fallback_decision"] = FallbackDecision(usedFallback),
                ["action_count"] = actionRecords.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            },
            relatedAdrIds: ["ADR-0011", "ADR-0005", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-021", "TR-game-concept-004", "TR-game-concept-008"]);
    }

    private static string FallbackDecision(bool usedFallback)
    {
        return usedFallback ? "BUTTON_ROUTE_FALLBACK_INPUT_UNAVAILABLE" : "NONE";
    }

    private sealed record NavigationDecision(
        FairyGuiTemplateUiFormNavigationResult Navigation,
        bool UsedFallback);
}
