namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain per-key validation result for generated config values checked against GF-RESOURCE.
/// </summary>
public sealed record ResourceConfigCatalogKeyCheck
{
    /// <summary>Creates a generated config resource-key validation result.</summary>
    public ResourceConfigCatalogKeyCheck(
        string fieldName,
        string resourceKey,
        ResourceConfigCatalogValidationStatus status,
        string message,
        string? errorCode = null,
        ResourceResolveStatus? resourceResolveStatus = null,
        ResourceCatalogCategory? category = null,
        string? expectedType = null,
        ResourceLoadMode? loadMode = null,
        ResourceCachePolicy? cachePolicy = null,
        ResourceCatalogSource? source = null,
        bool localFileChecked = false,
        bool localFileExists = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ValidateEnum(status, nameof(status));
        ValidateNullableEnum(resourceResolveStatus, nameof(resourceResolveStatus));
        ValidateNullableEnum(category, nameof(category));
        ValidateNullableEnum(loadMode, nameof(loadMode));
        ValidateNullableEnum(cachePolicy, nameof(cachePolicy));
        ValidateNullableEnum(source, nameof(source));

        FieldName = fieldName.Trim();
        ResourceKey = string.IsNullOrWhiteSpace(resourceKey) ? string.Empty : resourceKey.Trim();
        Status = status;
        Message = message.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ResourceResolveStatus = resourceResolveStatus;
        Category = category;
        ExpectedType = string.IsNullOrWhiteSpace(expectedType) ? null : expectedType.Trim();
        LoadMode = loadMode;
        CachePolicy = cachePolicy;
        Source = source;
        LocalFileChecked = localFileChecked;
        LocalFileExists = localFileExists;
    }

    /// <summary>Gets whether this generated key passed all available checks.</summary>
    public bool Succeeded => Status == ResourceConfigCatalogValidationStatus.Valid;

    /// <summary>Gets the generated config field name that produced this key.</summary>
    public string FieldName { get; }

    /// <summary>Gets the sanitized or normalized stable resource key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the config-backed catalog validation status.</summary>
    public ResourceConfigCatalogValidationStatus Status { get; }

    /// <summary>Gets a stable error code when the check fails.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets the public resource resolution status when resolution was attempted.</summary>
    public ResourceResolveStatus? ResourceResolveStatus { get; }

    /// <summary>Gets the catalog category when the key resolved.</summary>
    public ResourceCatalogCategory? Category { get; }

    /// <summary>Gets the catalog expected type label when the key resolved.</summary>
    public string? ExpectedType { get; }

    /// <summary>Gets the catalog load mode when the key resolved.</summary>
    public ResourceLoadMode? LoadMode { get; }

    /// <summary>Gets the catalog cache policy when the key resolved.</summary>
    public ResourceCachePolicy? CachePolicy { get; }

    /// <summary>Gets the catalog source marker when the key resolved.</summary>
    public ResourceCatalogSource? Source { get; }

    /// <summary>Gets whether the validator checked a repository-local file for this key.</summary>
    public bool LocalFileChecked { get; }

    /// <summary>Gets whether the checked repository-local file exists.</summary>
    public bool LocalFileExists { get; }

    /// <summary>Gets a human-readable validation message.</summary>
    public string Message { get; }

    private static void ValidateEnum<TEnum>(TEnum value, string parameterName)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "Unsupported config catalog validation enum value.");
        }
    }

    private static void ValidateNullableEnum<TEnum>(TEnum? value, string parameterName)
        where TEnum : struct, Enum
    {
        if (value.HasValue)
        {
            ValidateEnum(value.Value, parameterName);
        }
    }
}
