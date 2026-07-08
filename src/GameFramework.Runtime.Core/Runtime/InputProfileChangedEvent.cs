namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain event payload for input profile changes.
/// </summary>
public sealed record InputProfileChangedEvent(
    string PreviousProfileId,
    string CurrentProfileId,
    InputProfileApplyStatus Status);
