namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Validation helpers for Core entity and actor identifiers.
/// </summary>
public static class EntityValidation
{
    /// <summary>Stable diagnostic code for invalid entity keys.</summary>
    public const string InvalidEntityKeyCode = "gf.entity.key.invalid";

    /// <summary>Stable diagnostic code for invalid entity ids.</summary>
    public const string InvalidEntityIdCode = "gf.entity.id.invalid";

    /// <summary>Stable diagnostic code for invalid owner ids.</summary>
    public const string InvalidOwnerIdCode = "gf.entity.owner.invalid";

    /// <summary>Stable diagnostic code for invalid scene ownership keys.</summary>
    public const string InvalidSceneKeyCode = "gf.entity.scene.invalid";

    /// <summary>Stable diagnostic code for invalid resource keys.</summary>
    public const string InvalidResourceKeyCode = "gf.entity.resource.invalid";

    /// <summary>Attempts to normalize a stable entity definition key.</summary>
    public static bool TryNormalizeEntityKey(string? value, out string normalizedValue)
    {
        return ResourceKey.TryNormalize(value, out normalizedValue);
    }

    /// <summary>Normalizes a stable entity definition key or throws.</summary>
    public static string NormalizeEntityKeyOrThrow(string? value)
    {
        if (TryNormalizeEntityKey(value, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Entity keys must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(value));
    }

    /// <summary>Attempts to normalize a generated or restored entity id.</summary>
    public static bool TryNormalizeEntityId(string? value, out string normalizedValue)
    {
        return ResourceKey.TryNormalize(value, out normalizedValue);
    }

    /// <summary>Normalizes a generated or restored entity id or throws.</summary>
    public static string NormalizeEntityIdOrThrow(string? value)
    {
        if (TryNormalizeEntityId(value, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException(
            "Entity ids must be lowercase stable ids using letters, digits, '.', '_' or '-'.",
            nameof(value));
    }

    /// <summary>Attempts to normalize an optional owner id.</summary>
    public static bool TryNormalizeOwnerId(string? value, out string? normalizedValue)
    {
        normalizedValue = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (!ResourceKey.TryNormalize(value, out var normalized))
        {
            return false;
        }

        normalizedValue = normalized;
        return true;
    }

    /// <summary>Attempts to normalize an optional scene key using the shared scene-key rules.</summary>
    public static bool TryNormalizeSceneKey(string? value, out string? normalizedValue)
    {
        normalizedValue = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var result = SceneKeyValidation.ValidateSceneKey(value);
        if (!result.Succeeded)
        {
            return false;
        }

        normalizedValue = result.NormalizedValue;
        return true;
    }

    /// <summary>Attempts to normalize an optional resource key.</summary>
    public static bool TryNormalizeResourceKey(string? value, out string? normalizedValue)
    {
        normalizedValue = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (!ResourceKey.TryNormalize(value, out var normalized))
        {
            return false;
        }

        normalizedValue = normalized;
        return true;
    }

    /// <summary>Copies metadata into a plain string dictionary.</summary>
    public static IReadOnlyDictionary<string, string> NormalizeMetadata(
        IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null || metadata.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in metadata)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            copy[key.Trim()] = value ?? string.Empty;
        }

        return copy;
    }

    /// <summary>Returns a diagnostic-safe text value.</summary>
    public static string Safe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        return SceneKeyValidation.IsUnsafeDiagnosticContext(trimmed) ? "[redacted]" : trimmed;
    }
}
