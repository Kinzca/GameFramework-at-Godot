namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for failed input binding validation.
/// </summary>
public sealed record InputBindingValidationFailedEvent(
    string ProfileId,
    string ActionKey,
    string DiagnosticCode,
    string Message);
