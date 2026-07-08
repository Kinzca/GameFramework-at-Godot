namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain mapping from a framework audio key to a GF-RESOURCE key.
/// </summary>
public sealed record AudioResourceDefinition
{
    /// <summary>Default expected type label for audio resources.</summary>
    public const string DefaultExpectedResourceType = "Audio";

    /// <summary>Creates an audio resource definition.</summary>
    public AudioResourceDefinition(
        string audioKey,
        string resourceKey,
        AudioGroup group,
        string expectedResourceType = DefaultExpectedResourceType)
    {
        if (!Enum.IsDefined(group))
        {
            throw new ArgumentOutOfRangeException(nameof(group), group, "Audio group must be defined.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(expectedResourceType);

        AudioKey = GameFrameworkAtGodot.Core.AudioKey.Require(audioKey);
        ResourceKey = GameFrameworkAtGodot.Core.ResourceKey.Require(resourceKey);
        Group = group;
        ExpectedResourceType = expectedResourceType.Trim();
    }

    /// <summary>Gets the stable framework audio key.</summary>
    public string AudioKey { get; }

    /// <summary>Gets the stable GF-RESOURCE key.</summary>
    public string ResourceKey { get; }

    /// <summary>Gets the framework audio group for this definition.</summary>
    public AudioGroup Group { get; }

    /// <summary>Gets the expected resource type label from the resource catalog.</summary>
    public string ExpectedResourceType { get; }
}
