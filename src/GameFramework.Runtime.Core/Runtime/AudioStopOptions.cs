namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for audio stop requests.
/// </summary>
public sealed record AudioStopOptions
{
    /// <summary>Creates stop options.</summary>
    public AudioStopOptions(bool immediate = true, string? reason = null)
    {
        Immediate = immediate;
        Reason = string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim();
    }

    /// <summary>Gets whether the stop should happen immediately.</summary>
    public bool Immediate { get; }

    /// <summary>Gets the caller-provided stop reason.</summary>
    public string Reason { get; }
}
