namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for input profile apply requests.
/// </summary>
public enum InputProfileApplyStatus
{
    /// <summary>The profile was applied by a concrete adapter.</summary>
    Applied = 0,

    /// <summary>The Core fallback handled the request as a diagnostic no-op.</summary>
    Fallback = 1,

    /// <summary>The requested profile id is invalid.</summary>
    InvalidProfile = 2,

    /// <summary>The requested profile is unknown to the active adapter.</summary>
    UnknownProfile = 3,

    /// <summary>The active adapter failed to apply the profile.</summary>
    Failed = 4
}
