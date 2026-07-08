using System.Reflection;
using System.Text.Json;
using GameFrameworkAtGodot.Core;

internal static class SettingsLocalJsonTests
{
    public static void JsonSettingsEnvelopeSavesAndLoadsPlainValues()
    {
        using var temp = new TempProject();
        var storeRoot = Path.Combine(temp.Root, "settings-store");
        var store = new LocalJsonSettingsStore(storeRoot, "0.1.0", "config-test");
        var service = new SettingsService(store);
        var options = new Dictionary<string, object?>
        {
            ["mode"] = "windowed",
            ["width"] = 1920,
            ["height"] = 1080,
            ["tags"] = new object?[] { "default", 2, null }
        };

        service.Set("audio.master_volume", 0.75d);
        service.Set("video.options", options);

        var save = service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        var settingsPath = Path.Combine(storeRoot, LocalJsonSettingsStore.SettingsFileName);
        var json = File.ReadAllText(settingsPath);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        TestAssert.True(save.Succeeded, "Saving a valid settings envelope should succeed.");
        TestAssert.True(File.Exists(settingsPath), "Settings save should create the approved settings file.");
        TestAssert.Equal(LocalJsonSettingsStore.CurrentFormatVersion, root.GetProperty("format_version").GetInt32());
        TestAssert.Equal("0.1.0", root.GetProperty("framework_version").GetString());
        TestAssert.Equal("config-test", root.GetProperty("config_build_id").GetString());
        TestAssert.True(root.TryGetProperty("updated_at_utc", out var timestamp) && timestamp.ValueKind == JsonValueKind.String, "Envelope should include an updated UTC timestamp.");
        TestAssert.True(root.GetProperty("values").TryGetProperty("audio.master_volume", out _), "Envelope values should include the settings key.");

        var loadedStore = store.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var reloaded = new SettingsService(new LocalJsonSettingsStore(storeRoot));
        var load = reloaded.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(loadedStore.Succeeded, "Store should load the saved envelope.");
        TestAssert.Equal(LocalJsonSettingsStore.CurrentFormatVersion, loadedStore.FormatVersion);
        TestAssert.Equal("0.1.0", loadedStore.FrameworkVersion);
        TestAssert.Equal("config-test", loadedStore.ConfigBuildId);
        TestAssert.True(loadedStore.UpdatedAtUtc is not null, "Store load result should expose the envelope timestamp.");
        TestAssert.True(load.Succeeded, "SettingsService should load through the JSON store.");
        TestAssert.Equal(0.75d, reloaded.Get("audio.master_volume", 0.0d));
        TestAssert.True(reloaded.TryGet<IReadOnlyDictionary<string, object?>>("video.options", out var reloadedOptions), "Nested plain object should load as readonly dictionary.");
        TestAssert.Equal(1920, reloadedOptions["width"]);
        TestAssert.True(reloadedOptions["tags"] is IReadOnlyList<object?>, "Nested arrays should load as readonly lists.");
    }

    public static void MissingSettingsFileFallsBackToDefaultsAndCanSave()
    {
        using var temp = new TempProject();
        var storeRoot = Path.Combine(temp.Root, "settings-store");
        var service = new SettingsService(new LocalJsonSettingsStore(storeRoot));

        var load = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(load.Succeeded, "Missing settings file should not fail Core boot.");
        TestAssert.Equal(1, load.Diagnostics.Count);
        TestAssert.Equal(LocalJsonSettingsStore.MissingFileCode, load.Diagnostics[0].Code);
        TestAssert.Equal(0.5d, service.Get("audio.music_volume", 0.5d));

        service.Set("audio.music_volume", 0.25d);
        var save = service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(save.Succeeded, "Saving after missing-file load should create a settings file.");
        TestAssert.True(File.Exists(Path.Combine(storeRoot, LocalJsonSettingsStore.SettingsFileName)), "Settings file should be created under the injected store root.");
        AssertOnlyStoreFilesWereWritten(temp.Root, storeRoot);
    }

