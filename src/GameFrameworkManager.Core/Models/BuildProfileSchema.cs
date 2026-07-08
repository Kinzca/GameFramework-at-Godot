namespace GameFrameworkManager.Core.Models;

/// <summary>
/// Stable JSON field names and supported values for GF-BUILD release profiles.
/// </summary>
public static class BuildProfileSchema
{
    /// <summary>JSON field for the profile id.</summary>
    public const string ProfileIdField = "profileId";

    /// <summary>JSON field for the target platform.</summary>
    public const string TargetPlatformField = "targetPlatform";

    /// <summary>JSON field for the distribution channel.</summary>
    public const string ChannelField = "channel";

    /// <summary>JSON field for the runtime environment.</summary>
    public const string EnvironmentField = "environment";

    /// <summary>JSON field for the build mode.</summary>
    public const string BuildModeField = "buildMode";

    /// <summary>JSON field that selects Project Default package inclusion.</summary>
    public const string IncludeProjectDefaultField = "includeProjectDefault";

    /// <summary>JSON field for selected Optional packages.</summary>
    public const string SelectedOptionalPackagesField = "selectedOptionalPackages";

    /// <summary>JSON field for selected Platform SDK packages.</summary>
    public const string SelectedPlatformSdkPackagesField = "selectedPlatformSdkPackages";

    /// <summary>JSON field for app version metadata.</summary>
    public const string AppVersionField = "appVersion";

    /// <summary>JSON field for build number metadata.</summary>
    public const string BuildNumberField = "buildNumber";

    /// <summary>JSON field for resource manifest version metadata.</summary>
    public const string ResourceManifestVersionField = "resourceManifestVersion";

    /// <summary>JSON field for the optional signing profile id.</summary>
    public const string SigningProfileIdField = "signingProfileId";

    /// <summary>Fields required before the profile can continue to build preflight.</summary>
    public static IReadOnlyList<string> RequiredFields { get; } =
    [
        ProfileIdField,
        TargetPlatformField,
        ChannelField,
        EnvironmentField,
        BuildModeField,
        IncludeProjectDefaultField,
        SelectedOptionalPackagesField,
        SelectedPlatformSdkPackagesField,
        AppVersionField,
        BuildNumberField,
        ResourceManifestVersionField
    ];

    /// <summary>All first-class profile fields recognized by the schema.</summary>
    public static IReadOnlySet<string> KnownFields { get; } = new HashSet<string>(RequiredFields, StringComparer.Ordinal)
    {
        SigningProfileIdField
    };

    /// <summary>Build modes accepted by the first GF-BUILD profile slice.</summary>
    public static IReadOnlyList<string> SupportedBuildModes { get; } =
    [
        "editor",
        "development",
        "qa",
        "release"
    ];

    /// <summary>Channels accepted by the first GF-BUILD profile slice.</summary>
    public static IReadOnlyList<string> SupportedChannels { get; } =
    [
        "dev",
        "internal",
        "qa",
        "release"
    ];

    /// <summary>Environments accepted by the first GF-BUILD profile slice.</summary>
    public static IReadOnlyList<string> SupportedEnvironments { get; } =
    [
        "local",
        "dev",
        "internal",
        "qa",
        "staging",
        "production"
    ];

    /// <summary>Known target platforms. Unknown syntactically valid platforms warn because platform ADR approval is later preflight scope.</summary>
    public static IReadOnlyList<string> SupportedTargetPlatforms { get; } =
    [
        "editor",
        "macos",
        "windows",
        "linux",
        "web",
        "android",
        "ios"
    ];
}
