namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain scene request payload passed from Procedures to the scene service boundary.
/// </summary>
public sealed record SceneRequest
{
    /// <summary>Creates a scene request for a stable scene key.</summary>
    public SceneRequest(string? sceneKey, string? requesterProcedureId = null, string? reason = null)
    {
        SceneKey = string.IsNullOrWhiteSpace(sceneKey) ? string.Empty : sceneKey.Trim();
        RequesterProcedureId = string.IsNullOrWhiteSpace(requesterProcedureId) ? null : requesterProcedureId.Trim();
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>Gets the requested stable scene key.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the Procedure id that requested the scene, when available.</summary>
    public string? RequesterProcedureId { get; }

    /// <summary>Gets optional plain diagnostic context for why the request was made.</summary>
    public string? Reason { get; }
}
