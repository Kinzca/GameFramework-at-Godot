namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines how adapter-backed pooled items handle ready-style re-entry work.
/// </summary>
public enum PoolReadyPolicy
{
    /// <summary>Use explicit pool rent and return hooks only.</summary>
    UsePoolHooks = 0,

    /// <summary>Ask the scene-node lifecycle adapter to request ready before each rent re-entry.</summary>
    RequestReadyBeforeRent = 1
}
