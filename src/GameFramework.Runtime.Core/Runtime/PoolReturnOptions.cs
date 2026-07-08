namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for object-pool return requests.
/// </summary>
public sealed record PoolReturnOptions
{
    /// <summary>Creates return options.</summary>
    public PoolReturnOptions(
        PoolReturnReason reason = PoolReturnReason.Completed,
        bool allowRetireOnResetFailure = true)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Pool return reason must be defined.");
        }

        Reason = reason;
        AllowRetireOnResetFailure = allowRetireOnResetFailure;
    }

    /// <summary>Gets why the lease is being returned.</summary>
    public PoolReturnReason Reason { get; }

    /// <summary>Gets whether reset failure may retire the item instead of failing the return.</summary>
    public bool AllowRetireOnResetFailure { get; }
}
