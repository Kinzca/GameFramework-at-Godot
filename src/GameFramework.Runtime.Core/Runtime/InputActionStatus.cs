namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status for framework input action reads.
/// </summary>
public enum InputActionStatus
{
    /// <summary>The action state came from an available concrete input adapter.</summary>
    Available = 0,

    /// <summary>The action key is malformed and was not queried.</summary>
    InvalidKey = 1,

    /// <summary>No concrete input adapter is registered and the fallback returned a no-op state.</summary>
    FallbackUnavailable = 2
}