    public static void InvalidFilesProduceActionableDiagnosticsAndDefaults()
    {
        using var temp = new TempProject();
        var storeRoot = Path.Combine(temp.Root, "settings-store");
        Directory.CreateDirectory(storeRoot);
        var settingsPath = Path.Combine(storeRoot, LocalJsonSettingsStore.SettingsFileName);
        var service = new SettingsService(new LocalJsonSettingsStore(storeRoot));

        File.WriteAllText(settingsPath, "{ invalid json");
        var invalidJson = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        AssertFailedLoad(invalidJson, LocalJsonSettingsStore.InvalidJsonCode, temp.Root);
        TestAssert.Equal(0.5d, service.Get("audio.master_volume", 0.5d));

        File.WriteAllText(settingsPath, "{\"format_version\":99,\"values\":{}}");
        var unsupportedVersion = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        AssertFailedLoad(unsupportedVersion, LocalJsonSettingsStore.UnsupportedFormatVersionCode, temp.Root);

        File.WriteAllText(settingsPath, "{\"format_version\":1,\"values\":{\"res://bad\":1}}");
        var invalidKey = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        AssertFailedLoad(invalidKey, SettingsValidation.ForbiddenKeyReferenceCode, temp.Root);

        File.WriteAllText(settingsPath, "{\"format_version\":1,\"values\":{\"audio.path\":\"res://textures/player.png\"}}");
        var invalidValue = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        AssertFailedLoad(invalidValue, SettingsValidation.ForbiddenStringValueCode, temp.Root);

        File.WriteAllText(settingsPath, "{\"format_version\":1,\"values\":{\"audio.master_volume\":1e9999}}");
        var unsupportedNumber = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        AssertFailedLoad(unsupportedNumber, LocalJsonSettingsStore.InvalidEnvelopeCode, temp.Root);
    }

    public static void InvalidValuesAreRejectedBeforeWritingEnvelope()
    {
        using var temp = new TempProject();
        var storeRoot = Path.Combine(temp.Root, "settings-store");
        var store = new LocalJsonSettingsStore(storeRoot);
        var values = new Dictionary<string, object?>
        {
            ["audio.path"] = "res://textures/player.png"
        };

        var save = store.SaveAsync(values, CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!save.Succeeded, "Forbidden settings values should reject save before writing.");
        TestAssert.Equal(SettingsValidation.ForbiddenStringValueCode, save.ErrorCode);
        TestAssert.True(!File.Exists(Path.Combine(storeRoot, LocalJsonSettingsStore.SettingsFileName)), "Invalid values must not create a settings file.");
    }

