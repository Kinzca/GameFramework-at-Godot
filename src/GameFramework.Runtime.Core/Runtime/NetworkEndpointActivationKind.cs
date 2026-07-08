namespace GameFrameworkAtGodot.Core;

/// <summary>
/// GF-NETWORK activation boundary checked before any concrete transport opens.
/// </summary>
public enum NetworkEndpointActivationKind
{
    /// <summary>The activation kind is not known.</summary>
    Unknown = 0,

    /// <summary>An HTTP-style request endpoint would be activated.</summary>
    Request = 1,

    /// <summary>A download endpoint would be activated.</summary>
    Download = 2,

    /// <summary>A realtime connection endpoint would be activated.</summary>
    Realtime = 3
}
