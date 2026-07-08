namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain adapter request for resource-backed audio playback.
/// </summary>
public sealed record AudioPlaybackAdapterRequest
{
    /// <summary>Creates an audio playback adapter request.</summary>
    public AudioPlaybackAdapterRequest(
        string audioKey,
        string resourceKey,
        AudioGroup group,
        AudioPlayOptions options,
        ResourceLoadMode loadMode,
        ResourceCachePolicy cachePolicy)
    {
        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), group, "Audio group must be defined.");
        }

        if (!Enum.IsDefined(loadMode))
        {
            throw new ArgumentOutOfRangeException(nameof(loadMode), loadMode, "Resource load mode must be defined.");
        }

        if (!Enum.IsDefined(cachePolicy))
        {
            throw new ArgumentOutOfRangeException(nameof(cachePolicy), cachePolicy, "Resource cache policy must be defined.");
        }

        ArgumentNullException.ThrowIfNull(options);

        AudioKey = GameFrameworkAtGodot.Core.AudioKey.Require(audioKey);
        ResourceKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        Group = group;
        Options = options;
        LoadMode = loadMode;
        CachePolicy = cachePolicy;
    }

    /// <summary>Gets the stable framework audio key.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the resolved GF-RESOURCE key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the target framework audio group.</summary>
    public AudioGroup Group { get; }

    /// <summary>Gets the caller playback options.</summary>
    public AudioPlayOptions Options { get; }

    /// <summary>Gets the catalog-approved load mode used before adapter playback.</summary>
    public ResourceLoadMode LoadMode { get; }

    /// <summary>Gets the catalog-approved cache policy used before adapter playback.</summary>
    public ResourceCachePolicy CachePolicy { get; }
}
