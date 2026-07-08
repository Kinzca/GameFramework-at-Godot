namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Optional hook contract for managed objects that participate in framework pool reuse.
/// </summary>
public interface IPooledObject
{
    /// <summary>Runs when an item is rented from a managed pool.</summary>
    void OnRent(PoolRentContext context);

    /// <summary>Runs before an item can become available after return.</summary>
    bool TryResetOnReturn(PoolReturnContext context);
}
