namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain scene key resolution result returned before any Godot resource is loaded.
/// </summary>
public sealed record SceneKeyResolutionResult
{
    private SceneKeyResolutionResult(
        bool succeeded,
        string sceneKey,
        string? path,
        string? expectedType,
        string? diagnosticName,
        string? displayName,
        string? errorCode,
        string message,
        SceneKeyValidationDiagnostic? diagnostic)
    {
        ArgumentNullException.ThrowIfNull(message);

        Succeeded = succeeded;
        SceneKey = sceneKey.Trim();
        Path = path;
        ExpectedType = expectedType;
        DiagnosticName = diagnosticName;
        DisplayName = displayName;
        ErrorCode = errorCode;
        Message = message;
        Diagnostic = diagnostic;
    }

    /// <summary>Gets whether the scene key resolved to a catalog entry.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the requested stable scene key.</summary>
    public string SceneKey { get; }

    /// <summary>Gets the catalog-owned local resource path when resolution succeeds.</summary>
    public string? Path { get; }

    /// <summary>Gets plain expected scene type metadata when resolution succeeds.</summary>
    public string? ExpectedType { get; }

    /// <summary>Gets optional diagnostic metadata when resolution succeeds.</summary>
    public string? DiagnosticName { get; }

    /// <summary>Gets optional display metadata when resolution succeeds.</summary>
    public string? DisplayName { get; }

    /// <summary>Gets a stable error code when resolution fails.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets a human-readable resolution message.</summary>
    public string Message { get; }

    /// <summary>Gets the structured validation diagnostic when resolution fails.</summary>
    public SceneKeyValidationDiagnostic? Diagnostic { get; }

    /// <summary>Creates a successful resolution result from a catalog entry.</summary>
    public static SceneKeyResolutionResult Success(SceneCatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new SceneKeyResolutionResult(
            true,
            entry.SceneKey,
            entry.Path,
            entry.ExpectedType,
            entry.DiagnosticName,
            entry.DisplayName,
            errorCode: null,
            message: "Scene key resolved.",
            diagnostic: null);
    }

    /// <summary>Creates a failure result for an unknown scene key.</summary>
    public static SceneKeyResolutionResult Unknown(string sceneKey)
    {
        var diagnostic = SceneKeyValidation.CreateUnknownSceneKeyDiagnostic(sceneKey);
        return new SceneKeyResolutionResult(
            false,
            string.IsNullOrWhiteSpace(sceneKey) ? string.Empty : sceneKey.Trim(),
            path: null,
            expectedType: null,
            diagnosticName: null,
            displayName: null,
            errorCode: diagnostic.Code,
            message: diagnostic.Message,
            diagnostic: diagnostic);
    }

    /// <summary>Creates a failure result from a validation diagnostic.</summary>
    public static SceneKeyResolutionResult Failure(string? sceneKey, SceneKeyValidationDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return new SceneKeyResolutionResult(
            false,
            string.IsNullOrWhiteSpace(sceneKey) ? string.Empty : sceneKey.Trim(),
            path: null,
            expectedType: null,
            diagnosticName: null,
            displayName: null,
            errorCode: diagnostic.Code,
            message: diagnostic.Message,
            diagnostic: diagnostic);
    }
}
