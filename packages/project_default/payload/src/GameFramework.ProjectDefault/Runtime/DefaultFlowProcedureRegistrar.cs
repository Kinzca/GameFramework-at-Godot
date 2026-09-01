using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Registers the Project Default procedure graph through the Core Procedure contract.
/// </summary>
public static class DefaultFlowProcedureRegistrar
{
    /// <summary>Stable Project Default extension id for startup-flow registration.</summary>
    public const string ExtensionId = "gf-default-flow";

    /// <summary>Stable diagnostic code for duplicate default Procedure ids.</summary>
    public const string DuplicateProcedureCode = "gf.default_flow.procedure.duplicate";

    /// <summary>Stable diagnostic code for rejected default flow registration.</summary>
    public const string RegistrationRejectedCode = "gf.default_flow.registration_rejected";

    /// <summary>Registers the built-in Project Default startup graph.</summary>
    public static FrameworkExtensionRegistrationResult RegisterDefaultFlow(IProcedureService procedureService)
    {
        return RegisterDefaultFlow(procedureService, DefaultFlowProcedureGraph.CreateDefault());
    }

    /// <summary>Ensures the Project Default startup settings state service is registered.</summary>
    public static void EnsureStartupStateService(IServiceRegistry services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.TryGet<IDefaultStartupSettingsState>(out _))
        {
            return;
        }

        services.Register<IDefaultStartupSettingsState>(
            new DefaultStartupSettingsState(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false));
    }

    /// <summary>Registers a Project Default startup graph.</summary>
    public static FrameworkExtensionRegistrationResult RegisterDefaultFlow(
        IProcedureService procedureService,
        DefaultFlowProcedureGraph graph)
    {
        ArgumentNullException.ThrowIfNull(procedureService);
        ArgumentNullException.ThrowIfNull(graph);

        var existingDefaultIds = procedureService.Procedures
            .Where(descriptor => graph.ContainsProcedure(descriptor.ProcedureId))
            .Select(descriptor => descriptor.ProcedureId)
            .ToArray();
        if (existingDefaultIds.Length > 0)
        {
            return Failure(
                graph,
                DuplicateProcedureCode,
                $"Default flow Procedure ids are already registered: {string.Join(", ", existingDefaultIds)}.");
        }

        try
        {
            procedureService.ConfigureStartProcedure(graph.StartProcedureId);
            foreach (var descriptor in graph.Descriptors)
            {
                procedureService.RegisterProcedure(descriptor, CreateProcedure(descriptor.ProcedureId));
            }
        }
        catch (InvalidOperationException ex)
        {
            return Failure(graph, RegistrationRejectedCode, ex.Message);
        }

        return FrameworkExtensionRegistrationResult.Success(
            ExtensionId,
            graph.ProcedureIds,
            "Project Default procedure graph registered.");
    }

    private static FrameworkExtensionRegistrationResult Failure(
        DefaultFlowProcedureGraph graph,
        string diagnosticCode,
        string message)
    {
        return FrameworkExtensionRegistrationResult.Failure(
            ExtensionId,
            graph.ProcedureIds,
            diagnosticCode,
            message);
    }

    private static IProcedure CreateProcedure(string procedureId)
    {
        return string.Equals(procedureId, DefaultFlowProcedureIds.ConfigSettings, StringComparison.Ordinal)
            ? new DefaultStartupSettingsProcedure()
            : new DefaultFlowProcedure(procedureId);
    }
}
