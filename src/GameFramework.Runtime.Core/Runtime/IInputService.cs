namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Core-owned input contract used by procedures, UI, default flow, and game systems.
/// </summary>
public interface IInputService : IFrameworkService
{
    /// <summary>Gets the active input profile id.</summary>
    string ActiveProfileId { get; }

    /// <summary>Gets the current input device family.</summary>
    InputDeviceFamily CurrentDeviceFamily { get; }

    /// <summary>Gets whether the resolved service is the Core fallback.</summary>
    InputFallbackStatus FallbackStatus { get; }

    /// <summary>Gets the current action snapshot for a stable action key.</summary>
    InputActionState GetActionState(string actionKey);

    /// <summary>Returns whether the action is currently pressed.</summary>
    bool IsActionPressed(string actionKey);

    /// <summary>Returns whether the action was pressed in the current adapter snapshot.</summary>
    bool WasActionPressedThisFrame(string actionKey);

    /// <summary>Returns whether the action was released in the current adapter snapshot.</summary>
    bool WasActionReleasedThisFrame(string actionKey);

    /// <summary>Reads a normalized axis using negative and positive action keys.</summary>
    float GetAxis(string negativeActionKey, string positiveActionKey);

    /// <summary>Reads a normalized two-axis vector using stable action keys.</summary>
    InputVector2 GetVector(
        string leftActionKey,
        string rightActionKey,
        string upActionKey,
        string downActionKey);

    /// <summary>Attempts to resolve a prompt glyph key for an action.</summary>
    bool TryGetPromptGlyphKey(string actionKey, out string glyphKey);

    /// <summary>Validates an input profile using the active adapter boundary.</summary>
    InputValidationReport ValidateProfile(InputProfileDescriptor profile);

    /// <summary>Applies an input profile by id.</summary>
    Task<InputProfileApplyResult> ApplyProfileAsync(string profileId, CancellationToken cancellationToken);
}
