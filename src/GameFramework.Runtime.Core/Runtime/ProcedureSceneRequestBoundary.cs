namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Procedure-facing helper that routes scene requests through ISceneService only.
/// </summary>
public static class ProcedureSceneRequestBoundary
{
    /// <summary>
    /// Requests a scene by stable key from a Procedure context without calling Godot scene APIs.
    /// </summary>
    public static Task<SceneRequestResult> RequestSceneAsync(
        IFrameworkContext context,
        string? sceneKey,
        string? requesterProcedureId,
        string? reason,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return RequestSceneAsync(
            context,
            new SceneRequest(sceneKey, requesterProcedureId, reason),
            cancellationToken);
    }

    /// <summary>
    /// Requests a scene through the context-owned scene service.
    /// </summary>
    public static Task<SceneRequestResult> RequestSceneAsync(
        IFrameworkContext context,
        SceneRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!context.Services.TryGet<ISceneService>(out var sceneService))
        {
            var missingService = SceneRequestResult.SceneServiceUnavailable(request);
            SceneRequestDiagnostics.Emit(
                context.Diagnostics,
                FrameworkDiagnosticSeverity.Warning,
                missingService.ErrorCode!,
                "Scene service is unavailable",
                missingService.Message,
                request);
            return Task.FromResult(missingService);
        }

        return sceneService.RequestSceneAsync(request, cancellationToken);
    }
}
