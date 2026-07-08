using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Camera path observed during Project Default runtime smoke.
/// </summary>
public enum DefaultFlowCameraRuntimePath
{
    /// <summary>The camera path was not executed.</summary>
    NotRun = 0,

    /// <summary>Core fallback camera service was active.</summary>
    Fallback = 1,

    /// <summary>Project Default Godot-native camera adapter was active.</summary>
    GodotNative = 2,

    /// <summary>Phantom Camera was requested and runtime-ready.</summary>
    PhantomCandidate = 3,

    /// <summary>The requested camera path was blocked before runtime activation.</summary>
    Blocked = 4
}

/// <summary>
/// Visual observation status for camera behavior.
/// </summary>
public enum DefaultFlowCameraVisualObservationStatus
{
    /// <summary>No visual observation was performed.</summary>
    NotRun = 0,

    /// <summary>Camera behavior was visible in an editor or player walkthrough.</summary>
    Observed = 1,

    /// <summary>The smoke ran in headless mode, so visual camera composition is not observable.</summary>
    NotVisibleInHeadless = 2,

    /// <summary>The camera behavior is intentionally deferred to a later adapter story.</summary>
    Deferred = 3,

    /// <summary>The camera behavior was blocked by a concrete failure.</summary>
    Blocked = 4
}

/// <summary>
/// Production handoff for GF-CAMERA after the Default Flow smoke.
/// </summary>
public enum DefaultFlowCameraRuntimeHandoff
{
    /// <summary>The current camera path is not ready for production claims.</summary>
    Blocked = 0,

    /// <summary>Core and Default Flow can continue with fallback or Godot-native camera behavior.</summary>
    UseFallbackOrGodotNative = 1,

    /// <summary>Phantom Camera still needs production adapter work before it can be selected.</summary>
    NeedsPhantomAdapterWork = 2,

    /// <summary>The selected camera path is production-ready for the current framework scope.</summary>
    ReadyForCurrentScope = 3
}

/// <summary>
/// Plain input used to summarize Default Flow camera runtime smoke evidence.
/// </summary>
public sealed record DefaultFlowCameraRuntimeEvidenceInput(
    DefaultFlowUiFormRouteResult UiFormRoute,
    CameraFallbackStatus CameraFallbackStatus,
    CameraCommandResult? CameraActivation,
    PhantomCameraAdapterGateSnapshot PhantomGate,
    DefaultFlowCameraVisualObservationStatus VisualObservationStatus,
    bool HeadlessRuntime,
    IReadOnlyList<string> AdditionalDiagnostics);

/// <summary>
/// Plain report produced by the Project Default Default Flow camera smoke.
/// </summary>
public sealed record DefaultFlowCameraRuntimeEvidenceReport(
    DefaultFlowCameraRuntimePath ActiveCameraPath,
    DefaultFlowCameraVisualObservationStatus VisualObservationStatus,
    DefaultFlowCameraRuntimeHandoff Handoff,
    bool CoreBootBlocked,
    bool DefaultFlowUsable,
    string UiFormRoute,
    IReadOnlyList<string> VisualPath,
    IReadOnlyList<string> CameraDiagnostics,
    string HandoffMessage);

/// <summary>
/// Builds an honest camera runtime smoke report without depending on Godot or Phantom runtime types.
/// </summary>
public static class DefaultFlowCameraRuntimeEvidenceBuilder
{
    /// <summary>Creates a Project Default camera runtime smoke report.</summary>
    public static DefaultFlowCameraRuntimeEvidenceReport Create(DefaultFlowCameraRuntimeEvidenceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.UiFormRoute);
        ArgumentNullException.ThrowIfNull(input.PhantomGate);
        ArgumentNullException.ThrowIfNull(input.AdditionalDiagnostics);
        if (!Enum.IsDefined(input.VisualObservationStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(input), "Camera visual observation status must be defined.");
        }

        var visualStatus = input.HeadlessRuntime &&
            input.VisualObservationStatus == DefaultFlowCameraVisualObservationStatus.NotRun
                ? DefaultFlowCameraVisualObservationStatus.NotVisibleInHeadless
                : input.VisualObservationStatus;
        var activePath = ResolveActivePath(input);
        var diagnostics = BuildDiagnostics(input, activePath);
        var handoff = ResolveHandoff(activePath, input.PhantomGate, visualStatus);
        var defaultFlowUsable = input.UiFormRoute.Status == DefaultFlowUiFormRouteStatus.Completed &&
            activePath != DefaultFlowCameraRuntimePath.Blocked;

