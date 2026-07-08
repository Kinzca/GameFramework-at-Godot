namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain generated config field and stable resource key pair used for config-backed catalog validation.
/// </summary>
public sealed record ResourceConfigCatalogKey
{
    /// <summary>Creates a generated config resource-key reference.</summary>
    public ResourceConfigCatalogKey(string fieldName, string? resourceKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);

        FieldName = fieldName.Trim();
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : resourceKey.Trim();
    }

    /// <summary>Gets the generated config field name that produced this key.</summary>
    public string FieldName { get; }

    /// <summary>Gets the stable resource key value from generated config.</summary>
    public string ResourceKey { get; }
}
