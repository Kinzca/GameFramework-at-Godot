namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain result returned when applying an input profile.
/// </summary>
public sealed record InputProfileApplyResult
{
    /// <summary>Creates an input profile apply result.</summary>
    public InputProfileApplyResult(
        string profileId,
        InputProfileApplyStatus status,
        string? errorCode,
        string message)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Input profile apply status must be defined.");
        }

        ArgumentNullException.ThrowIfNull(message);
        ValidateInvariants(status, errorCode);

        ProfileId = InputActionKey.TryNormalize(profileId, out var normalizedProfileId) ? normalizedProfileId : "[redacted]";
        Status = status;
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the normalized profile id or a redacted placeholder for invalid input.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the apply status.</summary>
    public InputProfileApplyStatus Status { get; }

    /// <summary>Gets whether the profile was applied by a concrete adapter.</summary>
    public bool Succeeded => Status == InputProfileApplyStatus.Applied;

    /// <summary>Gets the diagnostic code when the profile was not applied.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the human-readable result message.</summary>
    public string Message { get; }

    /// <summary>Creates a fallback apply result.</summary>
    public static InputProfileApplyResult Fallback(string profileId)
    {
        return new InputProfileApplyResult(
            profileId,
            InputProfileApplyStatus.Fallback,
            "gf.input.profile.fallback",
            "No concrete input adapter is registered to apply input profiles.");
    }

    /// <summary>Creates an invalid-profile result.</summary>
    public static InputProfileApplyResult InvalidProfile(string? profileId)
    {
        return new InputProfileApplyResult(
            profileId ?? string.Empty,
            InputProfileApplyStatus.InvalidProfile,
            "gf.input.profile.invalid",
            "Input profile id is invalid.");
    }

    /// <summary>Creates an unknown-profile result.</summary>
    public static InputProfileApplyResult UnknownProfile(string profileId)
    {
        return new InputProfileApplyResult(
            profileId,
            InputProfileApplyStatus.UnknownProfile,
            "gf.input.profile.unknown",
            "Input profile id is not registered in the active input boundary.");
    }

    private static void ValidateInvariants(InputProfileApplyStatus status, string? errorCode)
    {
        if (status == InputProfileApplyStatus.Applied)
        {
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                throw new ArgumentException("Successful input profile apply results cannot include an error code.", nameof(errorCode));
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(errorCode))
        {
            throw new ArgumentException("Failed input profile apply results must include a stable error code.", nameof(errorCode));
        }
    }
}
