using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class CoreSceneProcedureIntegrationTests
{
    private static readonly string[] ForbiddenPayloadTokens =
    [
        "ResourceLoader",
        "PackedScene",
        "SceneTree",
        "GodotObject",
        "FairyGUI",
        "SoundManager",
        "PlatformSdk",
        "ProjectDefault"
    ];

    public static void ProcedureRequestsKnownSceneKeyThroughSceneServiceBoundary()
    {
        var harness = CreateProcedureHarness("test.loading", "scene.default.loading");

        harness.ProcedureService.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        var result = harness.Procedure.LastSceneResult;
        TestAssert.True(result is not null, "Procedure should record the scene request result from EnterAsync.");
        TestAssert.True(result!.Succeeded, "Known scene key should be accepted by the Procedure-facing boundary.");
        TestAssert.Equal(SceneRequestStatus.Resolved, result.Status);
        TestAssert.Equal("scene.default.loading", result.SceneKey);
        TestAssert.Equal("test.loading", result.RequesterProcedureId);
        TestAssert.True(result.ErrorCode is null, "Successful request should not carry an error code.");
        TestAssert.True(!result.TransitionClaimed, "Scene request smoke must not claim a real Godot scene transition.");
        TestAssert.Equal("test.loading", harness.ProcedureService.CurrentProcedureId);
        AssertNoRawScenePathPayload(result);
    }

    public static void RootRegistersSceneBoundaryAsNonRequiredCoreServices()
    {
        var root = BootRoot();
        var resolver = root.GetService<ISceneKeyResolver>();
        var sceneService = root.GetService<ISceneService>();
        var resolverDescriptor = RequiredDescriptor(root.Context.Services, typeof(ISceneKeyResolver));
        var serviceDescriptor = RequiredDescriptor(root.Context.Services, typeof(ISceneService));

        TestAssert.True(resolver is SceneKeyResolver, "Root should register the default local scene-key resolver.");
        TestAssert.True(sceneService is SceneService, "Root should register the pure C# scene service boundary.");
        TestAssert.Equal(FrameworkPackageCategory.Core, resolverDescriptor.Category);
        TestAssert.Equal(FrameworkPackageCategory.Core, serviceDescriptor.Category);
        TestAssert.True(!resolverDescriptor.RequiredForCoreBoot, "Scene key resolver should not become a Core boot requirement in this slice.");
        TestAssert.True(!serviceDescriptor.RequiredForCoreBoot, "Scene service should not become a Core boot requirement in this slice.");
        TestAssert.Equal(ServiceLifecycleState.Ready, resolverDescriptor.State);
        TestAssert.Equal(ServiceLifecycleState.Ready, serviceDescriptor.State);

        foreach (var descriptor in root.Context.Services.Descriptors.Where(descriptor => descriptor.RequiredForCoreBoot))
        {
            TestAssert.True(
                descriptor.ServiceType != typeof(ISceneService) &&
                descriptor.ServiceType != typeof(ISceneKeyResolver),
                "Scene boundary services should remain non-required for Core-only boot.");
        }
    }

    public static void PreRegisteredResourceServiceIsUsedBySceneService()
    {
        var diagnostics = new DiagnosticsService();
        var registry = new ServiceRegistry();
        var customResourceService = new ResourceService(
            new ResourceCatalog(
            [
                ResourceCatalogEntry.Scene(
                    "scene.custom.injected",
                    "res://scenes/custom/Injected.tscn",
                    diagnosticName: "custom-injected",
                    displayName: "Custom Injected")
            ]));
        registry.Register(
            customResourceService,
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: true));
        var context = new FrameworkContext(registry, diagnostics);
        var root = new FrameworkRootRuntime(context, resourceService: customResourceService);

        root.BootAsync().GetAwaiter().GetResult();

        var resolvedResourceService = root.GetService<IResourceService>();
        var sceneService = root.GetService<ISceneService>();
        var customResult = sceneService.RequestSceneAsync(
                new SceneRequest("scene.custom.injected", FrameworkProcedureIds.Idle, "pre-registered-resource-smoke"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var defaultCatalogResult = sceneService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", FrameworkProcedureIds.Idle, "pre-registered-resource-smoke"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(ReferenceEquals(customResourceService, resolvedResourceService), "Root should preserve the pre-registered resource service.");
        TestAssert.True(customResult.Succeeded, "SceneService should resolve through the pre-registered resource service.");
        TestAssert.Equal(SceneRequestStatus.Resolved, customResult.Status);
        TestAssert.Equal("scene.custom.injected", customResult.SceneKey);
        TestAssert.True(!defaultCatalogResult.Succeeded, "SceneService must not bypass the pre-registered resource service with the default catalog.");
        TestAssert.Equal("gf.resource.key.unknown", defaultCatalogResult.ErrorCode);
    }

    public static void InvalidSceneRequestPreservesProcedureStateAndEmitsDiagnostics()
    {
        var root = BootRoot();
        var procedure = root.GetService<IProcedureService>();
        var beforeProcedureId = procedure.CurrentProcedureId;

        var result = ProcedureSceneRequestBoundary.RequestSceneAsync(
                root.Context,
                "scene.default.missing",
                beforeProcedureId,
                "invalid-request-smoke",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!result.Succeeded, "Unknown scene key should be rejected.");
        TestAssert.Equal(SceneRequestStatus.Rejected, result.Status);
        TestAssert.Equal("gf.resource.key.unknown", result.ErrorCode);
        TestAssert.Equal(beforeProcedureId, procedure.CurrentProcedureId);
        TestAssert.Equal(ProcedureServiceState.Ready, procedure.State);
        TestAssert.True(!result.TransitionClaimed, "Rejected request must not claim a scene transition.");

        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == "gf.resource.key.unknown");

        AssertSceneDiagnostic(diagnostic, "gf.resource.key.unknown");
        TestAssert.Equal("scene.default.missing", diagnostic.Context["scene_key"]);
        TestAssert.Equal(beforeProcedureId, diagnostic.Context["requester_procedure_id"]);
    }

    public static void MissingSceneServiceAndResolverReportPlainDiagnostics()
    {
        var missingServiceDiagnostics = new DiagnosticsService();
        var missingServiceContext = new FrameworkContext(new ServiceRegistry(), missingServiceDiagnostics);

        var missingService = ProcedureSceneRequestBoundary.RequestSceneAsync(
                missingServiceContext,
                "scene.default.loading",
                "project.loading",
                "missing-service-smoke",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!missingService.Succeeded, "Missing ISceneService should fail as a boundary result.");
        TestAssert.Equal(SceneRequestStatus.SceneServiceUnavailable, missingService.Status);
        AssertSceneDiagnostic(
            missingServiceDiagnostics.Recent().Single(record => record.Code == "gf.scene.service.missing"),
            "gf.scene.service.missing");

        var missingResolverDiagnostics = new DiagnosticsService();
        var missingResolverRegistry = new ServiceRegistry();
        var missingResolverService = new SceneService();
        missingResolverRegistry.Register<ISceneService>(missingResolverService);
        var missingResolverContext = new FrameworkContext(missingResolverRegistry, missingResolverDiagnostics);
        missingResolverRegistry.InitializeAsync(missingResolverContext, CancellationToken.None).GetAwaiter().GetResult();

        var missingResolver = missingResolverService.RequestSceneAsync(
                new SceneRequest("scene.default.loading", "project.loading", "missing-resolver-smoke"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!missingResolver.Succeeded, "Missing resolver should fail as a boundary result.");
        TestAssert.Equal(SceneRequestStatus.SceneResolverUnavailable, missingResolver.Status);
        AssertSceneDiagnostic(
            missingResolverDiagnostics.Recent().Single(record => record.Code == "gf.scene.resolver.missing"),
            "gf.scene.resolver.missing");
    }

    public static void SceneRequestPayloadsStayPlainAndDoNotExposeRawPaths()
    {
        RequireProperty(typeof(SceneRequest), nameof(SceneRequest.SceneKey), typeof(string));
        RequireProperty(typeof(SceneRequest), nameof(SceneRequest.RequesterProcedureId), typeof(string));
        RequireProperty(typeof(SceneRequest), nameof(SceneRequest.Reason), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Succeeded), typeof(bool));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.SceneKey), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Status), typeof(SceneRequestStatus));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.ErrorCode), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.Message), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.RequesterProcedureId), typeof(string));
        RequireProperty(typeof(SceneRequestResult), nameof(SceneRequestResult.TransitionClaimed), typeof(bool));
        TestAssert.True(typeof(SceneRequestResult).GetProperty("Path") is null, "Procedure scene result must not expose catalog res:// paths.");
        TestAssert.True(typeof(SceneRequestResult).GetProperty("PackedScene") is null, "Procedure scene result must not expose PackedScene.");

        foreach (var type in SceneProcedurePublicTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(
                    !IsForbiddenPayloadType(memberType),
                    $"{type.Name} should not expose forbidden runtime object type {memberType.FullName}.");
            }
        }

        var root = BootRoot();
        var unsafeResult = ProcedureSceneRequestBoundary.RequestSceneAsync(
                root.Context,
                "https://cdn.example.test/private.tscn",
                FrameworkProcedureIds.Idle,
                "unsafe-payload-smoke",
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(!unsafeResult.Succeeded, "Unsafe URL-like scene key should be rejected.");
        TestAssert.Equal("[redacted]", unsafeResult.SceneKey);
        TestAssert.True(!unsafeResult.Message.Contains("cdn.example.test", StringComparison.Ordinal), "Result message should not expose remote endpoints.");

        var diagnostic = root.GetService<IDiagnosticsService>()
            .Recent()
            .Single(record => record.Code == "gf.resource.key.invalid");
        TestAssert.Equal("[redacted]", diagnostic.Context["scene_key"]);
        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    public static void SprintEvidenceDocumentsSceneProcedureSmoke()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-2-scene-procedure-smoke.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint scene Procedure smoke evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "ProcedureSceneRequestBoundary");
        RequireEvidence(evidence, "ISceneService");
        RequireEvidence(evidence, "ISceneKeyResolver");
        RequireEvidence(evidence, "scene.default.loading");
        RequireEvidence(evidence, "gf.scene.key.unknown");
        RequireEvidence(evidence, "no scene transition");
        RequireEvidence(evidence, "Godot Editor/headless Godot");
        RequireEvidence(evidence, "Residual risks");
    }

    private static ProcedureHarness CreateProcedureHarness(string procedureId, string sceneKey)
    {
        var diagnostics = new DiagnosticsService();
        var eventBus = new EventBus();
        var resolver = new SceneKeyResolver(ProjectDefaultRuntimeCatalog.CreateSceneCatalog());
        var sceneService = new SceneService(resolver);
        var procedureService = new ProcedureService(procedureId);
        var procedure = new SceneRequestProcedure(procedureId, sceneKey);
        var registry = new ServiceRegistry();

        procedureService.RegisterProcedure(
            new ProcedureDescriptor(
                procedure.ProcedureId,
                typeof(SceneRequestProcedure),
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                requiredServices: [typeof(ISceneService)],
                optionalServices: [typeof(IDiagnosticsService)]),
            procedure);

        registry.Register<IDiagnosticsService>(diagnostics);
        registry.Register<IEventBus>(eventBus);
        registry.Register<ISceneKeyResolver>(resolver);
        registry.Register<ISceneService>(sceneService);
        registry.Register<IProcedureService>(procedureService);
        var context = new FrameworkContext(registry, diagnostics);
        registry.InitializeAsync(context, CancellationToken.None).GetAwaiter().GetResult();

        return new ProcedureHarness(context, procedureService, procedure);
    }

    private static FrameworkRootRuntime BootRoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static ServiceDescriptor RequiredDescriptor(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static void AssertNoRawScenePathPayload(SceneRequestResult result)
    {
        TestAssert.True(!result.SceneKey.StartsWith("res://", StringComparison.Ordinal), "Scene request result should expose stable keys, not paths.");
        TestAssert.True(!result.Message.Contains("res://", StringComparison.Ordinal), "Scene request result message should not expose local resource paths.");
    }

    private static void AssertSceneDiagnostic(FrameworkDiagnosticRecord diagnostic, string code)
    {
        TestAssert.Equal(code, diagnostic.Code);
        TestAssert.Equal(FrameworkDiagnosticRecord.InferSystemId(code), diagnostic.SystemId);
        TestAssert.True(!diagnostic.BlocksBoot, $"{code} should not block Core boot.");
        TestAssert.True(diagnostic.Actions.Count > 0, $"{code} should include remediation.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0004"), $"{code} should link ADR-0004.");
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0007"), $"{code} should link ADR-0007.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-007"),
            $"{code} should link the resource wrapper traceability requirement.");
        TestAssert.True(
            diagnostic.RelatedTraceabilityIds.Contains("TR-systems-index-008"),
            $"{code} should link the scene-flow traceability requirement.");

        foreach (var value in diagnostic.Context.Values)
        {
            AssertSanitized(value);
        }
    }

    private static void RequireProperty(Type owner, string name, Type propertyType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} property should exist.");
        TestAssert.Equal(propertyType, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType);
    }

    private static IReadOnlyList<Type> SceneProcedurePublicTypes()
    {
        return
        [
            typeof(ISceneService),
            typeof(SceneRequest),
            typeof(SceneRequestResult),
            typeof(SceneRequestStatus),
            typeof(ProcedureSceneRequestBoundary)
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

    private static bool IsForbiddenPayloadType(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(IsForbiddenPayloadType);
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(type) ||
            ForbiddenPayloadTokens.Any(token => (type.FullName ?? type.Name).Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(
            !value.Contains("res://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("http://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("https://", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("cdn.example", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Node(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Resource(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains("Godot.Object(", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-core", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".ccgs-upstream", StringComparison.OrdinalIgnoreCase) &&
            !value.Contains(".codex", StringComparison.OrdinalIgnoreCase),
            $"Value should remain sanitized plain data, got: {value}");
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(
            evidence.Contains(expected, StringComparison.Ordinal),
            $"Evidence should mention: {expected}");
    }

    private sealed record ProcedureHarness(
        IFrameworkContext Context,
        IProcedureService ProcedureService,
        SceneRequestProcedure Procedure);

    private sealed class StaticSceneKeyResolver : ISceneKeyResolver
    {
        private readonly SceneCatalog _catalog;

        public StaticSceneKeyResolver(params SceneCatalogEntry[] entries)
        {
            _catalog = new SceneCatalog(entries);
        }

        public IReadOnlyList<SceneCatalogEntry> Entries => _catalog.Entries;

        public SceneKeyResolutionResult Resolve(string sceneKey)
        {
            var validation = SceneKeyValidation.ValidateSceneKey(sceneKey);
            if (!validation.Succeeded)
            {
                return SceneKeyResolutionResult.Failure(sceneKey, validation.FirstDiagnostic!);
            }

            return _catalog.TryGet(validation.NormalizedValue!, out var entry)
                ? SceneKeyResolutionResult.Success(entry!)
                : SceneKeyResolutionResult.Unknown(validation.NormalizedValue!);
        }
    }

    private sealed class SceneRequestProcedure : IProcedure
    {
        private readonly string _sceneKey;

        public SceneRequestProcedure(string procedureId, string sceneKey)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(procedureId);
            ProcedureId = procedureId;
            _sceneKey = sceneKey;
        }

        public string ProcedureId { get; }

        public SceneRequestResult? LastSceneResult { get; private set; }

        public Task<bool> CanEnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(true);
        }

        public async Task EnterAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            LastSceneResult = await ProcedureSceneRequestBoundary.RequestSceneAsync(
                    context,
                    _sceneKey,
                    ProcedureId,
                    transition.Reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public Task<bool> CanExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(true);
        }

        public Task ExitAsync(
            IFrameworkContext context,
            ProcedureTransitionContext transition,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task TickAsync(
            IFrameworkContext context,
            TimeSpan deltaTime,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
