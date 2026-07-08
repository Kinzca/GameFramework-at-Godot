namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines how mutable pooled items are reset before reuse.
/// </summary>
public enum PoolResetPolicy
{
    /// <summary>No reset hook is required before an item becomes available again.</summary>
    None = 0,

    /// <summary>Use a reset hook when the pool implementation provides one.</summary>
    TryResetOnReturn = 1,

    /// <summary>Require a reset hook and reject descriptors without one in concrete implementations.</summary>
    RequireResetOnReturn = 2,

    /// <summary>Retire an item if reset fails instead of returning it to the available stack.</summary>
    RetireOnResetFailure = 3
}
