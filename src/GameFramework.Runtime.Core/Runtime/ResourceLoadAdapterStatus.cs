namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain status returned by the resource loading adapter seam.
/// </summary>
public enum ResourceLoadAdapterStatus
{
    /// <summary>The adapter produced a resource object for the request.</summary>
    Loaded,

    /// <summary>The adapter could not load the requested resource.</summary>
    Failed
}
