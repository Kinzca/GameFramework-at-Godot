namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain scene request result that intentionally does not expose Godot resource paths or objects.
/// </summary>
public sealed record SceneRequestResult
{
    private SceneRequestResult(
        bool succeeded,
        string sceneKey,
        SceneRequestStatus status,
        string? errorCode,
        string message,
        string? requesterProcedureId,
        bool transitionClaimed)
    {
        ArgumentNullException.ThrowIfNull(message);

        Succeeded = succeeded;
        SceneKey = NormalizeSceneKeyForPayload(sceneKey);
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
        RequesterProcedureId = string.IsNullOrWhiteSpace(requesterProcedureId) ? null : requesterProcedureId.Trim();
        TransitionClaimed = transitionClaimed;
    }

    /// <summary>Gets whether the request was accepted by the Core boundary.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the stable scene key, redacted when the input looked like an unsafe host or remote value.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the plain boundary status.</summary>
    public SceneRequestStatus Status { get; }

    /// <summary>Gets a stable diagnostic code when the request failed.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable plain message.</summary>
    public string Message { get; }

    /// <summary>Gets the Procedure id that requested the scene, when available.</summary>
    public string? RequesterProcedureId { get; }

    /// <summary>Gets whether this result claims that a real scene transition happened.</summary>
    public bool TransitionClaimed { get; }

    /// <summary>Creates a successful boundary-only resolution result.</summary>
    public static SceneRequestResult Resolved(SceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: true,
            request.SceneKey,
            SceneRequestStatus.Resolved,
            errorCode: null,
            "Scene request resolved through the local catalog; no scene transition was executed.",
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a rejected request result from scene-key resolution diagnostics.</summary>
    public static SceneRequestResult Rejected(SceneRequest request, string? errorCode, string message)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.Rejected,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.scene.request.rejected" : errorCode,
            message,
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a missing scene service result.</summary>
    public static SceneRequestResult SceneServiceUnavailable(SceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.SceneServiceUnavailable,
            "gf.scene.service.missing",
            "Scene request failed because ISceneService is not registered in the framework context.",
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a missing resolver result.</summary>
    public static SceneRequestResult SceneResolverUnavailable(SceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.SceneResolverUnavailable,
            "gf.scene.resolver.missing",
            "Scene request failed because ISceneKeyResolver is not available to the scene service.",
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a successful adapter transition result.</summary>
    public static SceneRequestResult TransitionCompleted(SceneRequest request, string message, bool transitionClaimed)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: true,
            request.SceneKey,
            SceneRequestStatus.TransitionCompleted,
            errorCode: null,
            message,
            request.RequesterProcedureId,
            transitionClaimed);
    }

    /// <summary>Creates a failed adapter transition result.</summary>
    public static SceneRequestResult TransitionFailed(SceneRequest request, string? errorCode, string message)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.TransitionFailed,
            string.IsNullOrWhiteSpace(errorCode) ? "gf.scene.transition.failed" : errorCode,
            message,
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a deterministic concurrent-transition rejection result.</summary>
    public static SceneRequestResult TransitionInProgress(SceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.TransitionInProgress,
            "gf.scene.transition.in_progress",
            "Scene request rejected because another scene transition is already in progress.",
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    /// <summary>Creates a deterministic duplicate active-scene rejection result.</summary>
    public static SceneRequestResult AlreadyActive(SceneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new SceneRequestResult(
            succeeded: false,
            request.SceneKey,
            SceneRequestStatus.AlreadyActive,
            "gf.scene.transition.already_active",
            "Scene request rejected because the requested scene key is already active.",
            request.RequesterProcedureId,
            transitionClaimed: false);
    }

    private static string NormalizeSceneKeyForPayload(string? sceneKey)
    {
        if (string.IsNullOrWhiteSpace(sceneKey))
        {
            return string.Empty;
        }

        var normalized = sceneKey.Trim();
        return SceneKeyValidation.IsUnsafeDiagnosticContext(normalized) ? "[redacted]" : normalized;
    }
}
