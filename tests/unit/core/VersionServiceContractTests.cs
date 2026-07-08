using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class VersionServiceContractTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "ProjectSettings",
        "FileAccess",
        "DirAccess",
        "OS.",
        "Node",
        "PackedScene",
        "GodotObject",
        "Variant",
        "ProjectDefault",
        "FairyGUI",
        "SoundManager",
        "InputHelper",
        "PhantomCamera"
    ];

    public static void VersionContractExposesStablePlainIdentitySurface()
    {
        TestAssert.True(typeof(IFrameworkService).IsAssignableFrom(typeof(IVersionService)), "IVersionService should be lifecycle-compatible.");
        RequireProperty(typeof(IVersionService), nameof(IVersionService.Current), typeof(FrameworkVersionInfo));
        RequireMethod(typeof(IVersionService), nameof(IVersionService.CheckResourceManifest), typeof(VersionCompatibilityResult), typeof(VersionResourceManifestInfo));
        RequireMethod(typeof(IVersionService), nameof(IVersionService.CheckEndpoint), typeof(VersionCompatibilityResult), typeof(VersionEndpointProfile));
        RequireMethod(typeof(IVersionService), nameof(IVersionService.CheckEnvironment), typeof(VersionCompatibilityResult), typeof(string), typeof(VersionEnvironmentPolicyOptions));
        RequireMethod(typeof(IVersionService), nameof(IVersionService.ResolveActiveEnvironment), typeof(VersionEnvironmentResolutionResult), typeof(VersionEnvironmentPolicyOptions));

        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.FrameworkVersion), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.AppVersion), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.BuildId), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.BuildNumber), typeof(int));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.ConfigBuildId), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.ResourceManifestVersion), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.Channel), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.Environment), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.Platform), typeof(string));
        RequireProperty(typeof(FrameworkVersionInfo), nameof(FrameworkVersionInfo.BuildMode), typeof(VersionBuildMode));

        RequireProperty(typeof(VersionCompatibilityResult), nameof(VersionCompatibilityResult.Succeeded), typeof(bool));
        RequireProperty(typeof(VersionCompatibilityResult), nameof(VersionCompatibilityResult.Status), typeof(VersionCompatibilityStatus));
        RequireProperty(typeof(VersionCompatibilityResult), nameof(VersionCompatibilityResult.Issues), typeof(IReadOnlyList<VersionCompatibilityIssue>));
        RequireProperty(typeof(VersionCompatibilityResult), nameof(VersionCompatibilityResult.Message), typeof(string));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.Code), typeof(string));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.Severity), typeof(VersionCompatibilitySeverity));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.FieldName), typeof(string));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.ExpectedValue), typeof(string));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.ActualValue), typeof(string));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.Impact), typeof(VersionCompatibilityImpact));
        RequireProperty(typeof(VersionCompatibilityIssue), nameof(VersionCompatibilityIssue.Message), typeof(string));

        RequireResourceManifestProperties();
        RequireEndpointProfileProperties();
        RequireEnvironmentPolicyProperties();

        foreach (var type in VersionPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void VersionInfoPreservesSeparateRuntimeDimensions()
    {
        var info = new FrameworkVersionInfo(
            frameworkVersion: " 4.0.0-framework ",
            appVersion: " 1.2.3-app ",
            buildId: " build-20260706-a ",
            configBuildId: " config-20260706-b ",
            resourceManifestVersion: " resources-20260706-c ",
            channel: " internal ",
            environment: " qa ",
            platform: " macos ",
            VersionBuildMode.Qa,
            buildNumber: 42);

        TestAssert.Equal("4.0.0-framework", info.FrameworkVersion);
        TestAssert.Equal("1.2.3-app", info.AppVersion);
        TestAssert.Equal("build-20260706-a", info.BuildId);
        TestAssert.Equal(42, info.BuildNumber);
        TestAssert.Equal("config-20260706-b", info.ConfigBuildId);
        TestAssert.Equal("resources-20260706-c", info.ResourceManifestVersion);
        TestAssert.Equal("internal", info.Channel);
        TestAssert.Equal("qa", info.Environment);
        TestAssert.Equal("macos", info.Platform);
        TestAssert.Equal(VersionBuildMode.Qa, info.BuildMode);
        TestAssert.True(
            info.AppVersion != info.FrameworkVersion &&
            info.AppVersion != info.BuildId &&
            info.AppVersion != info.ConfigBuildId &&
            info.AppVersion != info.ResourceManifestVersion,
            "App version must not collapse framework/build/config/resource identity.");

        var manifest = new VersionResourceManifestInfo(
            "manifest-v1",
            "1.2.3-app",
            "resources-20260706-c",
            "build-20260706-a",
            "config-20260706-b",
            "internal",
            "macos",
            minimumAppVersion: "1.2.0");
        var endpoint = new VersionEndpointProfile(
            "endpoint.qa.login",
            "qa",
            "internal",
            "macos",
            minimumAppVersion: "1.2.0",
            buildId: "build-20260706-a",
            configBuildId: "config-20260706-b",
            minimumBuildNumber: 40);

        TestAssert.Equal("manifest-v1", manifest.ManifestFormatVersion);
        TestAssert.Equal("resources-20260706-c", manifest.ResourceManifestVersion);
        TestAssert.Equal("config-20260706-b", manifest.ConfigBuildId);
        TestAssert.Equal("endpoint.qa.login", endpoint.EndpointId);
        TestAssert.Equal("qa", endpoint.Environment);
        TestAssert.Equal("internal", endpoint.Channel);
        TestAssert.Equal("macos", endpoint.Platform);
        TestAssert.Equal("build-20260706-a", endpoint.BuildId);
        TestAssert.Equal("config-20260706-b", endpoint.ConfigBuildId);
        TestAssert.Equal(40, endpoint.MinimumBuildNumber);

        TestAssert.Throws<ArgumentException>(() => new FrameworkVersionInfo("", "1.0.0", "build", "config", "resource", "dev", "local", "macos", VersionBuildMode.Development));
        TestAssert.Throws<ArgumentException>(() => new FrameworkVersionInfo("1.0.0", " ", "build", "config", "resource", "dev", "local", "macos", VersionBuildMode.Development));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new FrameworkVersionInfo("1.0.0", "1.0.0", "build", "config", "resource", "dev", "local", "macos", VersionBuildMode.Development, buildNumber: -1));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new FrameworkVersionInfo("1.0.0", "1.0.0", "build", "config", "resource", "dev", "local", "macos", (VersionBuildMode)999));
        TestAssert.Throws<ArgumentException>(() => new VersionResourceManifestInfo("manifest-v1", "1.0.0", "", "build", "config", "dev", "macos"));
        TestAssert.Throws<ArgumentException>(() => new VersionEndpointProfile(" ", "qa", "internal", "macos"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new VersionEndpointProfile("endpoint.qa.login", "qa", "internal", minimumBuildNumber: -1));
    }

    public static void CompatibilityResultsExposeStablePlainIssueFields()
    {
        var issue = new VersionCompatibilityIssue(
            " gf.version.resource_manifest.channel_mismatch ",
            VersionCompatibilitySeverity.Error,
            " channel ",
            "release",
            "qa",
            VersionCompatibilityImpact.BlocksResourceActivation,
            "Resource manifest channel does not match runtime channel.");
        var result = VersionCompatibilityResult.FromIssues([issue], "Resource manifest compatibility failed.");
        var warning = new VersionCompatibilityIssue(
            "gf.version.metadata.placeholder",
            VersionCompatibilitySeverity.Warning,
            "build_id",
            expectedValue: null,
            actualValue: "local-dev",
            VersionCompatibilityImpact.DiagnosticsOnly,
            "Local placeholder metadata is active.");
        var warningResult = VersionCompatibilityResult.FromIssues([warning], "Version metadata is usable with warnings.");
        var compatible = VersionCompatibilityResult.Compatible();

        TestAssert.Equal("gf.version.resource_manifest.channel_mismatch", issue.Code);
        TestAssert.Equal("channel", issue.FieldName);
        TestAssert.Equal("release", issue.ExpectedValue);
        TestAssert.Equal("qa", issue.ActualValue);
        TestAssert.Equal(VersionCompatibilityStatus.Incompatible, result.Status);
        TestAssert.True(!result.Succeeded, "Incompatible version results should not report success.");
        TestAssert.Equal(1, result.Issues.Count);
        TestAssert.Equal(VersionCompatibilityStatus.CompatibleWithWarnings, warningResult.Status);
        TestAssert.True(warningResult.Succeeded, "Warnings should allow the checked boundary to proceed.");
        TestAssert.Equal(VersionCompatibilityStatus.Compatible, compatible.Status);
        TestAssert.True(compatible.Succeeded, "Compatible result should report success.");
        TestAssert.Equal(0, compatible.Issues.Count);

        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityIssue("", VersionCompatibilitySeverity.Error, "field", "expected", "actual", VersionCompatibilityImpact.BlocksReleaseValidation, "message"));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityIssue("gf.version.bad", VersionCompatibilitySeverity.Error, " ", "expected", "actual", VersionCompatibilityImpact.BlocksReleaseValidation, "message"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new VersionCompatibilityIssue("gf.version.bad", (VersionCompatibilitySeverity)999, "field", "expected", "actual", VersionCompatibilityImpact.BlocksReleaseValidation, "message"));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new VersionCompatibilityIssue("gf.version.bad", VersionCompatibilitySeverity.Error, "field", "expected", "actual", (VersionCompatibilityImpact)999, "message"));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityResult(VersionCompatibilityStatus.Compatible, [warning], "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityResult(VersionCompatibilityStatus.CompatibleWithWarnings, [], "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityResult(VersionCompatibilityStatus.CompatibleWithWarnings, [issue], "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityResult(VersionCompatibilityStatus.Incompatible, [], "Invalid."));
        TestAssert.Throws<ArgumentException>(() => new VersionCompatibilityResult(VersionCompatibilityStatus.Incompatible, [warning], "Invalid."));
        TestAssert.Throws<ArgumentOutOfRangeException>(() => new VersionCompatibilityResult((VersionCompatibilityStatus)999, [], "Invalid."));
    }

    public static void VersionContractSourceAvoidsGodotMiddlewareAndIoLeakage()
    {
        foreach (var path in VersionContractSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden version boundary token {token}.");
            }
        }
    }

    private static void RequireResourceManifestProperties()
    {
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.ManifestFormatVersion), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.AppVersion), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.ResourceManifestVersion), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.BuildId), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.ConfigBuildId), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.Channel), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.Platform), typeof(string));
        RequireProperty(typeof(VersionResourceManifestInfo), nameof(VersionResourceManifestInfo.MinimumAppVersion), typeof(string));
    }

    private static void RequireEndpointProfileProperties()
    {
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.EndpointId), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.Environment), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.Channel), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.Platform), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.MinimumAppVersion), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.BuildId), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.ConfigBuildId), typeof(string));
        RequireProperty(typeof(VersionEndpointProfile), nameof(VersionEndpointProfile.MinimumBuildNumber), typeof(int));
    }

    private static void RequireEnvironmentPolicyProperties()
    {
        RequireProperty(typeof(VersionEnvironmentPolicyOptions), nameof(VersionEnvironmentPolicyOptions.SettingsKey), typeof(string));
        RequireProperty(typeof(VersionEnvironmentPolicyOptions), nameof(VersionEnvironmentPolicyOptions.AllowReleaseStagingOverride), typeof(bool));
        RequireProperty(typeof(VersionEnvironmentPolicyOptions), nameof(VersionEnvironmentPolicyOptions.ReportMissingSettingsService), typeof(bool));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.Succeeded), typeof(bool));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.OverrideApplied), typeof(bool));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.Status), typeof(VersionEnvironmentResolutionStatus));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.ActiveEnvironment), typeof(string));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.MetadataEnvironment), typeof(string));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.RequestedEnvironment), typeof(string));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.SettingsKey), typeof(string));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.PolicyResult), typeof(VersionCompatibilityResult));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.Issues), typeof(IReadOnlyList<VersionCompatibilityIssue>));
        RequireProperty(typeof(VersionEnvironmentResolutionResult), nameof(VersionEnvironmentResolutionResult.Diagnostics), typeof(IReadOnlyList<FrameworkDiagnosticRecord>));
    }

    private static IEnumerable<Type> VersionPublicTypes()
    {
        yield return typeof(IVersionService);
        yield return typeof(FrameworkVersionInfo);
        yield return typeof(VersionBuildMode);
        yield return typeof(VersionCompatibilityStatus);
        yield return typeof(VersionCompatibilitySeverity);
        yield return typeof(VersionCompatibilityImpact);
        yield return typeof(VersionCompatibilityIssue);
        yield return typeof(VersionCompatibilityResult);
        yield return typeof(VersionResourceManifestInfo);
        yield return typeof(VersionEndpointProfile);
        yield return typeof(VersionEnvironmentResolutionStatus);
        yield return typeof(VersionEnvironmentSettingsKeys);
        yield return typeof(VersionEnvironmentPolicyOptions);
        yield return typeof(VersionEnvironmentResolutionResult);
        yield return typeof(VersionEnvironmentPolicy);
        yield return typeof(VersionResourceManifestCompatibility);
        yield return typeof(VersionEndpointCompatibility);
    }

    private static IEnumerable<string> VersionContractSourceFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        var runtime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        return
        [
            Path.Combine(runtime, "IVersionService.cs"),
            Path.Combine(runtime, "FrameworkVersionInfo.cs"),
            Path.Combine(runtime, "VersionBuildMode.cs"),
            Path.Combine(runtime, "VersionCompatibilityStatus.cs"),
            Path.Combine(runtime, "VersionCompatibilitySeverity.cs"),
            Path.Combine(runtime, "VersionCompatibilityImpact.cs"),
            Path.Combine(runtime, "VersionCompatibilityIssue.cs"),
            Path.Combine(runtime, "VersionCompatibilityResult.cs"),
            Path.Combine(runtime, "VersionResourceManifestInfo.cs"),
            Path.Combine(runtime, "VersionEndpointProfile.cs"),
            Path.Combine(runtime, "VersionEnvironmentResolutionStatus.cs"),
            Path.Combine(runtime, "VersionEnvironmentSettingsKeys.cs"),
            Path.Combine(runtime, "VersionEnvironmentPolicyOptions.cs"),
            Path.Combine(runtime, "VersionEnvironmentResolutionResult.cs"),
            Path.Combine(runtime, "VersionEnvironmentPolicy.cs"),
            Path.Combine(runtime, "VersionResourceManifestCompatibility.cs"),
            Path.Combine(runtime, "VersionEndpointCompatibility.cs")
        ];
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

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("FileAccess", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("DirAccess", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("ProjectSettings", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GodotObject", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Variant", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }
}
