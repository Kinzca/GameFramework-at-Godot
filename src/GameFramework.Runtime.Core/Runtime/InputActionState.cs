namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain action state snapshot returned by the input service.
/// </summary>
public sealed record InputActionState
{
    /// <summary>Creates an input action state.</summary>
    public InputActionState(
        string actionKey,
        bool pressed,
        bool pressedThisFrame,
        bool releasedThisFrame,
        float strength,
        InputActionStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Input action status must be defined.");
        }

        if (float.IsNaN(strength) || strength < 0f || strength > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(strength), "Input action strength must be finite and normalized.");
        }

        ArgumentNullException.ThrowIfNull(message);
        ValidateInvariants(status, errorCode);

        Status = status;
        ActionKey = InputActionKey.TryNormalize(actionKey, out var normalizedKey) ? normalizedKey : "[redacted]";
        Pressed = pressed;
        PressedThisFrame = pressedThisFrame;
        ReleasedThisFrame = releasedThisFrame;
        Strength = strength;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the normalized action key or a redacted placeholder for invalid input.</summary>
    public string ActionKey { get; }

    /// <summary>Gets whether the action is currently pressed.</summary>
    public bool Pressed { get; }

    /// <summary>Gets whether the action was pressed in the current adapter snapshot.</summary>
    public bool PressedThisFrame { get; }

    /// <summary>Gets whether the action was released in the current adapter snapshot.</summary>
    public bool ReleasedThisFrame { get; }

    /// <summary>Gets the normalized action strength.</summary>
    public float Strength { get; }

    /// <summary>Gets the action read status.</summary>
    public InputActionStatus Status { get; }

    /// <summary>Gets the diagnostic code when the action read is not available.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates an unavailable fallback state.</summary>
    public static InputActionState FallbackUnavailable(string actionKey)
    {
        return new InputActionState(
            actionKey,
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 0f,
            InputActionStatus.FallbackUnavailable,
            "gf.input.adapter.unavailable",
            "No concrete input adapter is registered for this action key.");
    }

    /// <summary>Creates an invalid-key state.</summary>
    public static InputActionState InvalidKey(string? actionKey)
    {
        return new InputActionState(
            actionKey ?? string.Empty,
            pressed: false,
            pressedThisFrame: false,
            releasedThisFrame: false,
            strength: 0f,
            InputActionStatus.InvalidKey,
            "gf.input.action.invalid",
            "Input action key is invalid.");
    }

    private static void ValidateInvariants(InputActionStatus status, string? errorCode)
    {
        if (status == InputActionStatus.Available)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Available input states cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Unavailable input states must include a stable error code.", nameof(errorCode));
        }
    }
}
