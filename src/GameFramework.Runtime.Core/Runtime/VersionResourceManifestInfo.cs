namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain resource manifest identity supplied to GF-VERSION compatibility checks.
/// </summary>
public sealed record VersionResourceManifestInfo
{
    /// <summary>Creates a resource manifest version identity snapshot.</summary>
    public VersionResourceManifestInfo(
        string manifestFormatVersion,
        string appVersion,
        string resourceManifestVersion,
        string buildId,
        string configBuildId,
        string channel,
        string platform,
        string? minimumAppVersion = null)
    {
        ManifestFormatVersion = RequirePlainValue(manifestFormatVersion, nameof(manifestFormatVersion));
        AppVersion = RequirePlainValue(appVersion, nameof(appVersion));
        ResourceManifestVersion = RequirePlainValue(resourceManifestVersion, nameof(resourceManifestVersion));
        BuildId = RequirePlainValue(buildId, nameof(buildId));
        ConfigBuildId = RequirePlainValue(configBuildId, nameof(configBuildId));
        Channel = RequirePlainValue(channel, nameof(channel));
        Platform = RequirePlainValue(platform, nameof(platform));
        MinimumAppVersion = NormalizeOptional(minimumAppVersion);
    }

    /// <summary>Gets the manifest schema or format version.</summary>
    public string ManifestFormatVersion { get; }

    /// <summary>Gets the application version targeted by the manifest.</summary>
    public string AppVersion { get; }

    /// <summary>Gets the resource manifest version.</summary>
    public string ResourceManifestVersion { get; }

    /// <summary>Gets the build id targeted by the manifest.</summary>
    public string BuildId { get; }

    /// <summary>Gets the config build id targeted by the manifest.</summary>
    public string ConfigBuildId { get; }

    /// <summary>Gets the distribution channel targeted by the manifest.</summary>
    public string Channel { get; }

    /// <summary>Gets the platform targeted by the manifest.</summary>
    public string Platform { get; }

    /// <summary>Gets the minimum required app version, when supplied.</summary>
    public string? MinimumAppVersion { get; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }

    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
