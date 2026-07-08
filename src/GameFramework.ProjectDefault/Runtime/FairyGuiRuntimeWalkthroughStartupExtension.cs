using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Temporary Project Default startup extension that switches the runtime UI adapter to FairyGUI
/// and runs the Loading -> Home visual walkthrough after Default Flow reaches MainMenu.
/// </summary>
public sealed class FairyGuiRuntimeWalkthroughStartupExtension :
    IFrameworkStartupExtension,
    IFrameworkGodotRuntimeAdapterConfigurator,
    IFrameworkPostBootRuntimeDriver
{
    /// <summary>Diagnostic emitted when the walkthrough reaches Home and waits for the Home button to enter Guide.</summary>
    public const string WalkthroughReadyCode = "gf.ui.fairygui.walkthrough_ready_for_visual_inspection";

    /// <summary>Diagnostic emitted when the walkthrough records the first failing stage.</summary>
    public const string WalkthroughFailedCode = "gf.ui.fairygui.walkthrough_failed";

    /// <summary>Diagnostic emitted when the runtime is not using the FairyGUI walkthrough adapter.</summary>
    public const string WalkthroughAdapterUnavailableCode = "gf.ui.fairygui.walkthrough_adapter_unavailable";

    /// <summary>Diagnostic emitted when automated quit-after cleanup could not close the final walkthrough surface.</summary>
    public const string WalkthroughQuitAfterCleanupFailedCode = "gf.ui.fairygui.walkthrough_quit_after_cleanup_failed";

    private static readonly TimeSpan QuitAfterCleanupDelay = TimeSpan.Zero;

    private FairyGuiRuntimeWalkthroughStartupExtension()
    {
    }

    /// <summary>Creates the legacy walkthrough extension for explicit compatibility tests or manual fallback probes.</summary>
    public static FairyGuiRuntimeWalkthroughStartupExtension CreateForLegacyWalkthrough()
    {
        return new FairyGuiRuntimeWalkthroughStartupExtension();
    }

    /// <inheritdoc />
    public string ExtensionId => "gf-project-default-fairygui-runtime-walkthrough";

    /// <inheritdoc />
    public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

    /// <inheritdoc />
    public string DriverId => "gf.project_default.fairygui_runtime_walkthrough_driver";

    /// <inheritdoc />
    public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        return FrameworkExtensionRegistrationResult.Success(
            ExtensionId,
            relatedIds: FairyGuiAdapterProofPath.DefaultUiKeys,
            "Project Default FairyGUI walkthrough extension registered.");
    }

    /// <inheritdoc />
    public void ConfigureGodotRuntimeAdapters(Node rootNode, FrameworkRootRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(rootNode);
        ArgumentNullException.ThrowIfNull(runtime);

        if (IsHeadlessDisplayServer())
        {
            return;
        }

        runtime.ConfigureRuntimeAdapters(
            uiService: new FairyGuiRuntimeWalkthroughAdapter(
                new GodotFairyGuiRuntimeHost(rootNode),
                CreateDefaultRuntimeDefinitions()));
    }

    /// <inheritdoc />
    public async Task RunAfterBootAsync(IFrameworkContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Services.TryGet<IUiService>(out var uiService) ||
            uiService is not FairyGuiRuntimeWalkthroughAdapter walkthroughAdapter)
        {
            EmitAdapterUnavailable(context);
            return;
        }

        var result = await walkthroughAdapter
            .RunDefaultWalkthroughAsync(cancellationToken)
            ;

        if (result.Succeeded)
        {
            EmitWalkthroughReady(context, result);
            await CloseFinalSurfaceForQuitAfterAsync(context, walkthroughAdapter, result, cancellationToken)
                ;
            return;
        }

        EmitWalkthroughFailed(context, result);
    }

    /// <summary>
    /// Creates runtime definitions for both the generated Default Flow Loading UI key and the migrated FairyGUI proof keys.
    /// </summary>
    public static IReadOnlyList<FairyGuiRuntimePackageDefinition> CreateDefaultRuntimeDefinitions()
    {
        var defaultWalkthrough = FairyGuiRuntimePackageDefinition.CreateDefaultWalkthrough();
        var loadingDefinition = defaultWalkthrough
            .Single(definition => definition.UiKey == FairyGuiAdapterProofPath.LoadingUiKey);

        return Array.AsReadOnly(
        [
            new FairyGuiRuntimePackageDefinition(
                DefaultStartupSettingsKeys.DefaultLoadingUiKey,
                UiLayer.Loading,
                loadingDefinition.PackageName,
                loadingDefinition.ComponentName,
                loadingDefinition.PackageBytesPath),
            .. defaultWalkthrough
        ]);
    }

    private static void EmitAdapterUnavailable(IFrameworkContext context)
    {
        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            WalkthroughAdapterUnavailableCode,
            "FairyGUI walkthrough adapter is unavailable",
            "Project Default could not run the FairyGUI walkthrough because IUiService is not the walkthrough adapter.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["expected_adapter"] = nameof(FairyGuiRuntimeWalkthroughAdapter)
            },
            actions: WalkthroughDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static bool IsHeadlessDisplayServer()
    {
        return string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task CloseFinalSurfaceForQuitAfterAsync(
        IFrameworkContext context,
        FairyGuiRuntimeWalkthroughAdapter walkthroughAdapter,
        FairyGuiRuntimeWalkthroughResult result,
        CancellationToken cancellationToken)
    {
        if (!HasQuitAfterArgument() || result.FinalHandle is null)
        {
            return;
        }

        if (QuitAfterCleanupDelay > TimeSpan.Zero)
        {
            await Task.Delay(QuitAfterCleanupDelay, cancellationToken);
        }

        var closeResult = await walkthroughAdapter
            .CloseAsync(
                result.FinalHandle,
                new UiCloseOptions(immediate: true, reason: "fairygui-quit-after-preflight"),
                cancellationToken)
            ;

        walkthroughAdapter.ReleaseRuntimeHostForQuitAfter();

        if (closeResult.Succeeded)
        {
            return;
        }

        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            closeResult.ErrorCode ?? WalkthroughQuitAfterCleanupFailedCode,
            "FairyGUI walkthrough quit-after cleanup failed",
            closeResult.Message,
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["ui_key"] = result.FinalHandle.UiKey,
                ["instance_id"] = result.FinalHandle.InstanceId.ToString(),
                ["quit_after_cleanup"] = "failed"
            },
            actions: WalkthroughDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static bool HasQuitAfterArgument()
    {
        return System.Environment.GetCommandLineArgs()
            .Any(argument => string.Equals(argument, "--quit-after", StringComparison.OrdinalIgnoreCase));
    }

    private static void EmitWalkthroughReady(
        IFrameworkContext context,
        FairyGuiRuntimeWalkthroughResult result)
    {
        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Info,
            WalkthroughReadyCode,
            "FairyGUI walkthrough reached Home",
            "Project Default opened FairyGUI Loading and Home; click the Home learnButton to enter Guide.",
            blocksBoot: false,
            context: WalkthroughContext(result),
            actions: WalkthroughDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static void EmitWalkthroughFailed(
        IFrameworkContext context,
        FairyGuiRuntimeWalkthroughResult result)
    {
        FrameworkDiagnosticsEmitter.Emit(
            context.Diagnostics,
            FrameworkDiagnosticSeverity.Warning,
            WalkthroughFailedCode,
            "FairyGUI walkthrough failed",
            "Project Default stopped the FairyGUI walkthrough at the first failing stage; Core boot and MainMenu handoff remain non-blocked.",
            blocksBoot: false,
            context: WalkthroughContext(result),
            actions: WalkthroughDiagnosticActions(),
            relatedAdrIds: ["ADR-0009", "ADR-0016"],
            relatedTraceabilityIds: ["TR-game-concept-004", "TR-systems-index-021"]);
    }

    private static Dictionary<string, string> WalkthroughContext(FairyGuiRuntimeWalkthroughResult result)
    {
        var context = new Dictionary<string, string>
        {
            ["status"] = result.Status.ToString(),
            ["stage_count"] = result.Stages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["stages"] = string.Join(
                " > ",
                result.Stages.Select(stage => $"{stage.UiKey}:{stage.Status}"))
        };

        if (result.FinalHandle is not null)
        {
            context["final_ui_key"] = result.FinalHandle.UiKey;
        }

        if (!string.IsNullOrWhiteSpace(result.TriggerChildName))
        {
            context["trigger_child_name"] = result.TriggerChildName;
        }

        var firstFailure = result.Stages.FirstOrDefault(stage => stage.Status == FairyGuiRuntimeWalkthroughStageStatus.Failed);
        if (firstFailure is not null)
        {
            context["first_failed_ui_key"] = firstFailure.UiKey;
            context["first_failed_package"] = firstFailure.PackageName;
            context["first_failed_component"] = firstFailure.ComponentName;
            context["first_failed_error_code"] = firstFailure.ErrorCode ?? result.ErrorCode ?? WalkthroughFailedCode;
            context["first_failed_message"] = firstFailure.Message;
        }

        return context;
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> WalkthroughDiagnosticActions()
    {
        return
        [
            new FrameworkDiagnosticAction(
                "Run FairyGUI runtime walkthrough",
                "Manually verify Loading, Home, then click Home's learnButton and verify Guide visibility.",
                command: null,
                documentPath: "ccgs-data/production/qa/evidence/s4-09-fix-02-fairygui-runtime-walkthrough.md")
        ];
    }
}
