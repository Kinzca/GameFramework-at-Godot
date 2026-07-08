namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable JSON schema names for GF-VERSION build metadata.
/// </summary>
public static class VersionBuildInfoSchema
{
    /// <summary>Current supported build-info schema version.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Default generated metadata resource path declared by ADR-0019.</summary>
    public const string DefaultResourcePath = "res://addons/game_framework/generated/version/build-info.json";

    /// <summary>JSON field for the schema version.</summary>
    public const string SchemaVersionField = "schema_version";

    /// <summary>JSON field for the framework package version.</summary>
    public const string FrameworkVersionField = "framework_version";

    /// <summary>JSON field for the game/application version.</summary>
    public const string AppVersionField = "app_version";

    /// <summary>JSON field for the immutable build identifier.</summary>
    public const string BuildIdField = "build_id";

    /// <summary>JSON field for the optional numeric build number.</summary>
    public const string BuildNumberField = "build_number";

    /// <summary>JSON field for the generated configuration build identifier.</summary>
    public const string ConfigBuildIdField = "config_build_id";

    /// <summary>JSON field for the active resource manifest version.</summary>
    public const string ResourceManifestVersionField = "resource_manifest_version";

    /// <summary>JSON field for the distribution channel.</summary>
    public const string ChannelField = "channel";

    /// <summary>JSON field for the selected runtime environment.</summary>
    public const string EnvironmentField = "environment";

    /// <summary>JSON field for the target runtime platform identifier.</summary>
    public const string PlatformField = "platform";

    /// <summary>JSON field for the declared build mode.</summary>
    public const string BuildModeField = "build_mode";

    /// <summary>JSON field marking local/editor placeholder metadata.</summary>
    public const string IsPlaceholderField = "is_placeholder";

    /// <summary>JSON field declaring whether the file is authoritative for release validation.</summary>
    public const string ReleaseAuthoritativeField = "release_authoritative";

    /// <summary>Required fields needed to create a safe runtime version identity.</summary>
    public static IReadOnlyList<string> RequiredFields { get; } =
    [
        SchemaVersionField,
        FrameworkVersionField,
        AppVersionField,
        BuildIdField,
        ConfigBuildIdField,
        ResourceManifestVersionField,
        ChannelField,
        EnvironmentField,
        PlatformField,
        BuildModeField
    ];

    /// <summary>Channels accepted by the first GF-VERSION metadata slice.</summary>
    public static IReadOnlyList<string> SupportedChannels { get; } =
    [
        "dev",
        "internal",
        "qa",
        "release"
    ];

    /// <summary>Runtime environments accepted by the first GF-VERSION metadata slice.</summary>
    public static IReadOnlyList<string> SupportedEnvironments { get; } =
    [
        "local",
        "dev",
        "internal",
        "qa",
        "staging",
        "production"
    ];

    /// <summary>Runtime platforms accepted by the first GF-VERSION metadata slice.</summary>
    public static IReadOnlyList<string> SupportedPlatforms { get; } =
    [
        "editor",
        "macos",
        "windows",
        "linux",
        "web",
        "android",
        "ios"
    ];

    /// <summary>Build modes accepted by the first GF-VERSION metadata slice.</summary>
    public static IReadOnlyList<string> SupportedBuildModes { get; } =
    [
        "editor",
        "development",
        "qa",
        "release"
    ];
}
