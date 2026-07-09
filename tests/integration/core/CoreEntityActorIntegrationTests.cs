using GameFrameworkAtGodot.Core;

internal static class CoreEntityActorIntegrationTests
{
    public static void RootBootRegistersEntityAndActorAsRequiredCoreServices()
    {
        var root = BootRoot();
        var entity = root.GetService<IEntityService>();
        var actor = root.GetService<IActorService>();
        var adapter = root.GetService<IEntityRuntimeAdapter>();
        var entityDescriptor = Descriptor(root.Context.Services, typeof(IEntityService));
        var actorDescriptor = Descriptor(root.Context.Services, typeof(IActorService));
        var adapterDescriptor = Descriptor(root.Context.Services, typeof(IEntityRuntimeAdapter));
        var diagnostics = root.GetService<IDiagnosticsService>();
        var entityHealth = HealthResult(diagnostics, "gf.entity.health");
        var actorHealth = HealthResult(diagnostics, "gf.actor.health");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(entity is EntityService, "Root should register the Core EntityService implementation.");
        TestAssert.True(actor is ActorService, "Root should register the Core ActorService implementation.");
        TestAssert.True(adapter is InMemoryEntityRuntimeAdapter, "Root should expose a replaceable in-memory entity adapter.");
        TestAssert.True(entityDescriptor.RequiredForCoreBoot, "IEntityService should be required for Core boot.");
        TestAssert.True(actorDescriptor.RequiredForCoreBoot, "IActorService should be required for Core boot.");
        TestAssert.True(adapterDescriptor.ReplaceableAdapterSlot, "IEntityRuntimeAdapter should be replaceable by a Godot-facing adapter.");
        TestAssert.Equal(ServiceLifecycleState.Ready, entityDescriptor.State);
        TestAssert.Equal(ServiceLifecycleState.Ready, actorDescriptor.State);
        TestAssert.True(
            IndexOf(root.Context.Services, typeof(IActorService)) > IndexOf(root.Context.Services, typeof(IEntityService)),
            "Actor service should initialize after entity service.");
        TestAssert.Equal("GF-ENTITY", entityHealth.SystemId);
        TestAssert.Equal("GF-ACTOR", actorHealth.SystemId);
        TestAssert.Equal(HealthStatus.Healthy, entityHealth.Status);
        TestAssert.Equal(HealthStatus.Healthy, actorHealth.Status);
    }

    public static void EntityServiceCreatesBindsRecyclesDestroysAndPublishesLifecycleEvents()
    {
        var adapter = new RecordingEntityRuntimeAdapter();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            resourceService: new RecordingResourceService("actor.hero"),
            entityRuntimeAdapter: adapter);

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<IEntityService>();
        adapter.ActiveCountProbe = () => service.GetHealthSnapshot().ActiveCount;
        var events = root.GetService<IEventBus>();
        var spawnedEvents = new List<EntitySpawnedEvent>();
        var boundEvents = new List<EntityResourceBoundEvent>();
        var recycledEvents = new List<EntityRecycledEvent>();
        var destroyedEvents = new List<EntityDestroyedEvent>();
        events.Subscribe("entity-spawn-test", (EntitySpawnedEvent evt) => spawnedEvents.Add(evt));
        events.Subscribe("entity-bind-test", (EntityResourceBoundEvent evt) => boundEvents.Add(evt));
        events.Subscribe("entity-recycle-test", (EntityRecycledEvent evt) => recycledEvents.Add(evt));
        events.Subscribe("entity-destroy-test", (EntityDestroyedEvent evt) => destroyedEvents.Add(evt));

