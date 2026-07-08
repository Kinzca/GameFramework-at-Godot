namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain lifecycle state for one pooled item.
/// </summary>
public enum PooledItemState
{
    /// <summary>The item has been created but has not yet entered the available stack.</summary>
    Created = 0,

    /// <summary>The item is available to rent.</summary>
    Available = 1,

    /// <summary>The item is currently leased to an owner or caller.</summary>
    Rented = 2,

    /// <summary>The item is being returned and reset.</summary>
    Returning = 3,

    /// <summary>The item has been retired and must not be reused.</summary>
    Retired = 4,

    /// <summary>The item has been disposed.</summary>
    Disposed = 5,

    /// <summary>The item was rented outside pool storage because the overflow policy allowed it.</summary>
    TransientUnpooled = 6
}
