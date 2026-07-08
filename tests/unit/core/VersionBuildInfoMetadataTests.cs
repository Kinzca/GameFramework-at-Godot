using System.Reflection;
using System.Text.Json;
using GameFrameworkAtGodot.Core;

internal static class VersionBuildInfoMetadataTests
{
    public static void BuildInfoSchemaDefinesRequiredRuntimeIdentityFields()
    {
        TestAssert.Equal(1, VersionBuildInfoSchema.CurrentSchemaVersion);
        TestAssert.Equal(
            "res://addons/game_framework/generated/version/build-info.json",
            VersionBuildInfoSchema.DefaultResourcePath);

        foreach (var field in new[]
        {
            VersionBuildInfoSchema.SchemaVersionField,
            VersionBuildInfoSchema.FrameworkVersionField,
            VersionBuildInfoSchema.AppVersionField,
            VersionBuildInfoSchema.BuildIdField,
            VersionBuildInfoSchema.ConfigBuildIdField,
            VersionBuildInfoSchema.ResourceManifestVersionField,
            VersionBuildInfoSchema.ChannelField,
            VersionBuildInfoSchema.EnvironmentField,
            VersionBuildInfoSchema.PlatformField,
            VersionBuildInfoSchema.BuildModeField
        })
        {
            TestAssert.True(
                VersionBuildInfoSchema.RequiredFields.Contains(field),
                $"Build-info schema should require {field}.");
        }

        TestAssert.True(VersionBuildInfoSchema.SupportedChannels.Contains("release"), "Release channel should be supported.");
        TestAssert.True(VersionBuildInfoSchema.SupportedEnvironments.Contains("production"), "Production environment should be supported.");
        TestAssert.True(VersionBuildInfoSchema.SupportedPlatforms.Contains("editor"), "Editor platform should be supported for local runs.");
        TestAssert.True(VersionBuildInfoSchema.SupportedBuildModes.Contains("editor"), "Editor build mode should be supported.");
        TestAssert.True(VersionBuildInfoSchema.SupportedBuildModes.Contains("development"), "Development build mode should be supported.");
        TestAssert.True(!VersionBuildInfoSchema.SupportedBuildModes.Contains("internal"), "Internal is a channel, not a build mode.");

        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.Status), typeof(VersionBuildInfoLoadStatus));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.Succeeded), typeof(bool));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.VersionInfo), typeof(FrameworkVersionInfo));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.Diagnostics), typeof(IReadOnlyList<FrameworkDiagnosticRecord>));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.IsPlaceholder), typeof(bool));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.ReleaseAuthoritative), typeof(bool));
        RequireProperty(typeof(VersionBuildInfoLoadResult), nameof(VersionBuildInfoLoadResult.SchemaVersion), typeof(int));
        RequireProperty(typeof(VersionBuildInfoSourceReadResult), nameof(VersionBuildInfoSourceReadResult.Status), typeof(VersionBuildInfoSourceReadStatus));
        RequireProperty(typeof(VersionBuildInfoSourceReadResult), nameof(VersionBuildInfoSourceReadResult.Json), typeof(string));
        RequireProperty(typeof(VersionBuildInfoLoadOptions), nameof(VersionBuildInfoLoadOptions.SourcePath), typeof(string));
        RequireMethod(typeof(IVersionBuildInfoSource), nameof(IVersionBuildInfoSource.ReadAsync), typeof(Task<VersionBuildInfoSourceReadResult>), typeof(CancellationToken));
    }

    public static void ValidBuildInfoLoadsFrameworkVersionInfo()
    {
        var loader = new VersionBuildInfoMetadataLoader();
        var result = loader.LoadJson(ValidJson());

        TestAssert.True(result.Succeeded, "Valid build-info metadata should load successfully.");
        TestAssert.Equal(VersionBuildInfoLoadStatus.Succeeded, result.Status);
        TestAssert.Equal(0, result.Diagnostics.Count);
        TestAssert.True(result.VersionInfo is not null, "Successful load should include FrameworkVersionInfo.");
        TestAssert.Equal("4.0.0-framework", result.VersionInfo!.FrameworkVersion);
        TestAssert.Equal("1.2.3-app", result.VersionInfo.AppVersion);
        TestAssert.Equal("build-20260706-a", result.VersionInfo.BuildId);
        TestAssert.Equal(42, result.VersionInfo.BuildNumber);
        TestAssert.Equal("config-20260706-b", result.VersionInfo.ConfigBuildId);
        TestAssert.Equal("resources-20260706-c", result.VersionInfo.ResourceManifestVersion);
        TestAssert.Equal("internal", result.VersionInfo.Channel);
        TestAssert.Equal("qa", result.VersionInfo.Environment);
        TestAssert.Equal("macos", result.VersionInfo.Platform);
        TestAssert.Equal(VersionBuildMode.Qa, result.VersionInfo.BuildMode);
        TestAssert.True(!result.IsPlaceholder, "Valid release-style fixture should not default to placeholder.");
        TestAssert.True(result.ReleaseAuthoritative, "Non-placeholder metadata should default to release-authoritative.");
        TestAssert.Equal(1, result.SchemaVersion);
    }

    public static void EditorBuildModeLoadsSeparatelyFromInternalChannel()
    {
        var result = new VersionBuildInfoMetadataLoader().LoadJson(
            ValidJson(channel: "internal", buildMode: "editor"));

        TestAssert.True(result.Succeeded, "Editor build mode should load while internal remains only the channel.");
        TestAssert.Equal("internal", result.VersionInfo!.Channel);
        TestAssert.Equal(VersionBuildMode.Editor, result.VersionInfo.BuildMode);
    }

    public static void OptionalBuildNumberMayBeAbsentOrNull()
    {
        var missingResult = new VersionBuildInfoMetadataLoader().LoadJson(
            ValidJson(buildNumberLine: string.Empty));
        var nullResult = new VersionBuildInfoMetadataLoader().LoadJson(
            ValidJson(buildNumberLine: "  \"build_number\": null,\n"));

        TestAssert.True(missingResult.Succeeded, "Missing optional build number should load.");
        TestAssert.True(nullResult.Succeeded, "Null optional build number should load.");
        TestAssert.True(missingResult.VersionInfo!.BuildNumber is null, "Missing build number should remain null.");
        TestAssert.True(nullResult.VersionInfo!.BuildNumber is null, "Null build number should remain null.");
    }

    public static void BaselinePlaceholderArtifactIsExplicitlyNonReleaseAuthoritative()
    {
        var root = TestRepository.FindRepositoryRoot();
        var path = Path.Combine(root, "addons", "game_framework", "generated", "version", "build-info.json");
        TestAssert.True(File.Exists(path), "Local/editor build-info placeholder should exist.");

        var original = File.ReadAllText(path);
        var loader = new VersionBuildInfoMetadataLoader();
        var result = loader.LoadJson(
            original,
            new VersionBuildInfoLoadOptions(VersionBuildInfoSchema.DefaultResourcePath));
        var after = File.ReadAllText(path);

        TestAssert.True(result.Succeeded, "Committed placeholder metadata should remain loadable.");
        TestAssert.True(result.IsPlaceholder, "Committed metadata should identify itself as placeholder.");
        TestAssert.True(!result.ReleaseAuthoritative, "Committed placeholder metadata must not be release-authoritative.");
        TestAssert.Equal("local-editor-placeholder", result.VersionInfo!.BuildId);
        TestAssert.Equal(original, after);

        using var document = JsonDocument.Parse(original);
        var rootElement = document.RootElement;
        TestAssert.True(rootElement.GetProperty("is_placeholder").GetBoolean(), "Placeholder JSON should state is_placeholder=true.");
        TestAssert.True(!rootElement.GetProperty("release_authoritative").GetBoolean(), "Placeholder JSON should state release_authoritative=false.");
        TestAssert.True(
            rootElement.GetProperty("notes").GetString()!.Contains("GF-BUILD", StringComparison.Ordinal),
            "Placeholder JSON should document that GF-BUILD owns authoritative release metadata.");
    }

    public static void LoaderDoesNotUseNetworkOrRuntimeFileWrites()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var sourceFiles = Directory
            .GetFiles(runtime, "VersionBuildInfo*.cs")
            .Concat([Path.Combine(runtime, "IVersionBuildInfoSource.cs")])
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        foreach (var file in sourceFiles)
        {
            var source = File.ReadAllText(file);
            foreach (var forbidden in new[]
            {
                "System.Net",
                "HttpClient",
                "File.Write",
                "WriteAllText",
                "FileAccess",
                "DirAccess",
                "ProjectSettings",
                "FileStream",
                "File.Create",
                "File.OpenWrite",
                "StreamWriter",
                "SetSetting",
                "Save()"
            })
            {
                TestAssert.True(
                    !source.Contains(forbidden, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} should not use network, Godot IO, or runtime write APIs.");
            }
        }

        var sourceAdapter = new CountingBuildInfoSource(ValidJson());
        var result = new VersionBuildInfoMetadataLoader()
            .LoadFromSourceAsync(sourceAdapter)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(result.Succeeded, "Loader should consume the injected source adapter successfully.");
        TestAssert.Equal(1, sourceAdapter.ReadCount);
        TestAssert.Equal(0, sourceAdapter.WriteCount);
    }

    internal static string ValidJson(
        string channel = "internal",
        string environment = "qa",
        string platform = "macos",
        string buildMode = "qa",
        string? buildNumberLine = null)
    {
        buildNumberLine ??= "  \"build_number\": 42,\n";
        return
            "{\n" +
            "  \"schema_version\": 1,\n" +
            "  \"framework_version\": \"4.0.0-framework\",\n" +
            "  \"app_version\": \"1.2.3-app\",\n" +
            "  \"build_id\": \"build-20260706-a\",\n" +
            buildNumberLine +
            "  \"config_build_id\": \"config-20260706-b\",\n" +
            "  \"resource_manifest_version\": \"resources-20260706-c\",\n" +
            $"  \"channel\": \"{channel}\",\n" +
            $"  \"environment\": \"{environment}\",\n" +
            $"  \"platform\": \"{platform}\",\n" +
            $"  \"build_mode\": \"{buildMode}\"\n" +
            "}";
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static MethodInfo RequireMethod(Type owner, string name, Type returnType, params Type[] parameterTypes)
    {
        var method = owner
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(candidate =>
                candidate.Name == name &&
                !candidate.IsGenericMethodDefinition &&
                candidate.GetParameters().Length == parameterTypes.Length &&
                candidate.GetParameters()
                    .Select(parameter => NormalizeParameterType(parameter.ParameterType))
                    .SequenceEqual(parameterTypes));

        TestAssert.True(method is not null, $"{owner.Name}.{name} should expose the approved signature.");
        TestAssert.Equal(returnType, method!.ReturnType);
        return method;
    }

    private static Type NormalizeParameterType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        return normalized.IsGenericType ? normalized.GetGenericTypeDefinition() : normalized;
    }

    private sealed class CountingBuildInfoSource : IVersionBuildInfoSource
    {
        private readonly string _json;

        public CountingBuildInfoSource(string json)
        {
            _json = json;
        }

        public string SourcePath => VersionBuildInfoSchema.DefaultResourcePath;

        public int ReadCount { get; private set; }

        public int WriteCount => 0;

        public Task<VersionBuildInfoSourceReadResult> ReadAsync(CancellationToken cancellationToken = default)
        {
            ReadCount++;
            return Task.FromResult(VersionBuildInfoSourceReadResult.Success(SourcePath, _json));
        }
    }
}
