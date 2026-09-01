using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain Project Default startup Procedure graph that can be registered through Core Procedure contracts.
/// </summary>
public sealed class DefaultFlowProcedureGraph
{
    private DefaultFlowProcedureGraph(IReadOnlyList<DefaultFlowProcedureStep> steps, string startProcedureId)
    {
        Steps = CopyAndValidateSteps(steps);
        StartProcedureId = ProcedureDescriptor.RequireProcedureId(startProcedureId);
        if (!Steps.Any(step => string.Equals(step.ProcedureId, StartProcedureId, StringComparison.Ordinal)))
        {
            throw new ArgumentException("The start Procedure id must exist in the graph.", nameof(startProcedureId));
        }

        ProcedureIds = Array.AsReadOnly(Steps.Select(step => step.ProcedureId).ToArray());
        Descriptors = Array.AsReadOnly(Steps
            .Select(CreateDescriptor)
            .ToArray());
    }

    /// <summary>Gets the first Procedure id selected for startup.</summary>
    public string StartProcedureId { get; }

    /// <summary>Gets graph steps in deterministic startup order.</summary>
    public IReadOnlyList<DefaultFlowProcedureStep> Steps { get; }

    /// <summary>Gets the stable Procedure ids in deterministic startup order.</summary>
    public IReadOnlyList<string> ProcedureIds { get; }

    /// <summary>Gets plain Project Default descriptors for graph registration.</summary>
    public IReadOnlyList<ProcedureDescriptor> Descriptors { get; }

    /// <summary>Creates the built-in Project Default startup graph.</summary>
    public static DefaultFlowProcedureGraph CreateDefault()
    {
        return new DefaultFlowProcedureGraph(
            [
                new DefaultFlowProcedureStep(DefaultFlowProcedureIds.Bootstrap, DefaultFlowProcedureIds.ConfigSettings),
                new DefaultFlowProcedureStep(DefaultFlowProcedureIds.ConfigSettings, DefaultFlowProcedureIds.Loading),
                new DefaultFlowProcedureStep(DefaultFlowProcedureIds.Loading, DefaultFlowProcedureIds.EnterMain),
                new DefaultFlowProcedureStep(DefaultFlowProcedureIds.EnterMain, nextProcedureId: null)
            ],
            DefaultFlowProcedureIds.Bootstrap);
    }

    /// <summary>Returns whether the graph owns the supplied Procedure id.</summary>
    public bool ContainsProcedure(string procedureId)
    {
        var validatedProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);
        return ProcedureIds.Any(id => string.Equals(id, validatedProcedureId, StringComparison.Ordinal));
    }

    private static ProcedureDescriptor CreateDescriptor(DefaultFlowProcedureStep step)
    {
        return new ProcedureDescriptor(
            step.ProcedureId,
            FrameworkPackageCategory.ProjectDefault,
            requiredForCoreBoot: false,
            requiredServices: string.Equals(
                step.ProcedureId,
                DefaultFlowProcedureIds.ConfigSettings,
                StringComparison.Ordinal)
                ? [typeof(IConfigService), typeof(IDefaultStartupSettingsState)]
                : [],
            optionalServices: [typeof(IDiagnosticsService)]);
    }

    private static IReadOnlyList<DefaultFlowProcedureStep> CopyAndValidateSteps(
        IReadOnlyList<DefaultFlowProcedureStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0)
        {
            throw new ArgumentException("Default flow graph must contain at least one Procedure step.", nameof(steps));
        }

        var copy = steps.ToArray();
        if (copy.Any(step => step is null))
        {
            throw new ArgumentException("Default flow graph steps must not contain null entries.", nameof(steps));
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in copy)
        {
            if (!ids.Add(step.ProcedureId))
            {
                throw new ArgumentException($"Duplicate default flow Procedure id: {step.ProcedureId}", nameof(steps));
            }
        }

        foreach (var step in copy)
        {
            if (step.NextProcedureId is not null && !ids.Contains(step.NextProcedureId))
            {
                throw new ArgumentException(
                    $"Default flow step {step.ProcedureId} points to unknown Procedure id {step.NextProcedureId}.",
                    nameof(steps));
            }
        }

        return Array.AsReadOnly(copy);
    }
}
