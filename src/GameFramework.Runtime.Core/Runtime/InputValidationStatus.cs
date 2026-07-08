namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain validation status for input profile checks.
/// </summary>
public enum InputValidationStatus
{
    /// <summary>The profile is valid.</summary>
    Valid = 0,

    /// <summary>The active fallback service cannot fully validate adapter-owned bindings.</summary>
    Fallback = 1,

    /// <summary>The profile is invalid.</summary>
    Invalid = 2
}
