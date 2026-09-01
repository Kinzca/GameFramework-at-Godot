using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class DefaultFlowEndToEndSmokeTests
{
    private const string SmokeReason = "sprint-3-default-flow-smoke";

    public static void DefaultFlowSmokeWalksBootConfigSceneAndEnterMainInOrder()
    {
        FrameworkExtensionRegistrationResult? registration = null;
        var root = CreateDefaultFlowRoot(CreateGeneratedConfigService(), result => registration = result);

        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var observedPhases = new List<string>();

        observedPhases.Add("Boot");
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(registration is not null && registration.Succeeded, registration?.Message ?? "Default flow registration did not run.");
        AssertSequence(
            registration!.RelatedIds,
            DefaultFlowProcedureIds.Bootstrap,
            DefaultFlowProcedureIds.ConfigSettings,
            DefaultFlowProcedureIds.Loading,
            DefaultFlowProcedureIds.EnterMain);
        TestAssert.Equal(DefaultFlowProcedureIds.Bootstrap, procedure.CurrentProcedureId);
        AssertStatusPhase(DefaultLoadingStatusPresenter.PresentProcedure(procedure.CurrentProcedureId), DefaultLoadingStatusPhase.Booting);

        var configResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        observedPhases.Add("Config");
        AssertTransition(configResult, DefaultFlowProcedureIds.Bootstrap, DefaultFlowProcedureIds.ConfigSettings);
        var state = root.GetService<IDefaultStartupSettingsState>();
        TestAssert.True(state.HasSettings, "Config phase should record generated startup settings before scene request phases.");
        TestAssert.True(state.Current is not null, "Default startup settings should remain available after ConfigSettings completes.");
        var startup = state.Current!;
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, startup.MainSceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingSceneKey, startup.LoadingSceneKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultLoadingUiKey, startup.LoadingUiKey);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultStartupProcedureId, startup.StartupProcedureId);
        TestAssert.True(startup.UseLoadingScene, "Generated startup config should request the Loading phase in the default flow.");
        TestAssert.True(ProjectDefaultRuntimeCatalog.CreateSceneCatalog().TryGet(startup.MainSceneKey, out _), "Default startup main scene key should resolve in the Project Default catalog.");
        AssertStatusPhase(DefaultLoadingStatusPresenter.PresentProcedure(procedure.CurrentProcedureId), DefaultLoadingStatusPhase.ConfigSettings);

        var loadingResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.Loading, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        observedPhases.Add("Scene");
        AssertTransition(loadingResult, DefaultFlowProcedureIds.ConfigSettings, DefaultFlowProcedureIds.Loading);
        var loadingStatus = DefaultLoadingStatusPresenter.PresentProcedure(procedure.CurrentProcedureId);
        AssertStatusPhase(loadingStatus, DefaultLoadingStatusPhase.SceneLoading);
        TestAssert.True(loadingStatus.DetailLines.Any(line => line.Contains("scene", StringComparison.OrdinalIgnoreCase)), "Loading status should expose scene-loading context.");

        var sceneResult = ProcedureSceneRequestBoundary
            .RequestSceneAsync(root.Context, startup.MainSceneKey, DefaultFlowProcedureIds.Loading, SmokeReason, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.True(sceneResult.Succeeded, sceneResult.Message);
        TestAssert.Equal(SceneRequestStatus.Resolved, sceneResult.Status);
        TestAssert.Equal(startup.MainSceneKey, sceneResult.SceneKey);
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, sceneResult.RequesterProcedureId);
        TestAssert.True(!sceneResult.TransitionClaimed, "Pure C# smoke resolves the scene key but must not claim a real Godot scene transition.");

        var enterMainResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.EnterMain, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        observedPhases.Add("EnterMain");
        AssertTransition(enterMainResult, DefaultFlowProcedureIds.Loading, DefaultFlowProcedureIds.EnterMain);
        AssertStatusPhase(DefaultLoadingStatusPresenter.PresentProcedure(procedure.CurrentProcedureId), DefaultLoadingStatusPhase.EnteringMain);
        AssertSequence(observedPhases, "Boot", "Config", "Scene", "EnterMain");
        TestAssert.True(
            !diagnostics.Recent().Any(record => record.BlocksBoot),
            "Default flow smoke should not introduce blocking Core diagnostics.");
        TestAssert.True(
            !diagnostics.Recent().Any(record => record.Code == "gf.procedure.default_start_absent"),
            "Registered Project Default flow should avoid the Core-only missing-default diagnostic.");
    }

    public static void DefaultFlowSmokeKeepsCoreOnlyBootValidAfterProjectDefaultPath()
    {
        var defaultRoot = CreateDefaultFlowRoot(CreateGeneratedConfigService(), _ => { });
        defaultRoot.BootAsync().GetAwaiter().GetResult();

        var coreOnlyRoot = new FrameworkRootRuntime();
        coreOnlyRoot.BootAsync().GetAwaiter().GetResult();

        var procedure = coreOnlyRoot.GetService<IProcedureService>();
        var diagnostics = coreOnlyRoot.GetService<IDiagnosticsService>();

        TestAssert.Equal(FrameworkBootState.Booted, coreOnlyRoot.BootState);
        TestAssert.Equal(FrameworkProcedureIds.Idle, procedure.CurrentProcedureId);
        TestAssert.True(
            !procedure.Procedures.Any(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
            "Core-only boot should not retain Project Default Procedure descriptors.");

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.procedure.default_start_absent");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Missing default flow must remain a non-blocking Core-only diagnostic.");
    }

    public static void FailedDefaultFlowSmokeReportsDiagnosticsWithoutClaimingRuntimeCompletion()
    {
        var root = CreateDefaultFlowRoot(CreateGeneratedConfigService(), _ => { });

        root.BootAsync().GetAwaiter().GetResult();

        var procedure = root.GetService<IProcedureService>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        var configResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.ConfigSettings, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        AssertTransition(configResult, DefaultFlowProcedureIds.Bootstrap, DefaultFlowProcedureIds.ConfigSettings);
        var state = root.GetService<IDefaultStartupSettingsState>();
        var startup = new DefaultStartupSettings(
            "scene.default.missing",
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            DefaultStartupSettingsKeys.DefaultLoadingUiKey,
            DefaultStartupSettingsKeys.DefaultLocaleKey,
            DefaultStartupSettingsKeys.DefaultAdapterProfile,
            DefaultStartupSettingsKeys.DefaultStartupProcedureId,
            useLoadingScene: true);
        TestAssert.Equal("scene.default.missing", startup.MainSceneKey);

        var loadingResult = procedure
            .ChangeToAsync(DefaultFlowProcedureIds.Loading, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        AssertTransition(loadingResult, DefaultFlowProcedureIds.ConfigSettings, DefaultFlowProcedureIds.Loading);

        var sceneResult = ProcedureSceneRequestBoundary
            .RequestSceneAsync(root.Context, startup.MainSceneKey, DefaultFlowProcedureIds.Loading, SmokeReason, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!sceneResult.Succeeded, "Unknown scene key should fail the smoke path before enter-main.");
        TestAssert.Equal(SceneRequestStatus.Rejected, sceneResult.Status);
        TestAssert.Equal("gf.resource.key.unknown", sceneResult.ErrorCode);
        TestAssert.True(!sceneResult.TransitionClaimed, "Failed scene requests must not claim runtime completion.");
        TestAssert.Equal(DefaultFlowProcedureIds.Loading, procedure.CurrentProcedureId);
        TestAssert.True(state.HasSettings, "Config phase should record valid generated startup settings before this test injects a missing scene request.");

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.resource.key.unknown");
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(diagnostic.Actions.Count > 0, "Smoke failure diagnostic should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), "Scene failure should link ADR-0007.");
        TestAssert.True(diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-008"), "Scene failure should link scene-flow traceability.");

        var errorStatus = DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.Error, diagnostic);
        TestAssert.Equal(DefaultLoadingStatusPhase.Error, errorStatus.Phase);
        TestAssert.Equal("gf.resource.key.unknown", errorStatus.DiagnosticCode);
        TestAssert.True(
            errorStatus.DetailLines.Concat(errorStatus.ActionLines).Any(line => line.Contains("gf.resource.key.unknown", StringComparison.Ordinal)),
            "Failure loading status should expose the actionable diagnostic code.");
    }

    public static void SprintEvidenceSeparatesCoverageAndLinksSmokeArtifacts()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-3-default-flow-smoke.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 3 default flow smoke evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "Boot -> Config -> Scene -> EnterMain");
        RequireEvidence(evidence, "DefaultFlowEndToEndSmokeTests.cs");
        RequireEvidence(evidence, "DefaultFlowProcedureGraphTests");
        RequireEvidence(evidence, "DefaultStartupSettingsPhaseTests");
        RequireEvidence(evidence, "GodotSceneTransitionAdapterTests");
        RequireEvidence(evidence, "DefaultLoadingStatusUiTests");
        RequireEvidence(evidence, "| C# runner | PASS |");
        RequireEvidence(evidence, "| Godot editor | NOT RUN |");
        RequireEvidence(evidence, "| Godot headless | NOT RUN |");
        RequireEvidence(evidence, "| GdUnit | NOT RUN |");
        RequireEvidence(evidence, "| Actual scene transition | NOT RUN |");
        RequireEvidence(evidence, "| Export | NOT RUN |");
        RequireEvidence(evidence, "| Manual walkthrough | NOT RUN |");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "git diff --check");
        RequireEvidence(evidence, "NOT RUN");
    }

    private static FrameworkRootRuntime CreateDefaultFlowRoot(
        IConfigService configService,
        Action<FrameworkExtensionRegistrationResult> captureRegistration)
    {
        var context = new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics());
        DefaultFlowProcedureRegistrar.EnsureStartupStateService(context.Services);

        return new FrameworkRootRuntime(
            context,
            settingsService: null,
            configureStartupProcedures: procedureService =>
            {
                var result = DefaultFlowProcedureRegistrar.RegisterDefaultFlow(procedureService);
                captureRegistration(result);
                return result;
            },
            configService: configService,
            resourceService: new ResourceService(ProjectDefaultRuntimeCatalog.CreateResourceCatalog()),
            sceneKeyResolver: new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog()));
    }

    private static ConfigService CreateGeneratedConfigService()
    {
        return new ConfigService(new GeneratedConfigTablesLoader(ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot())));
    }

    private static void AssertTransition(
        ProcedureTransitionResult result,
        string fromProcedureId,
        string toProcedureId)
    {
        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(fromProcedureId, result.FromProcedureId);
        TestAssert.Equal(toProcedureId, result.ToProcedureId);
    }

    private static void AssertStatusPhase(
        DefaultLoadingStatusModel status,
        DefaultLoadingStatusPhase expectedPhase)
    {
        TestAssert.Equal(expectedPhase, status.Phase);
        TestAssert.True(status.TitleKey.StartsWith("ui.default.loading.", StringComparison.Ordinal), "Status title key should remain localizable.");
        TestAssert.True(status.MessageKey.StartsWith("ui.default.loading.", StringComparison.Ordinal), "Status message key should remain localizable.");
        TestAssert.True(status.DetailLines.Count > 0, "Status model should expose placeholder detail lines.");
    }

    private static void AssertSequence(IReadOnlyList<string> actual, params string[] expected)
    {
        TestAssert.Equal(expected.Length, actual.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            TestAssert.Equal(expected[index], actual[index]);
        }
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should include: {expected}");
    }
}
