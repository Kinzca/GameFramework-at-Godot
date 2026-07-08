namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Declares the loading mode allowed by a resource catalog entry.
/// </summary>
public enum ResourceLoadMode
{
    /// <summary>Blocking load is allowed for a small startup-critical resource.</summary>
    Synchronous,

    /// <summary>Threaded loading is required before the resource can be activated.</summary>
    Threaded,

    /// <summary>The public API is asynchronous but the first implementation may perform a controlled synchronous load.</summary>
    DeferredSynchronous
}
