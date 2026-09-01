using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class FairyGuiUiFormRegistryTests
{
    public static void RegistryAcceptsValidLoadingHomeAndGuideDescriptors()
    {
        var result = FairyGuiUiFormRegistry.TryCreate(CreateValidDescriptors(), out var registry);

        TestAssert.True(result.Succeeded, "Valid FairyGUI UIForm descriptors should register without diagnostics.");
        TestAssert.True(registry is not null, "Successful registration should produce a registry.");
        TestAssert.Equal(3, registry!.Count);
        TestAssert.True(registry.Contains("ui.fairygui.loading"), "Registry should contain Loading UIForm.");
        TestAssert.True(registry.TryGet("ui.fairygui.home", out var home), "Registry should resolve Home by stable UiKey.");
        TestAssert.Equal("ui.fairygui.home", home!.UiKey);
        TestAssert.Equal(UiLayer.Screen, home.Layer);
        TestAssert.Equal("ui.fairygui.home", home.PackageResourceKey);
        TestAssert.Equal("FrameworkHome", home.PackageName);
        TestAssert.Equal("framework_home_main", home.ComponentName);
        TestAssert.Equal("FrameworkHomeBinding", home.GeneratedBindingTypeName);
        TestAssert.True(result.Descriptors.All(descriptor => UiKey.TryNormalize(descriptor.UiKey, out _)), "Descriptors should expose normalized UI keys.");
        TestAssert.True(result.Descriptors.All(descriptor => ResourceKey.TryNormalize(descriptor.PackageResourceKey, out _)), "Descriptors should expose normalized package resource keys.");
    }

    public static void RegistryLifecycleStatesCoverUiFormOpenCloseAndFailurePath()
    {
        var states = Enum.GetValues<FairyGuiUiFormLifecycleState>();

        RequireState(states, FairyGuiUiFormLifecycleState.Registered);
        RequireState(states, FairyGuiUiFormLifecycleState.LoadingPackage);
        RequireState(states, FairyGuiUiFormLifecycleState.Opening);
        RequireState(states, FairyGuiUiFormLifecycleState.Opened);
        RequireState(states, FairyGuiUiFormLifecycleState.Closing);
        RequireState(states, FairyGuiUiFormLifecycleState.Closed);
        RequireState(states, FairyGuiUiFormLifecycleState.Failed);
        RequireState(states, FairyGuiUiFormLifecycleState.Disposed);
        TestAssert.Equal(8, states.Length);
    }

    public static void RegistryReportsDuplicateInvalidAndMissingDescriptorDiagnosticsTogether()
    {
        var descriptors = new FairyGuiUiFormDescriptor?[]
        {
            new(
                "ui.fairygui.loading",
                UiLayer.Loading,
                "ui.fairygui.loading",
                "FrameworkLoading",
                "framework_load_main",
                "FrameworkLoadingBinding"),
            new(
                "ui.fairygui.loading",
                UiLayer.Screen,
                "ui.fairygui.loading_duplicate",
                "FrameworkLoadingDuplicate",
                "framework_load_duplicate",
                "FrameworkLoadingDuplicateBinding"),
            new(
                "ui.fairygui.guide",
                UiLayer.Screen,
                "ui.fairygui.guide",
                "FrameworkGuide",
                "framework_guide_main",
                "1InvalidBindingName"),
            new(
                "UI.FairyGUI.Invalid",
                UiLayer.Screen,
                "ui.fairygui.invalid",
                "FrameworkInvalid",
                "framework_invalid_main",
                "FrameworkInvalidBinding"),
            new(
                "ui.fairygui.invalid_package",
                UiLayer.Screen,
                "UI.FairyGUI.Package",
                "FrameworkInvalidPackage",
                "framework_invalid_package_main",
                "FrameworkInvalidPackageBinding"),
            new(
                "ui.fairygui.missing_package",
                UiLayer.Screen,
                "ui.fairygui.missing_package",
                "",
                "framework_missing_package_main",
                "FrameworkMissingPackageBinding"),
            new(
                "ui.fairygui.missing_component",
                UiLayer.Screen,
                "ui.fairygui.missing_component",
                "FrameworkMissingComponent",
                "",
                "FrameworkMissingComponentBinding"),
            new(
                "ui.fairygui.invalid_layer",
                (UiLayer)999,
                "ui.fairygui.invalid_layer",
                "FrameworkInvalidLayer",
                "framework_invalid_layer_main",
                "FrameworkInvalidLayerBinding"),
            new(
                "ui.fairygui.safe",
                UiLayer.Screen,
                "ui.fairygui.safe",
                "FrameworkSafe",
                "framework_safe_main",
                "FrameworkSafeBinding"),
            null
        };

        var result = FairyGuiUiFormRegistry.TryCreate(descriptors, out var registry);

        TestAssert.True(!result.Succeeded, "Invalid descriptor set should fail registration.");
        TestAssert.True(registry is null, "Failed registration should not return a partially usable registry.");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.duplicate_key", "ui.fairygui.loading");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.invalid_binding_type", "ui.fairygui.guide");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.invalid_ui_key", "UI.FairyGUI.Invalid");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.invalid_package_key", "UI.FairyGUI.Package");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.missing_package_name", "ui.fairygui.missing_package");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.missing_component_name", "ui.fairygui.missing_component");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.invalid_layer", "999");
        AssertDiagnostic(result, "gf.ui.fairygui.uiform.descriptor_null", "null");
        TestAssert.Equal(1, result.Descriptors.Count);
        TestAssert.Equal("ui.fairygui.safe", result.Descriptors[0].UiKey);
        TestAssert.True(
            result.Diagnostics.All(diagnostic => !diagnostic.BlocksCoreBoot),
            "UIForm descriptor issues must not block reusable Core boot.");
        TestAssert.True(
            result.Diagnostics.All(diagnostic => diagnostic.SystemId == "GF-UI"),
            "UIForm registry diagnostics should route to GF-UI.");
        TestAssert.True(
            result.Diagnostics.All(diagnostic => diagnostic.RelatedAdrIds.Contains("ADR-0009") && diagnostic.RelatedAdrIds.Contains("ADR-0016")),
            "UIForm registry diagnostics should link UI and diagnostics ADRs.");
    }

    public static void RegistryDiagnosticsSanitizeUnsafeContextAndStayActionable()
    {
        var diagnostic = new FairyGuiUiFormRegistryDiagnostic(
            "gf.ui.fairygui.uiform.test",
            "Test diagnostic.",
            FrameworkDiagnosticSeverity.Warning,
            new FrameworkDiagnosticAction(
                "Fix descriptor",
                "Use project-relative keys and generated binding names.",
                command: null,
                documentPath: "ccgs-data/production/qa/evidence/fairygui-uiform-lifecycle.md"),
            new Dictionary<string, string>
            {
                ["unsafe_user_path"] = "/Users/example/project/addons/fairygui/plugin.cfg",
                ["unsafe_temp_path"] = "/private/tmp/fairygui/plugin.cfg",
                ["unsafe_windows_path"] = "C:/Users/example/project/addons/fairygui/plugin.cfg",
                ["safe_project_relative_path"] = "addons/fairygui/plugin.cfg",
                ["safe_key"] = "ui.fairygui.loading"
            });

        TestAssert.Equal("GF-UI", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticAudience.Developer, diagnostic.Audience);
        TestAssert.True(!diagnostic.BlocksCoreBoot, "Registry diagnostics should be Project Default scoped.");
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_user_path"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_temp_path"]);
        TestAssert.Equal("[redacted]", diagnostic.Context["unsafe_windows_path"]);
        TestAssert.Equal("addons/fairygui/plugin.cfg", diagnostic.Context["safe_project_relative_path"]);
        TestAssert.Equal("ui.fairygui.loading", diagnostic.Context["safe_key"]);
        TestAssert.True(diagnostic.SuggestedAction.Description.Contains("project-relative", StringComparison.Ordinal), "Diagnostic action should tell the developer how to repair the descriptor.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-017"), "Diagnostics should trace to actionable setup issue requirement.");
    }

    public static void CoreUiContractsRemainFreeOfFairyGuiUiFormRegistryTypes()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));

        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("UIForm", StringComparison.Ordinal), "Core runtime source must not reference UIForm adapter types.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not depend on Project Default.");

        foreach (var type in new[]
        {
            typeof(FairyGuiUiFormDescriptor),
            typeof(FairyGuiUiFormRegistry),
            typeof(FairyGuiUiFormRegistrationResult),
            typeof(FairyGuiUiFormRegistryDiagnostic)
        })
        {
            AssertPublicApiIsPlain(type);
            TestAssert.Equal("GameFrameworkAtGodot.Runtime.FairyGui", type.Namespace);
        }
    }

    public static void MissingFairyGuiRegistryDoesNotBlockFallbackUiOrCoreBoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();

        var uiService = root.GetService<IUiService>();
        var invalidRegistry = FairyGuiUiFormRegistry.TryCreate(
            [
                new FairyGuiUiFormDescriptor(
                    "ui.fairygui.loading",
                    UiLayer.Loading,
                    "ui.fairygui.loading",
                    "FrameworkLoading",
                    "framework_load_main",
                    "1Invalid")
            ],
            out var registry);
        var fallbackOpen = uiService
            .OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(uiService is FallbackUiService, "Core-only boot should keep fallback UI service without FairyGUI UIForm registry.");
        TestAssert.True(!invalidRegistry.Succeeded, "Invalid FairyGUI registry should fail Project Default validation only.");
        TestAssert.True(registry is null, "Invalid FairyGUI registry should not create a usable registry.");
        TestAssert.True(!invalidRegistry.BlocksCoreBoot, "Invalid Project Default UIForm descriptors must not block Core boot.");
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackOpen.Status);

        root.ShutdownFrameworkAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    private static IReadOnlyList<FairyGuiUiFormDescriptor> CreateValidDescriptors()
    {
        return
        [
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.loading",
                UiLayer.Loading,
                "ui.fairygui.loading",
                "FrameworkLoading",
                "framework_load_main",
                "FrameworkLoadingBinding"),
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.home",
                UiLayer.Screen,
                "ui.fairygui.home",
                "FrameworkHome",
                "framework_home_main",
                "FrameworkHomeBinding"),
            new FairyGuiUiFormDescriptor(
                "ui.fairygui.guide",
                UiLayer.Screen,
                "ui.fairygui.guide",
                "FrameworkGuide",
                "framework_guide_main")
        ];
    }

    private static void AssertDiagnostic(
        FairyGuiUiFormRegistrationResult result,
        string code,
        string expectedContextValue)
    {
        var diagnostic = result.Diagnostics.SingleOrDefault(candidate => candidate.Code == code);
        TestAssert.True(diagnostic is not null, "Expected registry diagnostic: " + code);
        TestAssert.True(
            diagnostic!.Context.Values.Contains(expectedContextValue),
            "Expected diagnostic context to include `" + expectedContextValue + "` for " + code + ".");
        TestAssert.True(
            diagnostic.SuggestedAction.Label.Contains("FairyGUI UIForm", StringComparison.Ordinal),
            "Diagnostic should name the UIForm descriptor repair action.");
    }

    private static void RequireState(
        FairyGuiUiFormLifecycleState[] states,
        FairyGuiUiFormLifecycleState expected)
    {
        TestAssert.True(states.Contains(expected), "Missing UIForm lifecycle state: " + expected);
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        var forbiddenTypeNames = new[]
        {
            "Godot.Node",
            "Godot.Control",
            "Godot.Resource",
            "Godot.PackedScene",
            "Godot.Variant"
        };

        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var propertyTypeName = property.PropertyType.FullName ?? property.PropertyType.Name;
            TestAssert.True(
                !forbiddenTypeNames.Any(propertyTypeName.Contains),
                type.Name + "." + property.Name + " exposes forbidden runtime type: " + propertyTypeName);
        }

        foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public).Where(method => !method.IsSpecialName))
        {
            var returnTypeName = method.ReturnType.FullName ?? method.ReturnType.Name;
            TestAssert.True(
                !forbiddenTypeNames.Any(returnTypeName.Contains),
                type.Name + "." + method.Name + " returns forbidden runtime type: " + returnTypeName);
            foreach (var parameter in method.GetParameters())
            {
                var parameterTypeName = parameter.ParameterType.FullName ?? parameter.ParameterType.Name;
                TestAssert.True(
                    !forbiddenTypeNames.Any(parameterTypeName.Contains),
                    type.Name + "." + method.Name + " parameter exposes forbidden runtime type: " + parameterTypeName);
            }
        }
    }
}
