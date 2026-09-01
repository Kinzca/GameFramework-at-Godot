using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

internal sealed class DefaultFlowProcedure : IProcedure
{
    public DefaultFlowProcedure(string procedureId)
    {
        ProcedureId = ProcedureDescriptor.RequireProcedureId(procedureId);
    }

    public string ProcedureId { get; }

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
}
