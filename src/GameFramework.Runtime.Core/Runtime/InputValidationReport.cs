namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation report for an input profile.
/// </summary>
public sealed record InputValidationReport
{
    /// <summary>Creates an input validation report.</summary>
    public InputValidationReport(
        string profileId,
        InputValidationStatus status,
        IReadOnlyList<InputValidationIssue>? issues)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Input validation status must be defined.");
        }

        ProfileId = InputActionKey.TryNormalize(profileId, out var normalizedProfileId)
            ? normalizedProfileId
            : "[redacted]";
        Status = status;
        Issues = Array.AsReadOnly((issues ?? Array.Empty<InputValidationIssue>()).ToArray());
    }

    /// <summary>Gets the normalized profile id.</summary>
    public string ProfileId { get; }

    /// <summary>Gets the validation status.</summary>
    public InputValidationStatus Status { get; }

    /// <summary>Gets validation issues as plain data.</summary>
    public IReadOnlyList<InputValidationIssue> Issues { get; }

    /// <summary>Gets whether the profile can be used without validation errors.</summary>
    public bool Succeeded => Status == InputValidationStatus.Valid;

    /// <summary>Creates a fallback validation report.</summary>
    public static InputValidationReport Fallback(string profileId, string message)
    {
        return new InputValidationReport(
            profileId,
            InputValidationStatus.Fallback,
            [
                new InputValidationIssue(
                    InputValidationSeverity.Warning,
                    "gf.input.profile.fallback",
                    message)
            ]);
    }

    /// <summary>Creates a successful validation report.</summary>
    public static InputValidationReport Valid(string profileId)
    {
        return new InputValidationReport(profileId, InputValidationStatus.Valid, issues: null);
    }

    /// <summary>Creates an invalid validation report from structured issues.</summary>
    public static InputValidationReport Invalid(string profileId, IReadOnlyList<InputValidationIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        if (issues.Count == 0)
        {
            throw new ArgumentException("Invalid input validation reports require at least one issue.", nameof(issues));
        }

        return new InputValidationReport(profileId, InputValidationStatus.Invalid, issues);
    }
}