        var spawn = service.SpawnAsync(
                new EntitySpawnRequest(
                    "actor.hero",
                    EntityKind.Actor,
                    SceneKey: "scene.default.home",
                    OwnerId: "player.one",
                    ResourceKey: "actor.hero",
                    Metadata: new Dictionary<string, string> { ["team"] = "player" }),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var bind = service.BindResourceAsync(
                spawn.Entity!.Handle,
                "actor.hero",
                new EntityResourceBindOptions(ValidateResource: true, LoadResource: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var sceneEntities = service.GetSceneEntities("scene.default.home");
        var recycle = service.ReleaseAsync(
                spawn.Entity.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Recycle, "room-exit"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var reused = service.SpawnAsync(
                new EntitySpawnRequest(
                    "actor.hero",
                    EntityKind.Actor,
                    SceneKey: "scene.default.home",
                    OwnerId: "player.one",
                    AllowRecycled: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var destroy = service.ReleaseAsync(
                reused.Entity!.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Destroy, "battle-end"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = service.GetHealthSnapshot();

        TestAssert.True(spawn.Succeeded, spawn.Message);
        TestAssert.Equal("actor.hero", spawn.Entity!.EntityKey);
        TestAssert.Equal(EntityKind.Actor, spawn.Entity.Kind);
        TestAssert.Equal("scene.default.home", spawn.Entity.SceneKey);
        TestAssert.Equal("player.one", spawn.Entity.OwnerId);
        TestAssert.Equal("actor.hero", spawn.Entity.ResourceKey);
        TestAssert.True(spawn.Entity.RuntimeInstanceId is not null, "Default adapter should assign a plain runtime instance id.");
        TestAssert.True(bind.Succeeded, bind.Message);
        TestAssert.True(bind.LoadedResource, "Binding should optionally load the resource through GF-RESOURCE.");
        TestAssert.Equal("actor.hero", adapter.LastBindRequest!.LoadedResource!.ResourceKey);
        TestAssert.Equal(nameof(TestLoadedResource), adapter.LastBindRequest.LoadedResource.ResourceTypeName);
        TestAssert.Equal(1, sceneEntities.Count);
        TestAssert.True(recycle.Succeeded, recycle.Message);
        TestAssert.Equal(EntityLifecycleState.Recycled, recycle.Entity!.State);
        TestAssert.True(reused.Succeeded, reused.Message);
        TestAssert.True(reused.Reused, "Compatible spawn should reuse the recycled entity record.");
        TestAssert.Equal(spawn.Entity.Handle.EntityId, reused.Entity!.Handle.EntityId);
        TestAssert.True(reused.Entity.Handle.Generation > spawn.Entity.Handle.Generation, "Reused handles should advance generation.");
        TestAssert.True(destroy.Succeeded, destroy.Message);
        TestAssert.Equal(EntityLifecycleState.Destroyed, destroy.Entity!.State);
        TestAssert.Equal(0, health.ActiveCount);
        TestAssert.Equal(1, health.DestroyedCount);
        TestAssert.Equal(2, spawnedEvents.Count);
        TestAssert.Equal(1, boundEvents.Count);
        TestAssert.Equal(1, recycledEvents.Count);
        TestAssert.Equal(1, destroyedEvents.Count);
        TestAssert.Equal(2, adapter.ActiveCountsDuringCreate.Count);
        TestAssert.Equal(0, adapter.ActiveCountsDuringCreate[1]);
    }

    public static void ActorServiceSpawnsAndReleasesActorsThroughEntityService()
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            resourceService: new RecordingResourceService("actor.enemy"));

        root.BootAsync().GetAwaiter().GetResult();

        var actors = root.GetService<IActorService>();
        var entity = root.GetService<IEntityService>();
        var events = root.GetService<IEventBus>();
        var actorSpawned = new List<ActorSpawnedEvent>();
        var actorReleased = new List<ActorReleasedEvent>();
        events.Subscribe("actor-spawn-test", (ActorSpawnedEvent evt) => actorSpawned.Add(evt));
        events.Subscribe("actor-release-test", (ActorReleasedEvent evt) => actorReleased.Add(evt));

        var spawn = actors.SpawnActorAsync(
                new ActorSpawnRequest(
                    "actor.enemy",
                    SceneKey: "scene.default.battle",
                    OwnerId: "enemy.wave",
                    ResourceKey: "actor.enemy"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var release = actors.ReleaseActorAsync(
                spawn.Actor!.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Destroy, "defeated"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var foundActor = actors.TryGetActor(spawn.Actor.Handle, out var actorSnapshot);
        var foundEntity = entity.TryGet(spawn.Actor.Handle, out var entitySnapshot);

        TestAssert.True(spawn.Succeeded, spawn.Message);
        TestAssert.Equal("actor.enemy", spawn.Actor!.ActorKey);
        TestAssert.Equal("scene.default.battle", spawn.Actor.SceneKey);
        TestAssert.True(release.Succeeded, release.Message);
        TestAssert.Equal(EntityLifecycleState.Destroyed, release.Actor!.State);
        TestAssert.True(foundActor, "Actor service should resolve actor handles even after release for diagnostics.");
        TestAssert.Equal(EntityLifecycleState.Destroyed, actorSnapshot.State);
        TestAssert.True(foundEntity, "Entity service should retain the actor record for diagnostics.");
        TestAssert.Equal(EntityKind.Actor, entitySnapshot.Kind);
        TestAssert.Equal(1, actorSpawned.Count);
        TestAssert.Equal(1, actorReleased.Count);
    }

    public static void EntityAdapterFailuresStayDiagnosableAndVisibleInDebugSection()
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            entityRuntimeAdapter: new FailingEntityRuntimeAdapter());

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<IEntityService>();
        var spawn = service.SpawnAsync(
                new EntitySpawnRequest("actor.broken", EntityKind.Actor),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var report = RuntimeDebugServiceSectionBuilder.Build(root.Context.Services, DateTimeOffset.UnixEpoch);
        var section = Section(report, RuntimeDebugPanelSectionIds.Entity);
        var state = Row(section, "entity.state");

        TestAssert.Equal(EntityCommandStatus.AdapterFailed, spawn.Status);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == EntityService.AdapterFailedCode),
            "Entity adapter failure should emit a stable diagnostic.");
        TestAssert.Equal(RuntimeDebugPanelStatus.Degraded, section.Status);
        TestAssert.Equal("true", Value(state, "Ready").DisplayValue);
        TestAssert.Equal("0", Value(state, "Active").DisplayValue);
        TestAssert.Equal(EntityCommandStatus.AdapterFailed.ToString(), Value(state, "Last Spawn").DisplayValue);
        TestAssert.Equal(EntityService.AdapterFailedCode, Value(state, "Last Error").DisplayValue);
    }

    public static void StageTwoEvidenceDocumentsEntityAndActorScope()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "framework-production-hardening-stage-2.md");

        TestAssert.True(File.Exists(evidencePath), "Stage 2 evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);
        RequireEvidence(evidence, "IEntityService");
        RequireEvidence(evidence, "EntityService");
        RequireEvidence(evidence, "IActorService");
        RequireEvidence(evidence, "ActorService");
        RequireEvidence(evidence, "IEntityRuntimeAdapter");
        RequireEvidence(evidence, "Godot Node");
        RequireEvidence(evidence, "SDK");
        RequireEvidence(evidence, "热更");
    }

    private static FrameworkRootRuntime BootRoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static HealthCheckResult HealthResult(IDiagnosticsService diagnostics, string reporterId)
    {
        return diagnostics
            .GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
            .Results
            .Single(result => result.ReporterId == reporterId);
    }

    private static ServiceDescriptor Descriptor(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static int IndexOf(IServiceRegistry registry, Type serviceType)
    {
        var descriptors = registry.Descriptors;
        for (var index = 0; index < descriptors.Count; index++)
        {
            if (descriptors[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        return -1;
    }

    private static RuntimeDebugPanelSection Section(RuntimeDebugPanelReport report, string sectionId)
    {
        return report.Sections.Single(section => section.SectionId == sectionId);
    }

    private static RuntimeDebugPanelRow Row(RuntimeDebugPanelSection section, string rowId)
    {
        return section.Rows.Single(row => row.RowId == rowId);
    }

    private static RuntimeDebugPanelValue Value(RuntimeDebugPanelRow row, string label)
    {
        return row.Values.Single(value => value.Label == label);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(
            evidence.Contains(expected, StringComparison.Ordinal),
            $"Stage 2 evidence should mention {expected}.");
    }

    private sealed class RecordingResourceService : IResourceService
    {
        private readonly HashSet<string> _resourceKeys;

        public RecordingResourceService(params string[] resourceKeys)
        {
            _resourceKeys = resourceKeys.ToHashSet(StringComparer.Ordinal);
        }

        public string ServiceName => "TEST-RESOURCE";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public ResourceResolveResult Resolve(string resourceKey)
        {
            if (!_resourceKeys.Contains(resourceKey))
            {
                return ResourceResolveResult.Unknown(resourceKey);
            }

            return ResourceResolveResult.Resolved(new ResourceCatalogEntry(
                resourceKey,
                ResourceCatalogCategory.Prefab,
                $"res://tests/{resourceKey.Replace('.', '/')}.tscn",
                ResourceCatalogEntry.PackedSceneExpectedType,
                ResourceLoadMode.DeferredSynchronous));
        }

        public T Load<T>(string resourceKey, ResourceLoadOptions? options = null)
            where T : class
        {
            return (T)(object)new TestLoadedResource(resourceKey);
        }

        public Task<T> LoadAsync<T>(
            string resourceKey,
            ResourceLoadOptions? options,
            CancellationToken cancellationToken)
            where T : class
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Load<T>(resourceKey, options));
        }

        public bool TryGetCached<T>(string resourceKey, out T resource)
            where T : class
        {
            resource = null!;
            return false;
        }

        public ResourceCacheLookupResult InspectCache(string resourceKey)
        {
            return ResourceCacheLookupResult.Miss(CreateEntry(resourceKey));
        }

        public ResourceCacheLookupResult InspectCache<T>(string resourceKey)
            where T : class
        {
            return ResourceCacheLookupResult.Miss(CreateEntry(resourceKey));
        }

        public ResourceReleaseResult Release(string resourceKey)
        {
            return ResourceReleaseResult.NotCached(resourceKey);
        }

        private static ResourceCatalogEntry CreateEntry(string resourceKey)
        {
            return new ResourceCatalogEntry(
                resourceKey,
                ResourceCatalogCategory.Prefab,
                $"res://tests/{resourceKey.Replace('.', '/')}.tscn",
                ResourceCatalogEntry.PackedSceneExpectedType,
                ResourceLoadMode.DeferredSynchronous);
        }
    }

    private sealed record TestLoadedResource(string ResourceKey);

    private sealed class RecordingEntityRuntimeAdapter : IEntityRuntimeAdapter
    {
        public string AdapterName => "recording-entity-runtime";

        public Func<int>? ActiveCountProbe { get; set; }

        public List<int> ActiveCountsDuringCreate { get; } = [];

        public EntityRuntimeResourceBindRequest? LastBindRequest { get; private set; }

        public Task<EntityRuntimeAdapterResult> CreateAsync(
            EntityRuntimeCreateRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ActiveCountProbe is not null)
            {
                ActiveCountsDuringCreate.Add(ActiveCountProbe());
            }

            return Task.FromResult(EntityRuntimeAdapterResult.Success(
                "Entity runtime instance recorded.",
                $"recorded.{request.Entity.Handle.EntityId}.{request.Entity.Handle.Generation}"));
        }

        public Task<EntityRuntimeAdapterResult> DestroyAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success());
        }

        public Task<EntityRuntimeAdapterResult> RecycleAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success());
        }

        public Task<EntityRuntimeAdapterResult> BindResourceAsync(
            EntityRuntimeResourceBindRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastBindRequest = request;
            return Task.FromResult(EntityRuntimeAdapterResult.Success(
                "Entity runtime resource binding recorded.",
                request.Entity.RuntimeInstanceId));
        }
    }

    private sealed class FailingEntityRuntimeAdapter : IEntityRuntimeAdapter
    {
        public string AdapterName => "failing-entity-runtime";

        public Task<EntityRuntimeAdapterResult> CreateAsync(
            EntityRuntimeCreateRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Failure(
                "Intentional entity adapter failure.",
                EntityService.AdapterFailedCode));
        }

        public Task<EntityRuntimeAdapterResult> DestroyAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success());
        }

        public Task<EntityRuntimeAdapterResult> RecycleAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success());
        }

        public Task<EntityRuntimeAdapterResult> BindResourceAsync(
            EntityRuntimeResourceBindRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success());
        }
    }
}
