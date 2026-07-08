namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable normalized camera target key.
/// </summary>
public sealed record CameraTargetKey
{
    /// <summary>Creates a normalized camera target key.</summary>
    public CameraTargetKey(string value)
    {
        Value = Require(value);
    }

    /// <summary>Gets the normalized target key value.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        return Value;
    }

    /// <summary>Attempts to normalize a candidate target key.</summary>
    public static bool TryNormalize(string? targetKey, out string normalizedValue)
    {
        return CameraKey.TryNormalize(targetKey, out normalizedValue);
    }

    internal static string Require(string? targetKey)
    {
        if (TryNormalize(targetKey, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Camera target keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(targetKey));
    }
}
