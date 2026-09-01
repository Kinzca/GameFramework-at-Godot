using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkAtGodot.ProjectDefault.Generated.FairyGui;

internal static class FairyGuiTemplateUiFormFlowTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/fairygui-uiform-template-flow.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/story-004-loading-home-guide-uiform-bindings-and-navigation.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/fairygui-uiform-lifecycle-generated-binding/EPIC.md";

    public static void DefaultRegistrationsUseGeneratedBindingKeysAndPackages()
    {
        var descriptors = FairyGuiTemplateUiFormFlow.CreateDefaultDescriptors();
        var registration = FairyGuiUiFormRegistry.TryCreate(descriptors, out var registry);

        TestAssert.True(registration.Succeeded, "Default template UIForm descriptors should register cleanly.");
        TestAssert.True(registry is not null, "Default template registry should be created.");
        TestAssert.Equal(3, descriptors.Count);
        AssertDescriptor(
            descriptors[0],
            FrameworkLoadingBinding.UiKey,
            UiLayer.Loading,
            FrameworkLoadingBinding.PackageName,
            FrameworkLoadingBinding.ComponentName,
            nameof(FrameworkLoadingBinding));
        AssertDescriptor(
            descriptors[1],
            FrameworkHomeBinding.UiKey,
            UiLayer.Screen,
            FrameworkHomeBinding.PackageName,
            FrameworkHomeBinding.ComponentName,
            nameof(FrameworkHomeBinding));
        AssertDescriptor(
            descriptors[2],
            FrameworkGuideBinding.UiKey,
            UiLayer.Screen,
            FrameworkGuideBinding.PackageName,
            FrameworkGuideBinding.ComponentName,
            nameof(FrameworkGuideBinding));
        TestAssert.True(registry!.Contains(FrameworkLoadingBinding.UiKey), "Registry should contain generated Loading key.");
        TestAssert.True(registry.Contains(FrameworkHomeBinding.UiKey), "Registry should contain generated Home key.");
        TestAssert.True(registry.Contains(FrameworkGuideBinding.UiKey), "Registry should contain generated Guide key.");
    }

    public static void LoadingBindingUpdatesProgressAndPercentWithoutCopyRewrite()
    {
        var host = new RecordingTemplateBindingHost();
        var flow = CreateFlow(host, out var ui, out var diagnostics);

        var first = flow
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(0, "Boot"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var second = flow
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(100, "Ready"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(first.Succeeded, first.Message);
        TestAssert.True(second.Succeeded, second.Message);
        TestAssert.Equal(2, host.LoadingRequests.Count);
        TestAssert.Equal(FrameworkLoadingBinding.TitleTextName, host.LoadingRequests[0].TitleTextMemberName);
        TestAssert.Equal(FrameworkLoadingBinding.LoadingTextName, host.LoadingRequests[0].LoadingTextMemberName);
        TestAssert.Equal(FrameworkLoadingBinding.ProgressBarName, host.LoadingRequests[0].ProgressBarMemberName);
        TestAssert.Equal(FrameworkLoadingBinding.PercentTextName, host.LoadingRequests[0].PercentTextMemberName);
        TestAssert.Equal("Godot游戏框架", host.LoadingRequests[0].TitleText);
        TestAssert.Equal("框架初始化中", host.LoadingRequests[0].LoadingText);
        TestAssert.Equal(0, host.LoadingRequests[0].Status.ProgressPercent);
        TestAssert.Equal("0%", host.LoadingRequests[0].Status.PercentText);
        TestAssert.Equal(100, host.LoadingRequests[1].Status.ProgressPercent);
        TestAssert.Equal("100%", host.LoadingRequests[1].Status.PercentText);
        TestAssert.Equal("Ready", host.LoadingRequests[1].Status.StatusText);
        TestAssert.Equal(FrameworkLoadingBinding.UiKey, ui.OpenCalls[0].UiKey);
        TestAssert.Equal(FrameworkLoadingBinding.UiKey, ui.OpenCalls[1].UiKey);
        TestAssert.True(host.HomeNavigationRequests.Count == 0, "Loading binding should not rewrite Home text or bind Home controls.");
        TestAssert.True(host.GuideContentRequests.Count == 0, "Loading binding should not rewrite Guide content.");
        TestAssert.True(
            diagnostics.Recent().All(record => record.Code != "gf.ui.fairygui.uiform.binding_member_missing"),
            "Happy path Loading binding should not emit missing-member diagnostics.");
    }

    public static void HomeGuideNavigationUsesUiServiceLifecycleAndBackButton()
    {
        var host = new RecordingTemplateBindingHost();
        var flow = CreateFlow(host, out var ui, out _);

        var home = flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();
        var toGuide = host.HomeNavigationRequests.Single().NavigateAsync(CancellationToken.None).GetAwaiter().GetResult();
        var backHome = host.GuideBackNavigationRequests.Single().NavigateAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.Equal(FrameworkHomeBinding.LearnButtonName, host.HomeNavigationRequests[0].ButtonMemberName);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, host.HomeNavigationRequests[0].TargetUiKey);
        TestAssert.Equal(2, host.HomeTextRequests.Count);
        TestAssert.Equal(FrameworkHomeBinding.TitleTextName, host.HomeTextRequests[0].TitleTextMemberName);
        TestAssert.Equal(FrameworkHomeBinding.SubtitleTextName, host.HomeTextRequests[0].SubtitleTextMemberName);
        TestAssert.Equal(FrameworkHomeBinding.LanguageButtonName, host.HomeLanguageSwitchRequests[0].LanguageButtonMemberName);
        TestAssert.Equal("Godot游戏框架", host.HomeTextRequests[0].Text.TitleText);
        TestAssert.Equal("中", host.HomeTextRequests[0].Text.LanguageButtonText);
        TestAssert.True(toGuide.Succeeded, toGuide.Message);
        TestAssert.Equal(FairyGuiTemplateUiFormNavigationStatus.Completed, toGuide.Status);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, toGuide.SourceUiKey);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, toGuide.TargetUiKey);
        TestAssert.Equal(1, host.GuideContentRequests.Count);
        TestAssert.Equal(1, host.GuideBackNavigationRequests.Count);
        TestAssert.Equal(FrameworkGuideBinding.BackButtonName, host.GuideBackNavigationRequests[0].ButtonMemberName);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, host.GuideBackNavigationRequests[0].TargetUiKey);
        AssertGuideContentRequest(host.GuideContentRequests[0]);
        TestAssert.Equal("返回", host.GuideContentRequests[0].BackButtonText);
        TestAssert.True(backHome.Succeeded, backHome.Message);
        TestAssert.Equal(FrameworkGuideBinding.UiKey, backHome.SourceUiKey);
        TestAssert.Equal(FrameworkHomeBinding.UiKey, backHome.TargetUiKey);
        TestAssert.True(ui.CloseByKeyCalls.Any(call => call.UiKey == FrameworkHomeBinding.UiKey && call.Reason == "home-to-guide"), "Home -> Guide should close Home through IUiService.");
        TestAssert.True(ui.CloseByKeyCalls.Any(call => call.UiKey == FrameworkGuideBinding.UiKey && call.Reason == "guide-to-home"), "Guide back should close Guide through IUiService.");
        TestAssert.Equal(2, ui.OpenCalls.Count(call => call.UiKey == FrameworkHomeBinding.UiKey));
        TestAssert.Equal(1, ui.OpenCalls.Count(call => call.UiKey == FrameworkGuideBinding.UiKey));
    }

    public static void HomeLanguageSwitchCyclesGeneratedLocalizationAndGuideContent()
    {
        var host = new RecordingTemplateBindingHost();
        var localization = new DefaultTemplateLocalizationCatalog(
            CreateLoadedConfigService(),
            DefaultTemplateLocalizationCatalog.ChineseLocaleKey);
        var flow = CreateFlow(
            host,
            out _,
            out _,
            localization);

        var home = flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();
        host.HomeLanguageSwitchRequests[0].SwitchLocaleAsync(CancellationToken.None).GetAwaiter().GetResult();
        host.HomeLanguageSwitchRequests[0].SwitchLocaleAsync(CancellationToken.None).GetAwaiter().GetResult();
        host.HomeLanguageSwitchRequests[0].SwitchLocaleAsync(CancellationToken.None).GetAwaiter().GetResult();
        var guide = flow.OpenGuideAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(home.Succeeded, home.Message);
        TestAssert.Equal(4, localization.SupportedLocaleKeys.Count);
        TestAssert.Equal(DefaultTemplateLocalizationCatalog.TraditionalChineseLocaleKey, localization.SupportedLocaleKeys[1]);
        TestAssert.Equal("Godot游戏框架", host.HomeTextRequests[0].Text.TitleText);
        TestAssert.Equal("中", host.HomeTextRequests[0].Text.LanguageButtonText);
        TestAssert.Equal("Godot遊戲框架", host.HomeTextRequests[1].Text.TitleText);
        TestAssert.Equal("繁", host.HomeTextRequests[1].Text.LanguageButtonText);
        TestAssert.Equal("Godot Game Framework", host.HomeTextRequests[2].Text.TitleText);
        TestAssert.Equal("EN", host.HomeTextRequests[2].Text.LanguageButtonText);
        TestAssert.Equal("Godotゲームフレームワーク", host.HomeTextRequests[3].Text.TitleText);
        TestAssert.Equal("日", host.HomeTextRequests[3].Text.LanguageButtonText);
        TestAssert.True(guide.Succeeded, guide.Message);
        TestAssert.Equal("戻る", host.GuideContentRequests[0].BackButtonText);
        TestAssert.Equal("起動フロー", host.GuideContentRequests[0].Sections[0].NavigationTitle);
        TestAssert.True(
            host.GuideContentRequests[0].Sections[0].MainContentBody.Contains("GameFrameworkRoot", StringComparison.Ordinal),
            "Japanese Guide copy should still teach the GameFrameworkRoot runtime path.");

        var traditionalCatalog = new DefaultTemplateLocalizationCatalog(
            CreateLoadedConfigService(),
            DefaultTemplateLocalizationCatalog.TraditionalChineseLocaleKey);
        TestAssert.Equal("啟動閉環", traditionalCatalog.CreateGuideSections()[0].NavigationTitle);
    }

    public static void MissingBindingReportsDiagnosticAndFallbackRouteStaysUsable()
    {
        var host = new RecordingTemplateBindingHost
        {
            LoadingResult = FairyGuiTemplateUiFormBindingResult.MissingMember(FrameworkLoadingBinding.ProgressBarName)
        };
        var flow = CreateFlow(host, out var ui, out var diagnostics);

        var missingLoading = flow
            .OpenLoadingAsync(new FairyGuiTemplateLoadingStatus(35, "Loading"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(FairyGuiTemplateUiFormBindingStatus.MissingMember, missingLoading.Status);
        AssertDiagnostic(diagnostics, "gf.ui.fairygui.uiform.binding_member_missing", FrameworkLoadingBinding.UiKey);

        host.LoadingResult = FairyGuiTemplateUiFormBindingResult.Bound();
        host.HomeNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
            FrameworkHomeBinding.LearnButtonName,
            FrameworkGuideBinding.UiKey);
        var missingHomeNavigation = flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FairyGuiTemplateUiFormBindingStatus.MissingNavigationTarget, missingHomeNavigation.Status);
        AssertDiagnostic(diagnostics, "gf.ui.fairygui.uiform.navigation_target_missing", FrameworkHomeBinding.UiKey);

        host.HomeNavigationResult = FairyGuiTemplateUiFormBindingResult.Bound();
        host.GuideBackNavigationResult = FairyGuiTemplateUiFormBindingResult.MissingNavigationTarget(
            FrameworkGuideBinding.BackButtonName,
            FrameworkHomeBinding.UiKey);
        var guide = flow.OpenGuideAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(FairyGuiTemplateUiFormNavigationStatus.BindingFailed, guide.Status);
        TestAssert.Equal("gf.ui.fairygui.uiform.navigation_target_missing", guide.ErrorCode);
        AssertDiagnostic(diagnostics, "gf.ui.fairygui.uiform.navigation_target_missing", FrameworkGuideBinding.UiKey);
        TestAssert.True(
            ui.CloseByKeyCalls.Any(call => call.UiKey == FrameworkGuideBinding.UiKey && call.Reason == "guide-binding-failed"),
            "Guide binding failure should close the half-open Guide UIForm.");
        TestAssert.True(
            !ui.OpenHandles.Any(handle => handle.UiKey == FrameworkGuideBinding.UiKey),
            "Guide binding failure should not leave Guide open.");
        TestAssert.True(
            ui.OpenHandles.Any(handle => handle.UiKey == FrameworkHomeBinding.UiKey),
            "Guide binding failure should restore Home so the fallback route remains usable.");

        var fallback = new FallbackUiService();
        var fallbackResult = fallback
            .OpenAsync("ui.default.loading", new UiOpenOptions(UiLayer.Loading), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal(UiOpenStatus.AdapterUnavailable, fallbackResult.Status);
    }

    public static void ProductionBindingHostBridgesGodotFairyGuiRuntimeHost()
    {
        TestAssert.True(
            typeof(IFairyGuiTemplateUiFormBindingHost).IsAssignableFrom(typeof(GodotFairyGuiRuntimeHost)),
            "GodotFairyGuiRuntimeHost should be the production FairyGUI UIForm binding host.");

        var root = TestRepository.FindRepositoryRoot();
        var hostSource = File.ReadAllText(Path.Combine(
            root,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "GodotFairyGuiRuntimeHost.cs"));
        RequireContains(hostSource, "IFairyGuiTemplateUiFormBindingHost", "Production host should implement the generated UIForm binding boundary.");
        RequireContains(hostSource, "BindLoadingAsync", "Production host should bind Loading generated members.");
        RequireContains(hostSource, "BindHomeTextAsync", "Production host should bind Home localized text.");
        RequireContains(hostSource, "BindHomeNavigationAsync", "Production host should bind Home navigation.");
        RequireContains(hostSource, "BindHomeLanguageSwitchAsync", "Production host should bind Home locale switching.");
        RequireContains(hostSource, "BindGuideContentAsync", "Production host should bind Guide generated content members.");
        RequireContains(hostSource, "BindGuideBackNavigationAsync", "Production host should bind Guide back navigation.");
        TestAssert.True(
            !hostSource.Contains("FrameworkGuideBinding", StringComparison.Ordinal),
            "Production binding host should use generated binding requests instead of hard-coding Guide symbols.");
        TestAssert.True(
            !hostSource.Contains("GetChild(\"titleText\"", StringComparison.Ordinal) &&
            !hostSource.Contains("FrameworkGuideBinding.TitleText", StringComparison.Ordinal),
            "Production binding host should preserve Guide titleText by not targeting the raw Guide root member.");
    }

    public static void TemplateFlowPayloadsStayPlainAndCoreFree()
    {
        foreach (var type in PlainTemplateFlowPayloadTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                AssertNoForbiddenRuntimeType(type, memberType);
            }
        }

        var root = TestRepository.FindRepositoryRoot();
        var coreRuntime = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");
        var coreText = string.Join(
            "\n",
            Directory.GetFiles(coreRuntime, "*.cs", SearchOption.TopDirectoryOnly)
                .Select(File.ReadAllText));
        var flowSource = File.ReadAllText(Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", "FairyGuiTemplateUiFormFlow.cs"));

        TestAssert.True(!coreText.Contains("FairyGui", StringComparison.OrdinalIgnoreCase), "Core runtime source must remain FairyGUI-free.");
        TestAssert.True(!coreText.Contains("UIForm", StringComparison.Ordinal), "Core runtime source must remain UIForm-free.");
        TestAssert.True(!coreText.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal), "Core runtime source must not depend on Project Default.");
        foreach (var token in new[] { "using Godot", "using FairyGUI", "global::FairyGUI", "FairyGUI.", "PackedScene", "ResourceLoader", "SceneTree", "Variant" })
        {
            TestAssert.True(!flowSource.Contains(token, StringComparison.Ordinal), "Template UIForm flow should not expose concrete runtime token: " + token);
        }

        TestAssert.True(
            !flowSource.Contains("GetChild(\"titleText\"", StringComparison.Ordinal) &&
            !flowSource.Contains("FrameworkGuideBinding.TitleText", StringComparison.Ordinal),
            "Story 004 binding should preserve Guide titleText by not targeting the raw Guide root member.");
        TestAssert.True(flowSource.Contains("FrameworkHomeBinding.LearnButtonName", StringComparison.Ordinal), "Home navigation should bind the generated learnButton symbol.");
        TestAssert.True(flowSource.Contains("FrameworkHomeBinding.LanguageButtonName", StringComparison.Ordinal), "Home localization should bind the generated language switch button symbol.");
        TestAssert.True(flowSource.Contains("FrameworkGuideBinding.BackButtonName", StringComparison.Ordinal), "Guide navigation should bind the generated backBtn symbol.");
    }

    public static void EvidenceDocumentsTemplateFlowCoverage()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `FAIRYGUI_UIFORM_STORY_004_TEMPLATE_FLOW_READY`", "Evidence should record Story 004 result.");
        RequireContains(evidence, "| Loading | `ui.fairygui.loading` | `progressBar`, `percentText` |", "Evidence should document Loading binding targets.");
        RequireContains(evidence, "| Home | `ui.fairygui.start` | `learnButton -> ui.fairygui.game` |", "Evidence should document Home navigation.");
        RequireContains(evidence, "| Guide | `ui.fairygui.game` | `backBtn -> ui.fairygui.start` |", "Evidence should document Guide back navigation.");
        RequireContains(evidence, "Guide `titleText` is preserved", "Evidence should record titleText preservation.");
        RequireContains(evidence, "Missing member/navigation diagnostics", "Evidence should document diagnostic coverage.");
        RequireContains(evidence, "Guide binding failure rollback: `PASS`", "Evidence should document Guide failure rollback.");
        RequireContains(evidence, "Production binding host bridge: `PASS`", "Evidence should document the concrete Godot/FairyGUI binding host.");
        RequireContains(evidence, "Core leakage check: `PASS`.", "Evidence should preserve Core boundary.");
        RequireContains(evidence, "Story 005", "Evidence should leave Default Flow production switch to Story 005.");
        RequireContains(story, EvidenceRelativePath, "Story should cite Story 004 evidence.");
        RequireContains(epic, "004 | [Loading Home Guide UIForm Bindings And Navigation]", "Epic should list Story 004.");
    }

    private static FairyGuiTemplateUiFormFlow CreateFlow(
        RecordingTemplateBindingHost host,
        out RecordingUiService ui,
        out DiagnosticsService diagnostics,
        DefaultTemplateLocalizationCatalog? localizationCatalog = null)
    {
        ui = new RecordingUiService();
        diagnostics = new DiagnosticsService();
        return new FairyGuiTemplateUiFormFlow(
            ui,
            host,
            diagnostics,
            localizationCatalog: localizationCatalog);
    }

    private static ConfigService CreateLoadedConfigService()
    {
        var config = new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot())));
        var load = config.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(load.Succeeded, "Generated config should load localization tables for UIForm localization tests.");
        return config;
    }

    private static void AssertDescriptor(
        FairyGuiUiFormDescriptor descriptor,
        string uiKey,
        UiLayer layer,
        string packageName,
        string componentName,
        string bindingType)
    {
        TestAssert.Equal(uiKey, descriptor.UiKey);
        TestAssert.Equal(layer, descriptor.Layer);
        TestAssert.Equal(uiKey, descriptor.PackageResourceKey);
        TestAssert.Equal(packageName, descriptor.PackageName);
        TestAssert.Equal(componentName, descriptor.ComponentName);
        TestAssert.Equal(bindingType, descriptor.GeneratedBindingTypeName);
    }

    private static void AssertGuideContentRequest(FairyGuiTemplateGuideContentBindingRequest request)
    {
        TestAssert.Equal(FrameworkGuideBinding.LeftNavigationName, request.LeftNavigationMemberName);
        TestAssert.Equal(FrameworkGuideBinding.BackButtonName, request.BackButtonMemberName);
        TestAssert.True(!string.IsNullOrWhiteSpace(request.BackButtonText), "Guide back button text should be localized instead of leaving the package placeholder.");
        TestAssert.Equal(FrameworkGuideBinding.MainContentName, request.MainContentMemberName);
        TestAssert.Equal(FrameworkGuideBinding.RightInfoName, request.RightInfoMemberName);
        TestAssert.Equal(FrameworkGuideBinding.MainContentTitleName, request.MainContentTitleMemberName);
        TestAssert.Equal(FrameworkGuideBinding.MainContentBodyName, request.MainContentBodyMemberName);
        TestAssert.Equal(FrameworkGuideBinding.RightInfoTitleName, request.RightInfoTitleMemberName);
        TestAssert.Equal(FrameworkGuideBinding.RightInfoBodyName, request.RightInfoBodyMemberName);
        TestAssert.Equal(5, request.Sections.Count);
        TestAssert.Equal(FrameworkGuideBinding.NavigationButton1Name, request.Sections[0].NavigationButtonMemberName);
        TestAssert.True(request.Sections[0].MainContentBody.Contains("GameFrameworkRoot", StringComparison.Ordinal), "Guide content should teach the Godot framework runtime path.");
        TestAssert.True(request.Sections[3].MainContentBody.Contains("IUiService", StringComparison.Ordinal), "Guide UIForm section should explain the Core UI lifecycle boundary.");
    }

    private static FrameworkDiagnosticRecord AssertDiagnostic(DiagnosticsService diagnostics, string code, string uiKey)
    {
        var record = diagnostics.Recent().Last(item => item.Code == code && item.Context.Values.Contains(uiKey));
        TestAssert.Equal("GF-UI", record.SystemId);
        TestAssert.True(!record.BlocksBoot, "Template binding diagnostics must not block Core boot.");
        TestAssert.True(record.RelatedAdrIds.Contains("ADR-0009"), "Template binding diagnostics should link UI adapter ADR.");
        TestAssert.True(record.RelatedAdrIds.Contains("ADR-0016"), "Template binding diagnostics should link diagnostics ADR.");
        TestAssert.True(record.RelatedTraceabilityIds.Contains("TR-systems-index-013"), "Template binding diagnostics should link UI contract traceability.");
        TestAssert.True(record.Actions.Count > 0, "Template binding diagnostics should include remediation.");
        return record;
    }

    private static IReadOnlyList<Type> PlainTemplateFlowPayloadTypes()
    {
        return
        [
            typeof(FairyGuiTemplateUiFormFlow),
            typeof(IFairyGuiTemplateUiFormBindingHost),
            typeof(FairyGuiTemplateUiFormBindingResult),
            typeof(FairyGuiTemplateUiFormNavigationResult),
            typeof(FairyGuiTemplateLoadingStatus),
            typeof(FairyGuiTemplateLoadingBindingRequest),
            typeof(FairyGuiTemplateHomeTextBindingRequest),
            typeof(FairyGuiTemplateLanguageSwitchBindingRequest),
            typeof(FairyGuiTemplateNavigationBindingRequest),
            typeof(FairyGuiTemplateGuideSection),
            typeof(FairyGuiTemplateGuideContentBindingRequest)
        ];
    }

    private static IEnumerable<Type> PublicMemberTypes(Type payloadType)
    {
        foreach (var property in payloadType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in payloadType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static void AssertNoForbiddenRuntimeType(Type owner, Type type)
    {
        foreach (var candidate in FlattenType(type))
        {
            var effectiveType = Nullable.GetUnderlyingType(candidate) ?? candidate;
            TestAssert.True(
                !typeof(Godot.GodotObject).IsAssignableFrom(effectiveType),
                $"{owner.Name} exposes Godot object type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("Godot.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes Godot namespace type {effectiveType.FullName}.");
            TestAssert.True(
                !(effectiveType.FullName?.StartsWith("FairyGUI.", StringComparison.Ordinal) ?? false),
                $"{owner.Name} exposes FairyGUI namespace type {effectiveType.FullName}.");
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var effectiveType = Nullable.GetUnderlyingType(type) ?? type;
        yield return effectiveType;

        if (effectiveType.HasElementType && effectiveType.GetElementType() is { } elementType)
        {
            foreach (var nested in FlattenType(elementType))
            {
                yield return nested;
            }
        }

        if (effectiveType.IsGenericType)
        {
            foreach (var argument in effectiveType.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message);
    }

    internal sealed class RecordingTemplateBindingHost : IFairyGuiTemplateUiFormBindingHost
    {
        public FairyGuiTemplateUiFormBindingResult LoadingResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeTextResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult HomeLanguageSwitchResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideContentResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public FairyGuiTemplateUiFormBindingResult GuideBackNavigationResult { get; set; } = FairyGuiTemplateUiFormBindingResult.Bound();

        public List<FairyGuiTemplateLoadingBindingRequest> LoadingRequests { get; } = [];

        public List<FairyGuiTemplateHomeTextBindingRequest> HomeTextRequests { get; } = [];

        public List<int> HomeTextThreadIds { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> HomeNavigationRequests { get; } = [];

        public List<FairyGuiTemplateLanguageSwitchBindingRequest> HomeLanguageSwitchRequests { get; } = [];

        public List<FairyGuiTemplateGuideContentBindingRequest> GuideContentRequests { get; } = [];

        public List<FairyGuiTemplateNavigationBindingRequest> GuideBackNavigationRequests { get; } = [];

        public Task<FairyGuiTemplateUiFormBindingResult> BindLoadingAsync(
            FairyGuiTemplateLoadingBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadingRequests.Add(request);
            return Task.FromResult(LoadingResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeTextAsync(
            FairyGuiTemplateHomeTextBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeTextRequests.Add(request);
            HomeTextThreadIds.Add(Environment.CurrentManagedThreadId);
            return Task.FromResult(HomeTextResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeNavigationRequests.Add(request);
            return Task.FromResult(HomeNavigationResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindHomeLanguageSwitchAsync(
            FairyGuiTemplateLanguageSwitchBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            HomeLanguageSwitchRequests.Add(request);
            return Task.FromResult(HomeLanguageSwitchResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideContentAsync(
            FairyGuiTemplateGuideContentBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideContentRequests.Add(request);
            return Task.FromResult(GuideContentResult);
        }

        public Task<FairyGuiTemplateUiFormBindingResult> BindGuideBackNavigationAsync(
            FairyGuiTemplateNavigationBindingRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GuideBackNavigationRequests.Add(request);
            return Task.FromResult(GuideBackNavigationResult);
        }
    }

    internal sealed class RecordingUiService : IUiService
    {
        private readonly Dictionary<string, UiHandle> _openHandles = new(StringComparer.Ordinal);
        private int _nextInstanceId = 1;

        public string ServiceName => "test.ui.template_uiform";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public IReadOnlyList<UiHandle> OpenHandles => Array.AsReadOnly(_openHandles.Values.ToArray());

        public List<OpenCall> OpenCalls { get; } = [];

        public List<CloseByKeyCall> CloseByKeyCalls { get; } = [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = context;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openHandles.Clear();
            return Task.CompletedTask;
        }

        public Task<UiOpenResult> OpenAsync(
            string uiKey,
            UiOpenOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = options?.Layer ?? UiLayer.Screen;
            if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
            {
                return Task.FromResult(UiOpenResult.InvalidKey(uiKey, layer, TimeSpan.Zero));
            }

            OpenCalls.Add(new OpenCall(normalizedKey, layer));
            if (_openHandles.TryGetValue(normalizedKey, out var existing) && options?.AllowDuplicate != true)
            {
                return Task.FromResult(UiOpenResult.AlreadyOpen(existing, TimeSpan.Zero));
            }

            var handle = new UiHandle(NextGuid(), normalizedKey, layer);
            _openHandles[normalizedKey] = handle;
            return Task.FromResult(UiOpenResult.Opened(handle, TimeSpan.Zero));
        }

        public Task<UiCloseResult> CloseAsync(
            UiHandle handle,
            UiCloseOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = options;
            if (!_openHandles.TryGetValue(handle.UiKey, out var existing) || existing.InstanceId != handle.InstanceId)
            {
                return Task.FromResult(UiCloseResult.UnknownHandle(handle, TimeSpan.Zero));
            }

            _openHandles.Remove(handle.UiKey);
            return Task.FromResult(UiCloseResult.Closed(handle, TimeSpan.Zero));
        }

        public Task<UiCloseResult> CloseByKeyAsync(
            string uiKey,
            UiCloseOptions? options,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!UiKey.TryNormalize(uiKey, out var normalizedKey))
            {
                return Task.FromResult(UiCloseResult.InvalidKey(uiKey, TimeSpan.Zero));
            }

            CloseByKeyCalls.Add(new CloseByKeyCall(normalizedKey, options?.Reason ?? string.Empty));
            if (!_openHandles.Remove(normalizedKey, out var handle))
            {
                return Task.FromResult(UiCloseResult.NotOpen(normalizedKey, TimeSpan.Zero));
            }

            return Task.FromResult(UiCloseResult.Closed(handle, TimeSpan.Zero));
        }

        public bool IsOpen(string uiKey)
        {
            return UiKey.TryNormalize(uiKey, out var normalizedKey) && _openHandles.ContainsKey(normalizedKey);
        }

        private Guid NextGuid()
        {
            var suffix = _nextInstanceId.ToString("x12", System.Globalization.CultureInfo.InvariantCulture);
            _nextInstanceId++;
            return Guid.Parse("dddddddd-dddd-dddd-dddd-" + suffix);
        }
    }

    internal sealed record OpenCall(string UiKey, UiLayer Layer);

    internal sealed record CloseByKeyCall(string UiKey, string Reason);
}
