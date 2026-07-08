namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for object-pool rent requests.
/// </summary>
public sealed record PoolRentOptions
{
    /// <summary>Creates rent options.</summary>
    public PoolRentOptions(
        string? ownerId = null,
        string? parentHint = null,
        bool allowExpansion = true,
        string? reason = null)
    {
        if (!string.IsNullOrWhiteSpace(ownerId) &&
            !TryNormalizeOwner(ownerId, out ownerId))
        {
            throw new ArgumentException("Pool owner ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.", nameof(ownerId));
        }

        OwnerId = string.IsNullOrWhiteSpace(ownerId) ? null : ownerId;
        ParentHint = string.IsNullOrWhiteSpace(parentHint) ? null : parentHint.Trim();
        AllowExpansion = allowExpansion;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    /// <summary>Gets the normalized owner id, when supplied.</summary>
    public string? OwnerId { get; }

    /// <summary>Gets a plain adapter-local parent hint, when supplied.</summary>
    public string? ParentHint { get; }

    /// <summary>Gets whether the pool may expand according to its descriptor policy.</summary>
    public bool AllowExpansion { get; }

    /// <summary>Gets a caller-readable reason for diagnostics.</summary>
    public string? Reason { get; }

    /// <summary>Attempts to normalize an owner id.</summary>
    public static bool TryNormalizeOwner(string? ownerId, out string normalizedOwnerId)
    {
        normalizedOwnerId = string.Empty;
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return false;
        }

        var trimmed = ownerId.Trim();
        if (trimmed.Length == 0 ||
            trimmed.StartsWith(".", StringComparison.Ordinal) ||
            trimmed.EndsWith(".", StringComparison.Ordinal) ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            !string.Equals(trimmed, trimmed.ToLowerInvariant(), StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var character in trimmed)
        {
            if (character is not ((>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '_' or '-'))
            {
                return false;
            }
        }

        normalizedOwnerId = trimmed;
        return true;
    }
}
