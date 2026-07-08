namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for trimming available pooled items.
/// </summary>
public sealed record PoolTrimOptions
{
    /// <summary>Creates trim options.</summary>
    public PoolTrimOptions(
        int? targetAvailableCount = null,
        int maxDisposePerFrame = 16,
        string? reason = null)
    {
        if (targetAvailableCount is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetAvailableCount), targetAvailableCount, "Target available count cannot be negative.");
        }

        if (maxDisposePerFrame <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxDisposePerFrame), maxDisposePerFrame, "Max dispose per frame must be positive.");
        }

        TargetAvailableCount = targetAvailableCount;
        MaxDisposePerFrame = maxDisposePerFrame;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>Gets the desired available count after trimming.</summary>
    public int? TargetAvailableCount { get; }

    /// <summary>Gets the maximum number of available items a concrete implementation should dispose per frame.</summary>
    public int MaxDisposePerFrame { get; }

    /// <summary>Gets a caller-readable reason for diagnostics.</summary>
    public string? Reason { get; }
}
