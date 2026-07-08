namespace GameFrameworkAtGodot.Core;

/// <summary>
/// GF-RESOURCE validation state represented at the GF-NETWORK handoff boundary.
/// </summary>
public enum NetworkResourcePatchValidationState
{
    /// <summary>No resource validation result has been supplied.</summary>
    NotRequested = 0,

    /// <summary>Candidate is waiting for GF-RESOURCE validation.</summary>
    Pending = 1,

    /// <summary>GF-RESOURCE validation reported a failure.</summary>
    Failed = 2,

    /// <summary>GF-RESOURCE validation passed, but activation remains outside GF-NETWORK.</summary>
    Passed = 3
}
