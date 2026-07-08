namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Defines the parent or inactive-container policy used by adapter-backed pools.
/// </summary>
public enum PoolParentPolicy
{
    /// <summary>The pool does not need a parent container.</summary>
    NotApplicable = 0,

    /// <summary>The implementation owns the inactive parent/container choice.</summary>
    AdapterControlled = 1,

    /// <summary>The implementation keeps returned items under a framework-owned inactive container.</summary>
    KeepInactiveParent = 2,

    /// <summary>The caller may provide a plain parent hint that the adapter resolves locally.</summary>
    CallerSuppliedParentHint = 3
}
