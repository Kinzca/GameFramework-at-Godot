using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Candidate camera adapter selected by Project Default camera setup.
/// </summary>
public enum PhantomCameraAdapterSelection
{
    /// <summary>Use the Core fallback camera service.</summary>
    Fallback = 0,

    /// <summary>Use the Project Default Godot-native camera adapter.</summary>
    GodotNative = 1,

    /// <summary>Evaluate the Phantom Camera adapter candidate.</summary>
    PhantomCandidate = 2
}

/// <summary>
/// Readiness status for one Phantom Camera gate stage.
/// </summary>
public enum PhantomCameraGateStageStatus
{
    /// <summary>The stage was not evaluated.</summary>
    Unknown = 0,

    /// <summary>The stage passed local validation.</summary>
    Present = 1,

    /// <summary>The stage is missing required local evidence.</summary>
    Missing = 2,

    /// <summary>The stage is present but disabled.</summary>
    Disabled = 3,

    /// <summary>The stage is present but not runtime-verified.</summary>
    Deferred = 4,

    /// <summary>The stage is blocked by a known incompatibility or missing implementation.</summary>
    Blocked = 5
}

/// <summary>
/// First stage that prevents Phantom Camera from becoming the active production adapter.
/// </summary>
public enum PhantomCameraGateFailurePoint
{
    /// <summary>No failure has been detected.</summary>
    None = 0,

    /// <summary>The manifest entry is missing.</summary>
    ManifestEntry = 1,

    /// <summary>The lock entry is missing or does not match.</summary>
    LockEntry = 2,

    /// <summary>The local plugin descriptor is missing.</summary>
    LocalPluginDescriptor = 3,

    /// <summary>The editor plugin is not enabled in project settings.</summary>
    EditorPluginEnablement = 4,

    /// <summary>The required project autoload or project state is missing.</summary>
    ProjectAutoloadState = 5,

    /// <summary>The Phantom runtime API surface has not been verified.</summary>
    RuntimeApiVerification = 6,

    /// <summary>Phantom node discovery is not verified.</summary>
    NodeDiscovery = 7,

    /// <summary>Scene binding from framework camera keys to Phantom nodes is not verified.</summary>
    SceneBinding = 8,

    /// <summary>The production adapter implementation is not yet selected or complete.</summary>
    AdapterImplementation = 9
}

/// <summary>
/// Plain input used to evaluate the Phantom Camera adapter gate.
/// </summary>
public sealed record PhantomCameraAdapterGateInput(
    bool ManifestEntryPresent,
    bool LockEntryPresent,
    bool LocalPluginDescriptorPresent,
    bool EditorPluginEnabled,
    bool ProjectAutoloadPresent,
    bool RuntimeApiVerified,
    bool NodeDiscoveryVerified,
    bool SceneBindingVerified,
    bool AdapterImplementationPresent,
    PhantomCameraAdapterSelection RequestedSelection,
    bool FallbackAvailable,
    bool GodotNativeAvailable)
{
    /// <summary>Creates a snapshot matching the current locally installed but deferred Phantom Camera state.</summary>
    public static PhantomCameraAdapterGateInput CurrentInstalledButDeferred()
    {
        return new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: true,
            EditorPluginEnabled: true,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: false,
            NodeDiscoveryVerified: false,
            SceneBindingVerified: false,
            AdapterImplementationPresent: false,
            RequestedSelection: PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true);
    }
}

/// <summary>
/// Plain mapping from Core camera commands to Phantom Camera adapter responsibilities.
/// </summary>
public sealed record PhantomCameraCommandMapping(string CoreCommand, string PhantomResponsibility);

/// <summary>
/// Plain gate result for Phantom Camera adapter readiness.
/// </summary>
public sealed record PhantomCameraAdapterGateSnapshot(
    PhantomCameraGateStageStatus ManifestStatus,
    PhantomCameraGateStageStatus LockStatus,
    PhantomCameraGateStageStatus LocalPluginStatus,
    PhantomCameraGateStageStatus EditorPluginStatus,
    PhantomCameraGateStageStatus ProjectAutoloadStatus,
    PhantomCameraGateStageStatus RuntimeApiStatus,
    PhantomCameraGateStageStatus NodeDiscoveryStatus,
    PhantomCameraGateStageStatus SceneBindingStatus,
    PhantomCameraGateStageStatus AdapterImplementationStatus,
    PhantomCameraGateFailurePoint FirstFailurePoint,
    PhantomCameraAdapterSelection RequestedSelection,
    PhantomCameraAdapterSelection EffectiveSelection,
    bool IsInstalledLocally,
    bool IsEnabledInProject,
    bool IsRuntimeReady,
    bool CanUseFallback,
    bool CanUseGodotNative,
    IReadOnlyList<PhantomCameraCommandMapping> CommandMappings,
    IReadOnlyList<string> Diagnostics)
{
    /// <summary>Gets whether the Phantom candidate can safely replace the current camera adapter.</summary>
    public bool CanSelectPhantom => IsRuntimeReady && AdapterImplementationStatus == PhantomCameraGateStageStatus.Present;
}

