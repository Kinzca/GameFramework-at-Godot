namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable runtime version identity owned by GF-VERSION.
/// </summary>
public sealed record FrameworkVersionInfo
{
    /// <summary>Creates a framework version identity snapshot.</summary>
    public FrameworkVersionInfo(
        string frameworkVersion,
        string appVersion,
        string buildId,
        string configBuildId,
        string resourceManifestVersion,
        string channel,
        string environment,
        string platform,
        VersionBuildMode buildMode,
        int? buildNumber = null)
    {
        if (!Enum.IsDefined(buildMode))
        {
            throw new ArgumentOutOfRangeException(nameof(buildMode), "Version build mode must be defined.");
        }

        if (buildNumber is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(buildNumber), "Build number cannot be negative.");
        }

        FrameworkVersion = RequirePlainValue(frameworkVersion, nameof(frameworkVersion));
        AppVersion = RequirePlainValue(appVersion, nameof(appVersion));
        BuildId = RequirePlainValue(buildId, nameof(buildId));
        ConfigBuildId = RequirePlainValue(configBuildId, nameof(configBuildId));
        ResourceManifestVersion = RequirePlainValue(resourceManifestVersion, nameof(resourceManifestVersion));
        Channel = RequirePlainValue(channel, nameof(channel));
        Environment = RequirePlainValue(environment, nameof(environment));
        Platform = RequirePlainValue(platform, nameof(platform));
        BuildMode = buildMode;
        BuildNumber = buildNumber;
    }

    /// <summary>Gets the framework package version.</summary>
    public string FrameworkVersion { get; }

    /// <summary>Gets the game/application version.</summary>
    public string AppVersion { get; }

    /// <summary>Gets the immutable build identifier.</summary>
    public string BuildId { get; }

    /// <summary>Gets the optional numeric build number.</summary>
    public int? BuildNumber { get; }

    /// <summary>Gets the generated configuration build identifier.</summary>
    public string ConfigBuildId { get; }

    /// <summary>Gets the active resource manifest version.</summary>
    public string ResourceManifestVersion { get; }

    /// <summary>Gets the distribution channel.</summary>
    public string Channel { get; }

    /// <summary>Gets the selected runtime environment.</summary>
    public string Environment { get; }

    /// <summary>Gets the target runtime platform identifier.</summary>
    public string Platform { get; }

    /// <summary>Gets the declared build mode.</summary>
    public VersionBuildMode BuildMode { get; }

    private static string RequirePlainValue(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        return value.Trim();
    }
}
