using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;
using Godot;
using System.Diagnostics.CodeAnalysis;

namespace GameFrameworkAtGodot.ProjectDefault.Tests;

/// <summary>
/// Test-only startup extension that records the real Procedure sequence and runs the graphical closure probe
/// after the production Project Default driver. It is compiled only when GF_ENABLE_PD_CLOSURE_PROBE=true.
/// </summary>
[FrameworkStartupExtensionMetadata(FrameworkPackageCategory.ProjectDefault)]
public sealed class ZzzProjectDefaultRuntimeClosureProbeExtension :
    IFrameworkStartupExtension,
    IFrameworkGodotRuntimeAdapterConfigurator,
    IFrameworkPostBootRuntimeDriver
{
    private const string RunTokenSettingsKey = "test.runtime_closure.run_id";
    private const string SaveSlotId = "gf-pd-closure";
    private const int MaximumOperationFrames = 240;
    private readonly List<string> _procedureSequence = [];
    private IEventSubscription? _procedureSubscription;
    private GameFrameworkRoot? _root;

    /// <inheritdoc />
    public string ExtensionId => "gf.test.project_default.runtime_closure_probe";

    /// <inheritdoc />
    public string DriverId => "gf.test.project_default.runtime_closure_probe_driver";

    /// <inheritdoc />
    public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

    /// <inheritdoc />
    public void ConfigureGodotRuntimeAdapters(Node rootNode, FrameworkRootRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _root = rootNode as GameFrameworkRoot
            ?? throw new InvalidOperationException("Story-006 closure probe requires GameFrameworkRoot.");
    }

    /// <inheritdoc />
    public void RegisterStartupServices(IServiceRegistry services)
    {
        if (!services.TryGet<IEventBus>(out var eventBus))
        {
            throw new InvalidOperationException("Story-006 closure probe requires IEventBus.");
        }

        _procedureSubscription = eventBus.Subscribe<ProcedureChangedEvent>(
            this,
            evt => _procedureSequence.Add(evt.ToProcedureId),
            new EventSubscriptionOptions(diagnosticName: "story-006-procedure-recorder"));
    }

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        return FrameworkExtensionRegistrationResult.Success(
            ExtensionId,
            [],
            "Story-006 test extension records evidence without registering services or procedures.");
    }

    /// <inheritdoc />
    public async Task RunAfterBootAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        var phase = UserArgument("--gf-pd-phase=");
        try
        {
            if (string.IsNullOrWhiteSpace(phase))
            {
                return;
            }

            var arguments = ReadAndValidateArguments(phase);
            await RunProbeAsync(context, arguments, cancellationToken);
        }
        catch (ProbeFailureException failure)
        {
            Finish(false, "phase=" + Sanitize(phase) + ";reason=" + failure.ReasonCode, 8);
        }
        catch (Exception exception)
        {
            Finish(false, "phase=" + Sanitize(phase) + ";reason=probe_exception;exception=" + exception.GetType().Name, 9);
        }
        finally
        {
            DisposeProcedureSubscription();
        }
    }

    private async Task RunProbeAsync(
        IFrameworkContext context,
        ProbeArguments arguments,
        CancellationToken cancellationToken)
    {
        ValidateGodotEnvironment(arguments);
        var inputBefore = ProjectDefaultRuntimeDiagnosticsCapture.Capture(context.Services).InputSnapshotVersion;
        await PressActionAndWaitAsync(context, "gf_default_confirm", "confirm_home_to_guide", cancellationToken);
        await PressActionAndWaitAsync(context, "gf_default_cancel", "cancel_guide_to_home", cancellationToken);
        var inputAfter = ProjectDefaultRuntimeDiagnosticsCapture.Capture(context.Services).InputSnapshotVersion;
        Require(inputAfter > inputBefore, "input_version_not_advanced");

        var common = CaptureCommon(context, arguments, inputBefore, inputAfter);
        var phaseResult = arguments.Phase == "A"
            ? await RunPhaseAAsync(context, arguments.RunToken, cancellationToken)
            : await RunPhaseBAsync(context, arguments.RunToken, cancellationToken);
        Finish(true, "phase=" + arguments.Phase + ";" + common + ";" + phaseResult, 0);
    }

    private static ProbeArguments ReadAndValidateArguments(string phase)
    {
        var isolationId = UserArgument("--gf-isolation-id=");
        var expectedUserRoot = UserArgument("--gf-expected-user-root=");
        var runToken = UserArgument("--gf-run-token=");
        Require(phase is "A" or "B", "phase_invalid");
        Require(IsSafeIdentifier(isolationId), "isolation_id_invalid");
        Require(IsSafeIdentifier(runToken), "run_token_invalid");
        Require(!string.IsNullOrWhiteSpace(expectedUserRoot), "expected_user_root_missing");
        return new ProbeArguments(phase, isolationId, expectedUserRoot, runToken);
    }

    private void ValidateGodotEnvironment(ProbeArguments arguments)
    {
        Require(_root is not null, "root_missing");
        Require(!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase), "headless_forbidden");
        var version = Engine.GetVersionInfo();
        Require(version["major"].AsInt32() == 4 && version["minor"].AsInt32() == 7, "godot_version_mismatch");

        var actualUserRoot = NormalizePath(ProjectSettings.GlobalizePath("user://"));
        var expectedUserRoot = NormalizePath(arguments.ExpectedUserRoot);
        var systemTempRoot = NormalizePath(Path.GetTempPath());
        Require(IsPathWithin(expectedUserRoot, systemTempRoot), "expected_user_root_not_temp");
        Require(string.Equals(actualUserRoot, expectedUserRoot, StringComparison.Ordinal), "user_namespace_mismatch");
    }

    private static async Task<string> RunPhaseAAsync(
        IFrameworkContext context,
        string runToken,
        CancellationToken cancellationToken)
    {
        Require(context.Services.TryGet<ILocalizationService>(out var localization), "locale_service_missing");
        var locale = await localization.SetLocaleAsync("zh_TW", LocaleChangeOptions.Default, cancellationToken);
        Require(locale.Succeeded && locale.Persisted && locale.CurrentLocaleId == "zh_TW", "locale_persist_failed");

        Require(context.Services.TryGet<ISettingsService>(out var settings), "settings_service_missing");
        settings.Set(RunTokenSettingsKey, runToken);
        var settingsSaved = await settings.SaveAsync(cancellationToken);
        Require(settingsSaved.Succeeded, "run_token_persist_failed");

        Require(context.Services.TryGet<ISaveService>(out var save), "save_service_missing");
        var saved = await save.SaveSlotAsync(SaveSlotId, new SaveSlotWriteOptions("Story-006 closure"), cancellationToken);
        Require(saved.Succeeded, "runtime_save_failed");
        return "locale=zh_TW;locale_key=locale.current;locale_persisted=true;run_token_persisted=true" +
               ";save_slot=" + SaveSlotId + ";save_status=" + saved.Status + ";restore=false";
    }

    private static async Task<string> RunPhaseBAsync(
        IFrameworkContext context,
        string runToken,
        CancellationToken cancellationToken)
    {
        Require(context.Services.TryGet<ILocalizationService>(out var localization), "locale_service_missing");
        Require(localization.CurrentLocaleId == "zh_TW", "locale_restore_failed");
        Require(context.Services.TryGet<ISettingsService>(out var settings), "settings_service_missing");
        Require(settings.TryGet<string>(LocalizationValidation.CurrentLocaleSettingsKey, out var persistedLocale), "locale_key_missing");
        Require(persistedLocale == "zh_TW", "locale_key_restore_failed");
        Require(settings.TryGet<string>(RunTokenSettingsKey, out var persistedToken), "run_token_missing");
        Require(persistedToken == runToken, "run_token_mismatch");

        var restored = await RestoreRuntimeStateAsync(context, cancellationToken);
        return "locale=zh_TW;locale_key=locale.current;locale_persisted=true;run_token_verified=true" +
               ";save_slot=" + SaveSlotId + ";save_status=" + restored.Status + ";restore=true" +
               ";restored_module=" + ProjectDefaultRuntimeSaveDataProvider.ProviderModuleId;
    }

    private static async Task<SaveSlotLoadResult> RestoreRuntimeStateAsync(
        IFrameworkContext context,
        CancellationToken cancellationToken)
    {
        Require(context.Services.TryGet<IProjectDefaultRuntimeState>(out var runtimeState), "runtime_state_missing");
        runtimeState.Clear();
        Require(context.Services.TryGet<ISaveService>(out var save), "save_service_missing");
        var loaded = await save.LoadSlotAsync(SaveSlotId, cancellationToken);
        Require(loaded.Succeeded && loaded.RestoredModuleIds.Contains(
            ProjectDefaultRuntimeSaveDataProvider.ProviderModuleId,
            StringComparer.Ordinal), "runtime_restore_failed");
        var restored = runtimeState.Snapshot;
        Require(restored.LastProcedureId == DefaultFlowProcedureIds.EnterMain, "procedure_restore_failed");
        Require(restored.LastSceneKey == DefaultStartupSettingsKeys.DefaultMainSceneKey, "scene_restore_failed");
        return loaded;
    }

    private async Task PressActionAndWaitAsync(
        IFrameworkContext context,
        string actionName,
        string operation,
        CancellationToken cancellationToken)
    {
        Require(context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var store), "operation_store_missing");
        var successfulOperationsBefore = CountSuccessfulOperations(store, operation);
        Input.ParseInputEvent(new InputEventAction { Action = actionName, Pressed = true, Strength = 1f });
        await NextFrameAsync();
        await NextFrameAsync();
        Input.ParseInputEvent(new InputEventAction { Action = actionName, Pressed = false, Strength = 0f });
        await NextFrameAsync();
        await NextFrameAsync();

        for (var frame = 0; frame < MaximumOperationFrames; frame++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (CountSuccessfulOperations(store, operation) > successfulOperationsBefore)
            {
                return;
            }

            await NextFrameAsync();
        }

        throw new ProbeFailureException("operation_timeout_" + operation);
    }

    private async Task NextFrameAsync()
    {
        var tree = _root?.GetTree() ?? throw new ProbeFailureException("scene_tree_missing");
        await _root.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private string CaptureCommon(
        IFrameworkContext context,
        ProbeArguments arguments,
        long inputVersionBefore,
        long inputVersionAfter)
    {
        ValidateProcedureSequence();
        var snapshot = ProjectDefaultRuntimeDiagnosticsCapture.Capture(context.Services);
        ValidateRuntimeSnapshot(snapshot);
        var uiEvidence = CaptureUiEvidence(context);
        var audioEvidence = CaptureAudioEvidence(context);
        var health = CaptureProjectDefaultHealth(context);
        Require(_root?.GetTree()?.CurrentScene?.SceneFilePath == "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn", "main_scene_path_not_active");
        return BuildCommonEvidence(arguments, snapshot, uiEvidence, audioEvidence, health, inputVersionBefore, inputVersionAfter);
    }

    private void ValidateProcedureSequence()
    {
        var expectedSequence = new[]
        {
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain
        };
        Require(_procedureSequence.SequenceEqual(expectedSequence, StringComparer.Ordinal), "procedure_sequence_mismatch");
    }

    private static void ValidateRuntimeSnapshot(ProjectDefaultRuntimeHealthSnapshot snapshot)
    {
        Require(snapshot.ActiveProcedureId == DefaultFlowProcedureIds.EnterMain, "enter_main_not_active");
        Require(snapshot.ActiveSceneKey == DefaultStartupSettingsKeys.DefaultMainSceneKey, "main_scene_key_not_active");
        Require(snapshot.SettingsReady && snapshot.SettingsPersistenceReady, "settings_not_ready");
        foreach (var capabilityId in new[] { "Flow", "Ui", "Audio", "Input" })
        {
            var capability = snapshot.Capabilities.SingleOrDefault(item => item.CapabilityId == capabilityId);
            Require(capability is not null, "capability_missing_" + capabilityId.ToLowerInvariant());
            Require(capability.Selection == "ProjectDefault", "capability_selection_" + capabilityId.ToLowerInvariant());
            Require(capability.LifecycleState == "Ready", "capability_lifecycle_" + capabilityId.ToLowerInvariant());
            Require(capability.CompositionState == "Ready", "capability_composition_" + capabilityId.ToLowerInvariant());
        }
    }

    private static UiEvidence CaptureUiEvidence(IFrameworkContext context)
    {
        Require(context.Services.TryGet<IUiService>(out var ui), "ui_service_missing");
        if (ui is not FairyGuiUiFormAdapter fairyGui)
        {
            throw new ProbeFailureException("fairygui_not_selected");
        }

        var progress = fairyGui.LoadingStatusHistory
            .Where(item => item.ProgressPercent.HasValue)
            .Select(item => item.ProgressPercent!.Value)
            .ToArray();
        Require(progress.SequenceEqual([0, 65, 100]), "loading_progress_mismatch");
        Require(fairyGui.OpenHandles.Count(item => item.UiKey == FrameworkHomeBinding.UiKey) == 1, "home_uiform_not_open");
        Require(fairyGui.OpenHandles.All(item => item.UiKey != FrameworkGuideBinding.UiKey), "guide_uiform_still_open");
        return new UiEvidence("0->65->100", "Home->Guide->Home");
    }

    private static AudioEvidence CaptureAudioEvidence(IFrameworkContext context)
    {
        Require(context.Services.TryGet<IProjectDefaultCapabilityOperationStore>(out var operations), "operation_store_missing");
        foreach (var operation in new[] { "open_home_route", "confirm_home_to_guide", "cancel_guide_to_home" })
        {
            Require(operations.Recent.Any(item => item.Succeeded && item.Operation == operation), "operation_missing_" + operation);
        }

        var audioOperation = operations.Recent.LastOrDefault(item =>
            item.Capability == "Audio" && item.Operation == "play_ui" && item.Succeeded);
        Require(audioOperation is not null, "audio_operation_missing");
        Require(context.Services.TryGet<IAudioService>(out var audio), "audio_service_missing");
        var handle = audio.ActiveHandles.SingleOrDefault(item =>
            item.AudioKey == ProjectDefaultAudioCatalog.UiReadyAudioKey && item.Group == AudioGroup.Ui);
        Require(handle is not null, "audio_handle_missing");
        Require(audioOperation.Status == AudioPlaybackStatus.Playing.ToString(), "audio_status_mismatch");
        return new AudioEvidence(handle.AudioKey, audioOperation.Status);
    }

    private static HealthStatus CaptureProjectDefaultHealth(IFrameworkContext context)
    {
        Require(context.Services.TryGet<IDiagnosticsService>(out var diagnostics), "diagnostics_missing");
        var health = diagnostics.GetHealthReport();
        var result = health.Results.SingleOrDefault(item =>
            item.ReporterId == ProjectDefaultRuntimeDiagnosticsReporter.StableReporterId);
        Require(result is not null, "project_default_health_missing");
        Require(result.Status is HealthStatus.Healthy or HealthStatus.Degraded, "project_default_health_failed");
        return result.Status;
    }

    private string BuildCommonEvidence(
        ProbeArguments arguments,
        ProjectDefaultRuntimeHealthSnapshot snapshot,
        UiEvidence ui,
        AudioEvidence audio,
        HealthStatus health,
        long inputVersionBefore,
        long inputVersionAfter)
    {
        return "godot=" + Sanitize(Engine.GetVersionInfo()["string"].AsString()) +
               ";display_server=" + Sanitize(DisplayServer.GetName()) +
               ";isolation_id=" + arguments.IsolationId + ";user_root_verified=true" +
               ";procedure_sequence=" + string.Join("->", _procedureSequence) +
               ";active_scene_key=" + snapshot.ActiveSceneKey +
               ";active_scene_path=res://addons/game_framework_project_default/scenes/default/MainMenu.tscn" +
               ";capabilities=Flow:ProjectDefault+Ready,UI:ProjectDefault+Ready,Audio:ProjectDefault+Ready,Input:ProjectDefault+Ready" +
               ";loading=" + ui.LoadingProgress + ";home_uiform=true;route=" + ui.Route +
               ";input_version_before=" + Invariant(inputVersionBefore) +
               ";input_version_after=" + Invariant(inputVersionAfter) +
               ";input_version_delta=" + Invariant(inputVersionAfter - inputVersionBefore) +
               ";audio_key=" + audio.AudioKey + ";audio_result=" + audio.Status +
               ";settings_ready=true;gf_log_health=" + health;
    }

    private static int CountSuccessfulOperations(IProjectDefaultCapabilityOperationStore store, string operation)
    {
        return store.Recent.Count(item => item.Succeeded && item.Operation == operation);
    }

    private static string UserArgument(string prefix)
    {
        return OS.GetCmdlineUserArgs()
            .FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal))?
            .Substring(prefix.Length) ?? string.Empty;
    }

    private static bool IsSafeIdentifier(string value)
    {
        return !string.IsNullOrWhiteSpace(value) && value.Length <= 64 &&
               value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
    }

    private static string NormalizePath(string value)
    {
        return Path.GetFullPath(value).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool IsPathWithin(string path, string parent)
    {
        return path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static string Invariant(long value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void Finish(bool passed, string fields, int exitCode)
    {
        DisposeProcedureSubscription();
        GD.Print((passed ? "GF_PD_CLOSURE:PASS;" : "GF_PD_CLOSURE:FAIL;") + fields);
        _root?.GetTree()?.Quit(exitCode);
    }

    private void DisposeProcedureSubscription()
    {
        _procedureSubscription?.Dispose();
        _procedureSubscription = null;
    }

    private static string Sanitize(string value)
    {
        return value.Replace(';', '_').Replace('\n', '_').Replace('\r', '_');
    }

    private static void Require([DoesNotReturnIf(false)] bool condition, string reasonCode)
    {
        if (!condition)
        {
            throw new ProbeFailureException(reasonCode);
        }
    }

    private sealed record ProbeArguments(string Phase, string IsolationId, string ExpectedUserRoot, string RunToken);

    private sealed record UiEvidence(string LoadingProgress, string Route);

    private sealed record AudioEvidence(string AudioKey, string Status);

    private sealed class ProbeFailureException(string reasonCode) : Exception(reasonCode)
    {
        public string ReasonCode { get; } = reasonCode;
    }
}