    public static void WritesStayInsideTemporaryStorageRoot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var projectPath = Path.Combine(repositoryRoot, "project.godot");
        var projectBefore = File.ReadAllText(projectPath);

        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(repositoryRoot));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(Path.Combine(repositoryRoot, "addons", "game_framework", "settings-store")));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(Path.Combine(repositoryRoot, "src", "settings-store")));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(Path.Combine(repositoryRoot, "tests", "settings-store")));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(Path.Combine(repositoryRoot, "ccgs-data", "settings-store")));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore(Path.Combine(repositoryRoot, ".godot", "settings-store")));
        TestAssert.Throws<ArgumentException>(() => new LocalJsonSettingsStore("res://game_framework"));

        using var temp = new TempProject();
        var storeRoot = Path.Combine(temp.Root, "settings-store");
        var service = new SettingsService(new LocalJsonSettingsStore(storeRoot));

        service.Set("audio.master_volume", 0.9d);
        service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(projectBefore, File.ReadAllText(projectPath));
        AssertOnlyStoreFilesWereWritten(temp.Root, storeRoot);
        TestAssert.True(!Directory.Exists(Path.Combine(temp.Root, "ccgs-data")), "Settings tests must not create ccgs-data under the temp project.");
        TestAssert.True(!Directory.Exists(Path.Combine(temp.Root, ".godot")), "Settings tests must not create .godot under the temp project.");
    }

    public static void UserSettingsDoNotRewriteBuildMetadata()
    {
        using var temp = new TempProject();
        var generatedVersionRoot = Path.Combine(temp.Root, "addons", "game_framework", "generated", "version");
        Directory.CreateDirectory(generatedVersionRoot);
        var buildInfoPath = Path.Combine(generatedVersionRoot, "build-info.json");
        const string buildInfo = "{\"channel\":\"release\",\"environment\":\"production\",\"build_id\":\"immutable\"}";
        File.WriteAllText(buildInfoPath, buildInfo);
        var service = new SettingsService(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings-store")));

        service.Set("version.channel_override", "qa");
        service.Set("version.environment_override", "local");
        var save = service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(save.Succeeded, "User settings should save without touching immutable build metadata.");
        TestAssert.Equal(buildInfo, File.ReadAllText(buildInfoPath));
        TestAssert.True(!File.Exists(Path.Combine(generatedVersionRoot, LocalJsonSettingsStore.SettingsFileName)), "Settings store must not write into generated version metadata.");
    }

    public static void LocalJsonStoreRemainsAbsentSafeAndPlain()
    {
        using var temp = new TempProject();
        var service = new SettingsService(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings-store")));

        service.InitializeAsync(CreateContext(), CancellationToken.None).GetAwaiter().GetResult();
        service.Set("audio.master_volume", 0.5d);
        var save = service.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        var load = service.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(1, service.RequiredServices.Count);
        TestAssert.Equal(typeof(IDiagnosticsService), service.RequiredServices[0]);
        TestAssert.Equal(0, service.OptionalServices.Count);
        TestAssert.True(save.Succeeded, "Local JSON store should save without Project Default or platform services.");
        TestAssert.True(load.Succeeded, "Local JSON store should load without Project Default or platform services.");

        foreach (var type in new[] { typeof(ISettingsPersistenceStore), typeof(SettingsStoreLoadResult), typeof(LocalJsonSettingsStore) })
        {
            AssertPublicApiDoesNotReferenceForbiddenRuntime(type);
        }
    }

    private static IFrameworkContext CreateContext()
    {
        return new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
    }

    private static void AssertFailedLoad(SettingsLoadResult result, string expectedCode, string tempRoot)
    {
        TestAssert.True(!result.Succeeded, $"Load should fail with {expectedCode}.");
        TestAssert.Equal(SettingsOperationStatus.Failed, result.Status);
        TestAssert.Equal(expectedCode, result.ErrorCode);
        TestAssert.Equal(1, result.Diagnostics.Count);
        var diagnostic = result.Diagnostics[0];
        TestAssert.Equal(expectedCode, diagnostic.Code);
        TestAssert.Equal("GF-SETTINGS", diagnostic.SystemId);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Description), "Diagnostic should include an actionable remediation.");

        foreach (var contextValue in diagnostic.Context.Values)
        {
            TestAssert.True(!contextValue.Contains(tempRoot, StringComparison.Ordinal), "Diagnostic context must not expose full temp paths.");
            TestAssert.True(!contextValue.Contains("{ invalid json", StringComparison.Ordinal), "Diagnostic context must not expose raw JSON payloads.");
        }
    }

    private static void AssertOnlyStoreFilesWereWritten(string tempRoot, string storeRoot)
    {
        var normalizedStoreRoot = Path.GetFullPath(storeRoot);
        var storePrefix = normalizedStoreRoot + Path.DirectorySeparatorChar;
        var writtenFiles = Directory.EnumerateFiles(tempRoot, "*", SearchOption.AllDirectories)
            .Select(Path.GetFullPath)
            .ToArray();

        TestAssert.True(writtenFiles.Length > 0, "Test should have written settings files under the temp store root.");
        foreach (var file in writtenFiles)
        {
            TestAssert.True(
                file.StartsWith(storePrefix, StringComparison.Ordinal) || file.Equals(Path.Combine(normalizedStoreRoot, LocalJsonSettingsStore.SettingsFileName), StringComparison.Ordinal),
                $"Unexpected file outside settings store root: {file}");
        }
    }

    private static void AssertPublicApiDoesNotReferenceForbiddenRuntime(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !ReferencesForbiddenRuntime(memberType),
                $"{type.Name} should not expose forbidden dependency type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        return type
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .SelectMany(PublicMemberReferencedTypes);
    }

    private static IEnumerable<Type> PublicMemberReferencedTypes(MemberInfo member)
    {
        switch (member)
        {
            case ConstructorInfo constructor:
                foreach (var parameter in constructor.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
            case MethodInfo method when !method.IsSpecialName:
                yield return method.ReturnType;
                foreach (var parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
            case PropertyInfo property:
                yield return property.PropertyType;
                break;
        }
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static bool ReferencesForbiddenRuntime(Type type)
    {
        if (type.IsGenericType && type.GetGenericArguments().Any(ReferencesForbiddenRuntime))
        {
            return true;
        }

        var namespaceName = type.Namespace ?? string.Empty;
        if (namespaceName.Equals("Godot", StringComparison.Ordinal) ||
            namespaceName.StartsWith("Godot.", StringComparison.Ordinal))
        {
            return true;
        }

        var name = type.FullName ?? type.Name;
        return ContainsAny(
            name,
            "ProjectDefault",
            "FairyGUI",
            "SoundManager",
            "PlatformSdk",
            "Cloud",
            "Http",
            "Network") ||
            type.Name.Equals("FileAccess", StringComparison.Ordinal) ||
            type.Name.Equals("DirAccess", StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var current = Directory.GetCurrentDirectory();
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (File.Exists(Path.Combine(current, "project.godot")))
            {
                return current;
            }

            current = Directory.GetParent(current)?.FullName ?? "";
        }

        throw new DirectoryNotFoundException("Could not find project.godot.");
    }
}