        return new DefaultFlowCameraRuntimeEvidenceReport(
            activePath,
            visualStatus,
            handoff,
            CoreBootBlocked: false,
            defaultFlowUsable,
            input.UiFormRoute.RouteId,
            input.UiFormRoute.VisualPath,
            diagnostics,
            HandoffMessage(handoff));
    }

    private static DefaultFlowCameraRuntimePath ResolveActivePath(DefaultFlowCameraRuntimeEvidenceInput input)
    {
        if (input.PhantomGate.RequestedSelection == PhantomCameraAdapterSelection.PhantomCandidate &&
            input.PhantomGate.EffectiveSelection == PhantomCameraAdapterSelection.PhantomCandidate &&
            input.PhantomGate.CanSelectPhantom)
        {
            return DefaultFlowCameraRuntimePath.PhantomCandidate;
        }

        return input.CameraFallbackStatus switch
        {
            CameraFallbackStatus.ConcreteAdapter => DefaultFlowCameraRuntimePath.GodotNative,
            CameraFallbackStatus.FallbackActive => DefaultFlowCameraRuntimePath.Fallback,
            _ => input.PhantomGate.FirstFailurePoint == PhantomCameraGateFailurePoint.None
                ? DefaultFlowCameraRuntimePath.NotRun
                : DefaultFlowCameraRuntimePath.Blocked
        };
    }

    private static IReadOnlyList<string> BuildDiagnostics(
        DefaultFlowCameraRuntimeEvidenceInput input,
        DefaultFlowCameraRuntimePath activePath)
    {
        var diagnostics = new List<string>();
        if (input.CameraActivation is { } activation)
        {
            diagnostics.Add(activation.Succeeded
                ? "gf.camera.default_flow.activation:Applied"
                : "gf.camera.default_flow.activation:" + activation.Status + ":" + activation.ErrorCode);
        }
        else
        {
            diagnostics.Add("gf.camera.default_flow.activation:not_run");
        }

        diagnostics.Add("gf.camera.default_flow.path:" + activePath);
        diagnostics.AddRange(input.PhantomGate.Diagnostics);
        diagnostics.AddRange(input.AdditionalDiagnostics.Where(diagnostic => !string.IsNullOrWhiteSpace(diagnostic)));
        return Array.AsReadOnly(diagnostics.Distinct(StringComparer.Ordinal).ToArray());
    }

    private static DefaultFlowCameraRuntimeHandoff ResolveHandoff(
        DefaultFlowCameraRuntimePath activePath,
        PhantomCameraAdapterGateSnapshot phantomGate,
        DefaultFlowCameraVisualObservationStatus visualStatus)
    {
        if (activePath == DefaultFlowCameraRuntimePath.Blocked ||
            activePath == DefaultFlowCameraRuntimePath.NotRun ||
            visualStatus == DefaultFlowCameraVisualObservationStatus.Blocked)
        {
            return DefaultFlowCameraRuntimeHandoff.Blocked;
        }

        if (!phantomGate.CanSelectPhantom &&
            phantomGate.RequestedSelection == PhantomCameraAdapterSelection.PhantomCandidate)
        {
            return DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork;
        }

        if (activePath == DefaultFlowCameraRuntimePath.PhantomCandidate &&
            visualStatus != DefaultFlowCameraVisualObservationStatus.Observed)
        {
            return DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork;
        }

        if (activePath is DefaultFlowCameraRuntimePath.GodotNative or DefaultFlowCameraRuntimePath.Fallback)
        {
            return DefaultFlowCameraRuntimeHandoff.UseFallbackOrGodotNative;
        }

        return DefaultFlowCameraRuntimeHandoff.ReadyForCurrentScope;
    }

    private static string HandoffMessage(DefaultFlowCameraRuntimeHandoff handoff)
    {
        return handoff switch
        {
            DefaultFlowCameraRuntimeHandoff.Blocked => "GF-CAMERA default flow handoff is blocked by a camera runtime failure.",
            DefaultFlowCameraRuntimeHandoff.UseFallbackOrGodotNative => "GF-CAMERA can proceed with fallback or Godot-native camera behavior for the current framework scope.",
            DefaultFlowCameraRuntimeHandoff.NeedsPhantomAdapterWork => "GF-CAMERA keeps Phantom Camera as a candidate, but production adapter work and visual runtime proof are still required.",
            DefaultFlowCameraRuntimeHandoff.ReadyForCurrentScope => "GF-CAMERA is ready for the current scoped camera path.",
            _ => "GF-CAMERA handoff status is unknown."
        };
    }
}
