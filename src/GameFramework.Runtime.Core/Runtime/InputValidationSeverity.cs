namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain severity for input profile validation issues.
/// </summary>
public enum InputValidationSeverity
{
    /// <summary>Informational note.</summary>
    Info = 0,

    /// <summary>Warning that does not block Core boot.</summary>
    Warning = 1,

    /// <summary>Error that makes the profile unusable.</summary>
    Error = 2
}
