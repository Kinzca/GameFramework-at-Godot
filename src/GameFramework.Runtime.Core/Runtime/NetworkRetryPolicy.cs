namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Shared retry, timeout, backoff, and release safety policy for GF-NETWORK adapters.
/// </summary>
public sealed record NetworkRetryPolicy
{
    /// <summary>Creates a network retry policy.</summary>
    public NetworkRetryPolicy(
        bool enabled,
        int maxRetryCount,
        TimeSpan timeout,
        TimeSpan initialDelay,
        TimeSpan maxDelay,
        NetworkBackoffKind backoffKind,
        bool allowInsecureCertificateBypass = false,
        bool allowEndpointEditing = false,
        bool allowSecretDiagnosticContext = false)
    {
        if (!Enum.IsDefined(backoffKind))
        {
            throw new ArgumentOutOfRangeException(nameof(backoffKind), "Network backoff kind must be defined.");
        }

        Enabled = enabled;
        MaxRetryCount = maxRetryCount;
        Timeout = timeout;
        InitialDelay = initialDelay;
        MaxDelay = maxDelay;
        BackoffKind = backoffKind;
        AllowInsecureCertificateBypass = allowInsecureCertificateBypass;
        AllowEndpointEditing = allowEndpointEditing;
        AllowSecretDiagnosticContext = allowSecretDiagnosticContext;
    }

    /// <summary>Default bounded retry policy for runtime adapters.</summary>
    public static NetworkRetryPolicy Default { get; } = new(
        enabled: true,
        maxRetryCount: 2,
        timeout: TimeSpan.FromSeconds(30),
        initialDelay: TimeSpan.FromMilliseconds(250),
        maxDelay: TimeSpan.FromSeconds(2),
        backoffKind: NetworkBackoffKind.Exponential);

    /// <summary>Policy that disables retry while keeping timeout/cancellation status deterministic.</summary>
    public static NetworkRetryPolicy Disabled { get; } = new(
        enabled: false,
        maxRetryCount: 0,
        timeout: TimeSpan.FromSeconds(30),
        initialDelay: TimeSpan.Zero,
        maxDelay: TimeSpan.Zero,
        backoffKind: NetworkBackoffKind.None);

    /// <summary>Gets whether retry scheduling is enabled.</summary>
    public bool Enabled { get; }

    /// <summary>Gets the maximum number of retries after the first attempt.</summary>
    public int MaxRetryCount { get; }

    /// <summary>Gets the operation timeout.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>Gets the first retry delay.</summary>
    public TimeSpan InitialDelay { get; }

    /// <summary>Gets the maximum retry delay.</summary>
    public TimeSpan MaxDelay { get; }

    /// <summary>Gets the retry backoff strategy.</summary>
    public NetworkBackoffKind BackoffKind { get; }

    /// <summary>Gets whether certificate validation may be bypassed.</summary>
    public bool AllowInsecureCertificateBypass { get; }

    /// <summary>Gets whether arbitrary endpoint editing is allowed.</summary>
    public bool AllowEndpointEditing { get; }

    /// <summary>Gets whether secret-bearing diagnostic contexts are allowed.</summary>
    public bool AllowSecretDiagnosticContext { get; }
}
