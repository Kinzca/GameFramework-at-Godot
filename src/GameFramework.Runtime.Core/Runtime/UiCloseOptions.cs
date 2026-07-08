namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for closing a UI surface.
/// </summary>
public sealed record UiCloseOptions
{
    /// <summary>Creates UI close options.</summary>
    public UiCloseOptions(bool immediate = false, string? reason = null)
    {
        Immediate = immediate;
        Reason = string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim();
    }

    /// <summary>Gets whether the adapter should skip optional transition work.</summary>
    public bool Immediate { get; }

    /// <summary>Gets a plain diagnostic reason for the close request.</summary>
    public string Reason { get; }
}
