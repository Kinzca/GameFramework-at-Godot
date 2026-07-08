namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable retry backoff strategy shared by GF-NETWORK request, download, and realtime boundaries.
/// </summary>
public enum NetworkBackoffKind
{
    /// <summary>The backoff strategy has not been declared.</summary>
    Unknown = 0,

    /// <summary>No delay should be applied between attempts.</summary>
    None = 1,

    /// <summary>Use the same delay for every retry.</summary>
    Fixed = 2,

    /// <summary>Increase delay linearly while respecting a maximum delay.</summary>
    Linear = 3,

    /// <summary>Increase delay exponentially while respecting a maximum delay.</summary>
    Exponential = 4
}
