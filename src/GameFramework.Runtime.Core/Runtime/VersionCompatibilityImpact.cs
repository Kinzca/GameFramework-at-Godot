namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Runtime or release impact for a version compatibility issue.
/// </summary>
public enum VersionCompatibilityImpact
{
    /// <summary>No runtime or release impact.</summary>
    None = 0,

    /// <summary>The issue only affects diagnostics or evidence.</summary>
    DiagnosticsOnly = 1,

    /// <summary>The issue blocks Core boot.</summary>
    BlocksCoreBoot = 2,

    /// <summary>The issue blocks resource manifest or patch activation.</summary>
    BlocksResourceActivation = 3,

    /// <summary>The issue blocks endpoint activation for a future transport boundary.</summary>
    BlocksEndpointActivation = 4,

    /// <summary>The issue blocks release validation.</summary>
    BlocksReleaseValidation = 5
}
