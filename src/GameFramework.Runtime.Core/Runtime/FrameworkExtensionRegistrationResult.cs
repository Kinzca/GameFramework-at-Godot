namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned by a non-Core extension registration boundary.
/// </summary>
public sealed record FrameworkExtensionRegistrationResult
{
    /// <summary>Creates an extension registration result.</summary>
    public FrameworkExtensionRegistrationResult(
        bool succeeded,
        string extensionId,
        IReadOnlyList<string> relatedIds,
        string? diagnosticCode,
        string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);
        ArgumentNullException.ThrowIfNull(relatedIds);

        Succeeded = succeeded;
        ExtensionId = extensionId;
        RelatedIds = Array.AsReadOnly(relatedIds
            .Select(RequireRelatedId)
            .ToArray());
        DiagnosticCode = diagnosticCode;
        Message = message ?? "";
    }

    /// <summary>Gets whether extension registration completed.</summary>
    public bool Succeeded { get; }

    /// <summary>Gets the stable extension id that produced this result.</summary>
    public string ExtensionId { get; }

    /// <summary>Gets related stable ids such as Procedure ids.</summary>
    public IReadOnlyList<string> RelatedIds { get; }

    /// <summary>Gets a stable diagnostic code when registration fails.</summary>
    public string? DiagnosticCode { get; }

    /// <summary>Gets a plain registration summary or failure message.</summary>
    public string Message { get; }

    /// <summary>Creates a successful extension registration result.</summary>
    public static FrameworkExtensionRegistrationResult Success(
        string extensionId,
        IReadOnlyList<string> relatedIds,
        string message)
    {
        return new FrameworkExtensionRegistrationResult(
            succeeded: true,
            extensionId,
            relatedIds,
            diagnosticCode: null,
            message);
    }

    /// <summary>Creates a failed extension registration result.</summary>
    public static FrameworkExtensionRegistrationResult Failure(
        string extensionId,
        IReadOnlyList<string> relatedIds,
        string diagnosticCode,
        string message)
    {
        return new FrameworkExtensionRegistrationResult(
            succeeded: false,
            extensionId,
            relatedIds,
            diagnosticCode,
            message);
    }

    private static string RequireRelatedId(string relatedId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relatedId);
        return relatedId;
    }
}
