namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable status for staged resource patch handoff evaluation.
/// </summary>
public enum NetworkResourcePatchHandoffStatus
{
    /// <summary>The candidate cannot be handed off safely.</summary>
    Ineligible = 0,

    /// <summary>A staged candidate exists, but required eligibility checks have not passed.</summary>
    DownloadStaged = 1,

    /// <summary>The candidate passed pre-validation gates and can be handed to GF-RESOURCE validation.</summary>
    HandoffEligible = 2,

    /// <summary>The candidate is eligible and awaits GF-RESOURCE validation.</summary>
    ResourceValidationPending = 3,

    /// <summary>GF-RESOURCE validation reported a failure and activation remains disabled.</summary>
    ResourceValidationFailed = 4,

    /// <summary>Validation passed, but patch activation remains deferred to GF-RESOURCE.</summary>
    ActivationDeferred = 5
}
