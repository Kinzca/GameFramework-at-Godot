using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class ResourceCatalogValidationTests
{
    public static void ResourceCatalogValidationReportsStructuredResultsForInvalidEntries()
    {
        var result = ResourceCatalog.ValidateDefinitions(
        [
            ResourceCatalogEntryDefinition.Scene("scene.default.loading", "res://addons/game_framework_project_default/scenes/default/Loading.tscn"),
            ResourceCatalogEntryDefinition.Config("config.projectdefault.startup", "res://addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes"),
            ResourceCatalogEntryDefinition.Scene("scene.default.loading", "res://addons/game_framework_project_default/scenes/default/MainMenu.tscn"),
            ResourceCatalogEntryDefinition.Scene("Scene.Default.Bad", "res://addons/game_framework_project_default/scenes/default/Bad.tscn"),
            ResourceCatalogEntryDefinition.Scene("", "res://addons/game_framework_project_default/scenes/default/Empty.tscn"),
            new ResourceCatalogEntryDefinition("resource.bad.category", (ResourceCatalogCategory)999, "res://bad/category.tres"),
            new ResourceCatalogEntryDefinition("resource.bad.load_mode", ResourceCatalogCategory.Generic, "res://bad/load.tres", loadMode: (ResourceLoadMode)999),
            new ResourceCatalogEntryDefinition("resource.bad.cache", ResourceCatalogCategory.Generic, "res://bad/cache.tres", cachePolicy: (ResourceCachePolicy)999),
            new ResourceCatalogEntryDefinition("resource.bad.source", ResourceCatalogCategory.Generic, "res://bad/source.tres", source: (ResourceCatalogSource)999),
            new ResourceCatalogEntryDefinition("resource.bad.expected_type", ResourceCatalogCategory.Generic, "res://bad/type.tres", expectedType: " ")
        ]);

        TestAssert.True(!result.Succeeded, "Invalid resource catalog definitions should fail validation.");
        TestAssert.True(result.BlocksCoreBoot, "Core-required invalid catalog definitions should mark Core readiness as blocked.");
        TestAssert.Equal(1, result.ValidEntries.Count);
        TestAssert.Equal("config.projectdefault.startup", result.ValidEntries.Single().ResourceKey);
        TestAssert.Equal(ResourceCatalogCategory.Config, result.ValidEntries.Single().Category);

        var codes = result.Diagnostics.Select(diagnostic => diagnostic.Code).ToArray();

        TestAssert.Equal(ResourceCatalogValidation.MalformedResourceKeyCode, codes[0]);
        TestAssert.Equal(ResourceCatalogValidation.EmptyResourceKeyCode, codes[1]);
        TestAssert.Equal(ResourceCatalogValidation.InvalidCategoryCode, codes[2]);
        TestAssert.Equal(ResourceCatalogValidation.InvalidLoadModeCode, codes[3]);
        TestAssert.Equal(ResourceCatalogValidation.InvalidCachePolicyCode, codes[4]);
        TestAssert.Equal(ResourceCatalogValidation.InvalidSourceCode, codes[5]);
        TestAssert.Equal(ResourceCatalogValidation.EmptyExpectedTypeCode, codes[6]);
        TestAssert.Equal(ResourceCatalogValidation.DuplicateResourceKeyCode, codes[7]);

        foreach (var diagnostic in result.Diagnostics)
        {
            AssertResourceDiagnosticIsActionable(diagnostic);
        }

        TestAssert.True(
            result.ValidEntries.All(entry => entry.ResourceKey != "scene.default.loading"),
            "Duplicate resource keys must not be included as valid entries.");
    }

    public static void ResourceCatalogValidationRejectsUnsafePathsAndSanitizesDiagnostics()
    {
        var cases = new (string Path, string Code)[]
        {
            ("", ResourceCatalogValidation.EmptyResourcePathCode),
            ("https://cdn.example.test/resources/secret.tres", ResourceCatalogValidation.RemoteResourcePathCode),
            ("res://https://cdn.example.test/private/secret.tres", ResourceCatalogValidation.RemoteResourcePathCode),
            ("wss://backend.example.test/socket", ResourceCatalogValidation.RemoteResourcePathCode),
            ("user://patches/resources/secret.tres", ResourceCatalogValidation.UserPatchResourcePathCode),
            ("file:///tmp/project/resources/secret.tres", ResourceCatalogValidation.AbsoluteResourcePathCode),
            ("/Users/chengyibo/private/resources/secret.tres", ResourceCatalogValidation.AbsoluteResourcePathCode),
            ("C:\\project\\resources\\secret.tres", ResourceCatalogValidation.AbsoluteResourcePathCode),
            ("res://../escape/secret.tres", ResourceCatalogValidation.ParentEscapeResourcePathCode),
            ("assets/local/secret.tres", ResourceCatalogValidation.NonResResourcePathCode)
        };
        var definitions = cases
            .Select((item, index) => new ResourceCatalogEntryDefinition(
                $"resource.invalid.path_{index}",
                ResourceCatalogCategory.Generic,
                item.Path))
            .ToArray();

        var result = ResourceCatalog.ValidateDefinitions(definitions);

        TestAssert.True(!result.Succeeded, "Unsafe resource paths should fail validation.");
        TestAssert.Equal(0, result.ValidEntries.Count);
        foreach (var (_, code) in cases)
        {
            TestAssert.True(
                result.Diagnostics.Any(diagnostic => diagnostic.Code == code),
                $"Expected diagnostic code {code}.");
        }

        foreach (var diagnostic in result.Diagnostics)
        {
            AssertResourceDiagnosticIsActionable(diagnostic);
            foreach (var value in diagnostic.Context.Values)
            {
                AssertDoesNotLeakUnsafePath(value);
            }

            AssertDoesNotLeakUnsafePath(diagnostic.Message);
        }

        var doubleDotFileNameResult = ResourceCatalog.ValidateDefinitions(
        [
            new ResourceCatalogEntryDefinition(
                "resource.valid.double_dot_filename",
                ResourceCatalogCategory.Generic,
                "res://assets/v1..2/icon.tres")
        ]);

        TestAssert.True(doubleDotFileNameResult.Succeeded, "Only parent-directory segments should be rejected as path escape.");
        TestAssert.Equal("res://assets/v1..2/icon.tres", doubleDotFileNameResult.ValidEntries.Single().Path);
    }

    public static void ResourceCatalogValidationDetectsExpectedTypeCategoryMismatches()
    {
        var result = ResourceCatalog.ValidateDefinitions(
        [
            new ResourceCatalogEntryDefinition("scene.bad.type", ResourceCatalogCategory.Scene, "res://addons/game_framework_project_default/scenes/default/Loading.tscn", ResourceCatalogEntry.ControlExpectedType),
            new ResourceCatalogEntryDefinition("ui.bad.type", ResourceCatalogCategory.Ui, "res://ui/default/LoadingPanel.tscn", ResourceCatalogEntry.PackedSceneExpectedType),
            new ResourceCatalogEntryDefinition("ui.package.bytes", ResourceCatalogCategory.Ui, "res://addons/game_framework_project_default/fairygui/FrameworkHome/FrameworkHome_fui.bytes", ResourceCatalogEntry.BytesExpectedType),
            new ResourceCatalogEntryDefinition("config.bad.type", ResourceCatalogCategory.Config, "res://addons/game_framework_project_default/generated/config/bin/projectdefault_startupconfig.bytes", ResourceCatalogEntry.ResourceExpectedType)
        ]);

        TestAssert.True(!result.Succeeded, "Category/type mismatch should fail validation.");
        TestAssert.Equal(1, result.ValidEntries.Count);
        TestAssert.Equal("ui.package.bytes", result.ValidEntries.Single().ResourceKey);
        TestAssert.Equal(
            3,
            result.Diagnostics.Count(diagnostic => diagnostic.Code == ResourceCatalogValidation.ExpectedTypeMismatchCode));
        TestAssert.True(
            result.Diagnostics.Any(diagnostic => diagnostic.Context.TryGetValue("required_expected_type", out var value) && value == ResourceCatalogEntry.PackedSceneExpectedType),
            "Scene category should require PackedScene.");
        TestAssert.True(
            result.Diagnostics.Any(diagnostic => diagnostic.Context.TryGetValue("required_expected_type", out var value) &&
                value.Contains(ResourceCatalogEntry.ControlExpectedType, StringComparison.Ordinal) &&
                value.Contains(ResourceCatalogEntry.BytesExpectedType, StringComparison.Ordinal)),
            "UI category should allow Control or Bytes.");
        TestAssert.True(
            result.Diagnostics.Any(diagnostic => diagnostic.Context.TryGetValue("required_expected_type", out var value) && value == ResourceCatalogEntry.BytesExpectedType),
            "Config category should require Bytes.");
    }

    public static void ResourceCatalogValidationDistinguishesCoreBlockingAndDegradedCatalogProblems()
    {
        using var installedPackage = new ProjectDefaultPackageFixture();
        var result = ResourceCatalog.ValidateDefinitions(
        [
            ResourceCatalogEntryDefinition.Scene(
                "scene.core.present",
                "res://addons/game_framework_project_default/scenes/default/Loading.tscn",
                bootImpact: ResourceCatalogBootImpact.CoreRequired),
            ResourceCatalogEntryDefinition.Scene(
                "scene.core.missing",
                "res://addons/game_framework_project_default/scenes/default/MissingCoreScene.tscn",
                bootImpact: ResourceCatalogBootImpact.CoreRequired),
            ResourceCatalogEntryDefinition.Scene(
                "scene.projectdefault.missing",
                "res://addons/game_framework_project_default/scenes/default/MissingProjectDefaultScene.tscn",
                bootImpact: ResourceCatalogBootImpact.ProjectDefault),
            ResourceCatalogEntryDefinition.Ui(
                "ui.optional.missing",
                "res://ui/default/MissingLoadingPanel.tscn",
                bootImpact: ResourceCatalogBootImpact.Optional)
        ], new ResourceCatalogValidationOptions(installedPackage.Root, checkLocalFiles: true));

        TestAssert.True(!result.Succeeded, "Missing local files should fail validation when file checks are enabled.");
        TestAssert.True(result.BlocksCoreBoot, "Core-required missing files should block Core readiness.");
        TestAssert.Equal(1, result.ValidEntries.Count);
        TestAssert.Equal("scene.core.present", result.ValidEntries.Single().ResourceKey);

        var missingDiagnostics = result.Diagnostics
            .Where(diagnostic => diagnostic.Code == ResourceCatalogValidation.MissingLocalFileCode)
            .ToArray();

        TestAssert.Equal(3, missingDiagnostics.Length);
        var coreMissing = missingDiagnostics.Single(diagnostic => diagnostic.Context["resource_key"] == "scene.core.missing");
        var projectDefaultMissing = missingDiagnostics.Single(diagnostic => diagnostic.Context["resource_key"] == "scene.projectdefault.missing");
        var optionalMissing = missingDiagnostics.Single(diagnostic => diagnostic.Context["resource_key"] == "ui.optional.missing");

        TestAssert.Equal(ResourceCatalogBootImpact.CoreRequired, coreMissing.BootImpact);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, coreMissing.Severity);
        TestAssert.True(coreMissing.BlocksBoot, "Core-required missing resources should block boot.");
        TestAssert.Equal(ResourceCatalogBootImpact.ProjectDefault, projectDefaultMissing.BootImpact);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, projectDefaultMissing.Severity);
        TestAssert.True(!projectDefaultMissing.BlocksBoot, "Project Default missing resources should not block Core-only boot.");
        TestAssert.Equal(ResourceCatalogBootImpact.Optional, optionalMissing.BootImpact);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, optionalMissing.Severity);
        TestAssert.True(!optionalMissing.BlocksBoot, "Optional missing resources should not block Core-only boot.");

        foreach (var diagnostic in missingDiagnostics)
        {
            AssertDoesNotLeakUnsafePath(diagnostic.Context["path"]);
        }
    }

    public static void ResourceCatalogValidationDiagnosticsRemainPlainValuesAndActionable()
    {
        var result = ResourceCatalog.ValidateDefinitions(
        [
            ResourceCatalogEntryDefinition.Scene("scene.secret.absolute", "/Users/chengyibo/private/Scene.tscn")
        ]);
        var diagnostic = result.Diagnostics.Single();

        AssertResourceDiagnosticIsActionable(diagnostic);
        TestAssert.Equal("GF-RESOURCE", diagnostic.SystemId);
        TestAssert.Equal(ResourceCatalogValidation.AbsoluteResourcePathCode, diagnostic.Code);
        TestAssert.Equal("[redacted]", diagnostic.Context["path"]);
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), "GF-RESOURCE diagnostics should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0016"), "GF-RESOURCE diagnostics should link ADR-0016.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-007"), "GF-RESOURCE diagnostics should link resource traceability.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "GF-RESOURCE diagnostics should link diagnostics traceability.");
        AssertDoesNotLeakUnsafePath(diagnostic.Message);

        foreach (var type in ResourceValidationPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }
    }

    public static void ResourceCatalogValidationAvoidsRuntimeLoadAndDeferredSystemDrift()
    {
        foreach (var path in ResourceValidationSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenRuntimeTokens())
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{path} must stay validation-only and avoid runtime token {token}.");
            }
        }
    }

    private static IReadOnlyList<Type> ResourceValidationPublicTypes()
    {
        return
        [
            typeof(ResourceCatalogEntryDefinition),
            typeof(ResourceCatalogBootImpact),
            typeof(ResourceCatalogValidationOptions),
            typeof(ResourceCatalogValidationResult),
            typeof(ResourceCatalogValidationDiagnostic),
            typeof(ResourceCatalogValueValidationResult),
            typeof(ResourceCatalogValidation)
        ];
    }

    private static IReadOnlyList<string> ResourceValidationSourceFiles()
    {
        var runtimeRoot = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        return
        [
            Path.Combine(runtimeRoot, "ResourceCatalogEntryDefinition.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogBootImpact.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogValidationOptions.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogValidationResult.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogValidationDiagnostic.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogValueValidationResult.cs"),
            Path.Combine(runtimeRoot, "ResourceCatalogValidation.cs")
        ];
    }

    private static IReadOnlyList<string> ForbiddenRuntimeTokens()
    {
        return
        [
            "ResourceLoader",
            "SceneTree",
            "FileAccess",
            "ChangeSceneToFile",
            "ChangeSceneToPacked",
            "Godot.Node",
            "Godot.Resource",
            "Godot.GodotObject",
            "FairyGUI",
            "SoundManager",
            "PlatformSdk",
            "JsonSerializer",
            "Luban",
            "Excel"
        ];
    }

    private static void AssertResourceDiagnosticIsActionable(ResourceCatalogValidationDiagnostic diagnostic)
    {
        TestAssert.True(diagnostic.Code.StartsWith("gf.resource.", StringComparison.Ordinal), "Diagnostic code should use the GF-RESOURCE namespace.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.Message), "Diagnostic message should be readable.");
        TestAssert.True(
            diagnostic.Severity is FrameworkDiagnosticSeverity.Warning or FrameworkDiagnosticSeverity.Error,
            "Diagnostic severity should classify validation failures.");
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Label), "Diagnostic action label should be present.");
        TestAssert.True(!string.IsNullOrWhiteSpace(diagnostic.SuggestedAction.Description), "Diagnostic action should explain remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Count > 0, "Diagnostic should cite related ADRs.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Count > 0, "Diagnostic should cite related traceability ids.");
    }

    private static void AssertDoesNotLeakUnsafePath(string value)
    {
        foreach (var token in UnsafeLeakTokens())
        {
            TestAssert.True(
                !value.Contains(token, StringComparison.OrdinalIgnoreCase),
                $"Diagnostic value should not leak unsafe token {token}: {value}");
        }
    }

    private static IReadOnlyList<string> UnsafeLeakTokens()
    {
        return
        [
            "/Users/",
            "/tmp/",
            "cdn.example",
            "backend.example",
            "https://",
            "http://",
            "wss://",
            "file://",
            "C:/project"
        ];
    }

    private static void AssertPublicApiIsPlain(Type payloadType)
    {
        foreach (var memberType in PublicApiTypes(payloadType))
        {
            TestAssert.True(
                !IsForbiddenPayloadType(memberType),
                $"{payloadType.Name} should not expose forbidden runtime object type {memberType.FullName}.");
        }
    }

    private static IEnumerable<Type> PublicApiTypes(Type owner)
    {
        return owner
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
            .SelectMany(PublicMemberReferencedTypes);
    }

    private static IEnumerable<Type> PublicMemberReferencedTypes(MemberInfo member)
    {
        switch (member)
        {
            case PropertyInfo property:
                yield return property.PropertyType;
                break;
            case FieldInfo field:
                yield return field.FieldType;
                break;
            case MethodInfo method when !method.IsSpecialName:
                yield return method.ReturnType;
                foreach (var parameter in method.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
            case ConstructorInfo constructor:
                foreach (var parameter in constructor.GetParameters())
                {
                    yield return parameter.ParameterType;
                }

                break;
        }
    }

    private static bool IsForbiddenPayloadType(Type type)
    {
        if (type.IsByRef)
        {
            type = type.GetElementType()!;
        }

        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        if (effectiveType.IsGenericType)
        {
            return effectiveType.GetGenericArguments().Any(IsForbiddenPayloadType);
        }

        if (effectiveType.IsGenericParameter)
        {
            return false;
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(effectiveType) ||
            ContainsAny(
                effectiveType.FullName ?? effectiveType.Name,
                "Node",
                "SceneTree",
                "Variant",
                "FairyGUI",
                "SoundManager",
                "PlatformSdk");
    }

    private static bool ContainsAny(string value, params string[] patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }
}
