namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation issue emitted for input profiles and fallback input states.
/// </summary>
public sealed record InputValidationIssue
{
    /// <summary>Creates an input validation issue.</summary>
    public InputValidationIssue(InputValidationSeverity severity, string code, string message)
    {
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), "Input validation severity must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Severity = severity;
        Code = code.Trim();
        Message = message.Trim();
    }

    /// <summary>Gets the issue severity.</summary>
    public InputValidationSeverity Severity { get; }

    /// <summary>Gets the stable diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Gets the human-readable issue message.</summary>
    public string Message { get; }
}