/// <summary>
/// Evaluates Phantom Camera plugin and adapter state without depending on Phantom Camera runtime APIs.
/// </summary>
public static class PhantomCameraAdapterGate
{
    /// <summary>Evaluates Project Default's current Phantom Camera adapter candidate state.</summary>
    public static PhantomCameraAdapterGateSnapshot Evaluate(PhantomCameraAdapterGateInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var manifest = input.ManifestEntryPresent ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Missing;
        var lockEntry = input.LockEntryPresent ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Missing;
        var localPlugin = input.LocalPluginDescriptorPresent ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Missing;
        var editorPlugin = input.EditorPluginEnabled ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Disabled;
        var autoload = input.ProjectAutoloadPresent ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Missing;
        var runtimeApi = input.RuntimeApiVerified ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Deferred;
        var nodeDiscovery = input.NodeDiscoveryVerified ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Deferred;
        var sceneBinding = input.SceneBindingVerified ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Deferred;
        var adapterImplementation = input.AdapterImplementationPresent ? PhantomCameraGateStageStatus.Present : PhantomCameraGateStageStatus.Blocked;
        var firstFailure = FirstFailurePoint(
            manifest,
            lockEntry,
            localPlugin,
            editorPlugin,
            autoload,
            runtimeApi,
            nodeDiscovery,
            sceneBinding,
            adapterImplementation);
        var runtimeReady = firstFailure == PhantomCameraGateFailurePoint.None;
        var effectiveSelection = ResolveEffectiveSelection(input, runtimeReady);
        var diagnostics = BuildDiagnostics(input, firstFailure, effectiveSelection);

        return new PhantomCameraAdapterGateSnapshot(
            manifest,
            lockEntry,
            localPlugin,
            editorPlugin,
            autoload,
            runtimeApi,
            nodeDiscovery,
            sceneBinding,
            adapterImplementation,
            firstFailure,
            input.RequestedSelection,
            effectiveSelection,
            input.ManifestEntryPresent && input.LockEntryPresent && input.LocalPluginDescriptorPresent,
            input.EditorPluginEnabled && input.ProjectAutoloadPresent,
            runtimeReady,
            input.FallbackAvailable,
            input.GodotNativeAvailable,
            DefaultCommandMappings(),
            diagnostics);
    }

    private static PhantomCameraAdapterSelection ResolveEffectiveSelection(PhantomCameraAdapterGateInput input, bool phantomReady)
    {
        if (input.RequestedSelection == PhantomCameraAdapterSelection.PhantomCandidate && phantomReady)
        {
            return PhantomCameraAdapterSelection.PhantomCandidate;
        }

        if (input.GodotNativeAvailable)
        {
            return PhantomCameraAdapterSelection.GodotNative;
        }

        return PhantomCameraAdapterSelection.Fallback;
    }

    private static PhantomCameraGateFailurePoint FirstFailurePoint(
        PhantomCameraGateStageStatus manifest,
        PhantomCameraGateStageStatus lockEntry,
        PhantomCameraGateStageStatus localPlugin,
        PhantomCameraGateStageStatus editorPlugin,
        PhantomCameraGateStageStatus autoload,
        PhantomCameraGateStageStatus runtimeApi,
        PhantomCameraGateStageStatus nodeDiscovery,
        PhantomCameraGateStageStatus sceneBinding,
        PhantomCameraGateStageStatus adapterImplementation)
    {
        if (manifest != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.ManifestEntry;
        if (lockEntry != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.LockEntry;
        if (localPlugin != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.LocalPluginDescriptor;
        if (editorPlugin != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.EditorPluginEnablement;
        if (autoload != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.ProjectAutoloadState;
        if (runtimeApi != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.RuntimeApiVerification;
        if (nodeDiscovery != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.NodeDiscovery;
        if (sceneBinding != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.SceneBinding;
        if (adapterImplementation != PhantomCameraGateStageStatus.Present) return PhantomCameraGateFailurePoint.AdapterImplementation;
        return PhantomCameraGateFailurePoint.None;
    }

    private static IReadOnlyList<PhantomCameraCommandMapping> DefaultCommandMappings()
    {
        return
        [
            new PhantomCameraCommandMapping(nameof(ICameraService.ActivateAsync), "Select a Phantom virtual camera by framework camera key."),
            new PhantomCameraCommandMapping(nameof(ICameraService.FollowAsync), "Bind a Phantom follow target resolved from framework target key."),
            new PhantomCameraCommandMapping(nameof(ICameraService.MoveToAsync), "Blend or snap a Phantom camera to the framework plain pose."),
            new PhantomCameraCommandMapping(nameof(ICameraService.ShakeAsync), "Apply a Phantom-compatible shake preset from framework shake key."),
            new PhantomCameraCommandMapping(nameof(ICameraService.ClearTargetAsync), "Clear Phantom follow/look-at bindings for the active camera.")
        ];
    }

    private static IReadOnlyList<string> BuildDiagnostics(
        PhantomCameraAdapterGateInput input,
        PhantomCameraGateFailurePoint firstFailure,
        PhantomCameraAdapterSelection effectiveSelection)
    {
        var diagnostics = new List<string>();
        if (firstFailure != PhantomCameraGateFailurePoint.None)
        {
            diagnostics.Add("gf.camera.phantom.first_failure:" + firstFailure);
        }

        if (input.RequestedSelection == PhantomCameraAdapterSelection.PhantomCandidate &&
            effectiveSelection != PhantomCameraAdapterSelection.PhantomCandidate)
        {
            diagnostics.Add("gf.camera.phantom.deferred_to:" + effectiveSelection);
        }

        if (!input.FallbackAvailable)
        {
            diagnostics.Add("gf.camera.phantom.fallback_unavailable");
        }

        return diagnostics;
    }
}
