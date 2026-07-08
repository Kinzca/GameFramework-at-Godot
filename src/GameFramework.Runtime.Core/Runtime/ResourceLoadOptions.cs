namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain caller options for resource load requests.
/// </summary>
public sealed record ResourceLoadOptions
{
    /// <summary>Creates resource load options.</summary>
    public ResourceLoadOptions(
        ResourceLoadMode? loadMode = null,
        ResourceCachePolicy? cachePolicy = null,
        bool reportProgress = false)
    {
        ValidateNullableEnum(loadMode, nameof(loadMode));
        ValidateNullableEnum(cachePolicy, nameof(cachePolicy));

        LoadMode = loadMode;
        CachePolicy = cachePolicy;
        ReportProgress = reportProgress;
    }

    /// <summary>Gets an optional load mode override requested by a caller.</summary>
    public ResourceLoadMode? LoadMode { get; }

    /// <summary>Gets an optional cache policy override requested by a caller.</summary>
    public ResourceCachePolicy? CachePolicy { get; }

    /// <summary>Gets whether the caller wants load progress reports when the implementation supports them.</summary>
    public bool ReportProgress { get; }

    private static void ValidateNullableEnum<TEnum>(TEnum? value, string parameterName)
        where TEnum : struct, Enum
    {
        if (value.HasValue && !Enum.IsDefined(value.Value))
        {
            throw new ArgumentOutOfRangeException(parameterName, value.Value, "Unsupported resource load option enum value.");
        }
    }
}
