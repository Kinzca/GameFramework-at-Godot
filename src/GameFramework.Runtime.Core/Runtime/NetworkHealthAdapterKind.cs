namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Classifies the implementation currently registered behind one GF-NETWORK contract.
/// </summary>
public enum NetworkHealthAdapterKind
{
    /// <summary>The adapter kind cannot be determined.</summary>
    Unknown = 0,

    /// <summary>No service is registered for the contract.</summary>
    Missing = 1,

    /// <summary>The Core offline fallback is active.</summary>
    Fallback = 2,

    /// <summary>A Project Default, Optional, or project-specific adapter is active.</summary>
    Concrete = 3
}
