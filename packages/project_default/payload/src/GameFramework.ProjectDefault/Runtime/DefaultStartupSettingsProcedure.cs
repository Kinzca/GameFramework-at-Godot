using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

internal sealed class DefaultStartupSettingsProcedure : IProcedure
{
    public const string MissingStartupStateServiceCode = "gf.default_flow.config.startup_state_missing";

    public string ProcedureId => DefaultFlowProcedureIds.ConfigSettings;

    public Task<bool> CanEnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transition);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(true);
    }

    public Task EnterAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transition);
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Services.TryGet<IConfigService>(out var configService))
        {
            DefaultStartupSettingsReader.ReportMissingConfigService(context.Diagnostics);
            throw new InvalidOperationException("Default startup config phase requires IConfigService.");
        }

        if (!context.Services.TryGet<IDefaultStartupSettingsState>(out var startupState))
        {
            ReportMissingStartupStateService(context.Diagnostics);
            throw new InvalidOperationException("Default startup config phase requires IDefaultStartupSettingsState.");
        }

        var settings = DefaultStartupSettingsReader.Read(configService, context.Diagnostics);
        startupState.Store(settings);
        return Task.CompletedTask;
    }

    public Task<bool> CanExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transition);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(true);
    }

    public Task ExitAsync(
        IFrameworkContext context,
        ProcedureTransitionContext transition,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(transition);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task TickAsync(
        IFrameworkContext context,
        TimeSpan deltaTime,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static void ReportMissingStartupStateService(IFrameworkDiagnostics diagnostics)
    {
        FrameworkDiagnosticsEmitter.Emit(
            diagnostics,
            FrameworkDiagnosticSeverity.Error,
            MissingStartupStateServiceCode,
            "Project Default startup state service is missing",
            "Project Default startup config phase requires IDefaultStartupSettingsState to record generated startup settings.",
            blocksBoot: false,
            context: new Dictionary<string, string>
            {
                ["phase"] = DefaultFlowProcedureIds.ConfigSettings,
                ["service_type"] = nameof(IDefaultStartupSettingsState)
            },
            actions:
            [
                new FrameworkDiagnosticAction(
                    "Register Project Default startup state",
                    "Enable DefaultFlowStartupExtension or call DefaultFlowProcedureRegistrar.EnsureStartupStateService before Project Default procedure registration.",
                    command: null,
                    documentPath: "ccgs-data/project-docs/architecture/adr-0004-procedure-fsm-startup-flow.md")
            ],
            relatedAdrIds: ["ADR-0004", "ADR-0006", "ADR-0016"],
            relatedTraceabilityIds: ["TR-systems-index-006", "TR-systems-index-017", "TR-systems-index-021"]);
    }
}
