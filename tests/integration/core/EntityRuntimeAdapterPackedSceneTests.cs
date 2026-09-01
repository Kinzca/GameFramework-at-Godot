using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class EntityRuntimeAdapterPackedSceneTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-production-baseline-entity-packedscene-adapter.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-production-baseline-closure-save-entity-export/story-002-entity-runtime-adapter-packedscene-scenetree-lifecycle.md";

    public static void GodotEntityAdapterUsesPackedSceneResourceKeysAndApprovedParents()
    {
        var root = TestRepository.FindRepositoryRoot();
        var adapterSource = Read(root, "src/GameFramework.Runtime.Godot/Runtime/GodotEntityRuntimeAdapter.cs");
        var poolLifecycleSource = Read(root, "src/GameFramework.Runtime.Godot/Runtime/GodotSceneNodePoolLifecycleAdapter.cs");

        TestAssert.True(typeof(GodotEntityRuntimeAdapter).GetInterfaces().Contains(typeof(IEntityRuntimeAdapter)), "Godot entity adapter should stay behind IEntityRuntimeAdapter.");
        RequireEvidence(adapterSource, "IResourceService");
        RequireEvidence(adapterSource, "LoadAsync<PackedScene>");
        RequireEvidence(adapterSource, ".Instantiate()");
        RequireEvidence(adapterSource, "GodotEntityParentResolver");
        RequireEvidence(adapterSource, "_parentResolver(request)");
        RequireEvidence(adapterSource, "ParentMissingCode");
        RequireEvidence(adapterSource, "CreateRuntimeInstanceId");
        TestAssert.True(!adapterSource.Contains("ResourceLoader.Load", StringComparison.Ordinal), "Entity adapter should load through GF-RESOURCE, not ResourceLoader directly.");
        TestAssert.True(!adapterSource.Contains("\"res://", StringComparison.Ordinal), "Entity adapter should not accept or embed raw res:// paths.");
        RequireEvidence(poolLifecycleSource, "PackedScene");
        RequireEvidence(poolLifecycleSource, "SceneNodePoolInstantiateRequest");
        RequireEvidence(poolLifecycleSource, "ExpectedRootType");
    }

    public static void GodotEntityAdapterReviewFixesContainFailureAndPoolEdges()
    {
        var root = TestRepository.FindRepositoryRoot();
        var adapterSource = Read(root, "src/GameFramework.Runtime.Godot/Runtime/GodotEntityRuntimeAdapter.cs");

        RequireEvidence(adapterSource, "ParentAttachFailedCode");
        RequireEvidence(adapterSource, "ResourceBindFailedCode");
        RequireEvidence(adapterSource, "ReleaseFailedCode");
        RequireEvidence(adapterSource, "TryInstantiateAndAttach");
        RequireEvidence(adapterSource, "IsNodeUsable(parent)");
        RequireEvidence(adapterSource, "IsRetryablePoolReturnFailure");
        RequireEvidence(adapterSource, "gf.pool.scene.lifecycle_thread_required");
        RequireEvidence(adapterSource, "pool lease was rejected and retired");
        TestAssert.True(
            adapterSource.IndexOf("if (IsRetryablePoolReturnFailure(returned))", StringComparison.Ordinal) <
            adapterSource.IndexOf("TryRetireNode(instance.Node)", StringComparison.Ordinal),
            "Retryable pool return failures should preserve the lease before retired/invalid failures are cleaned up.");
        TestAssert.True(
            adapterSource.IndexOf("if (!IsNodeUsable(parent))", StringComparison.Ordinal) <
            adapterSource.IndexOf("TryInstantiateAndAttach(packedScene, parent!", StringComparison.Ordinal),
            "Resource binding should reject missing approved parents before creating replacement nodes.");
    }

    public static void GodotSceneNodeLifecycleAdapterUsesThreadGuardAndContainedFailures()
    {
        var root = TestRepository.FindRepositoryRoot();
        var poolLifecycleSource = Read(root, "src/GameFramework.Runtime.Godot/Runtime/GodotSceneNodePoolLifecycleAdapter.cs");

        RequireEvidence(poolLifecycleSource, "_lifecycleThreadId");
        RequireEvidence(poolLifecycleSource, "System.Environment.CurrentManagedThreadId");
        RequireEvidence(poolLifecycleSource, "Func<bool>? lifecycleThreadGuard");
        RequireEvidence(poolLifecycleSource, "IsLifecycleThread => _lifecycleThreadGuard()");
        RequireEvidence(poolLifecycleSource, "gf.pool.scene.parent_resolve_failed");
        RequireEvidence(poolLifecycleSource, "gf.pool.scene.activate_failed");
        RequireEvidence(poolLifecycleSource, "gf.pool.scene.instantiate_failed");
        RequireEvidence(poolLifecycleSource, "request.ParentHint is null");
        TestAssert.True(
            !poolLifecycleSource.Contains("public bool IsLifecycleThread => true", StringComparison.Ordinal),
            "Godot scene-node lifecycle adapter must not unconditionally bypass the lifecycle thread gate.");
    }

    public static void EntityServiceStoresOnlyRuntimeIdsAndSceneOwnershipWhenAdapterCreatesNodes()
    {
        var adapter = new RecordingEntityRuntimeAdapter();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            resourceService: new RecordingResourceService("actor.hero"),
            entityRuntimeAdapter: adapter);
        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<IEntityService>();
        var events = root.GetService<IEventBus>();
        var spawnedEvents = new List<EntitySpawnedEvent>();
        events.Subscribe("packed-scene-spawn", (EntitySpawnedEvent evt) => spawnedEvents.Add(evt));

        var spawn = service.SpawnAsync(
                new EntitySpawnRequest(
                    "actor.hero",
                    EntityKind.Actor,
                    SceneKey: "scene.default.battle",
                    OwnerId: "player.one",
                    ResourceKey: "actor.hero",
                    Metadata: new Dictionary<string, string>
                    {
                        ["team"] = "player"
                    }),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(spawn.Succeeded, spawn.Message);
        TestAssert.Equal("scene.default.battle", spawn.Entity!.SceneKey);
        TestAssert.Equal("player.one", spawn.Entity.OwnerId);
        TestAssert.Equal("actor.hero", spawn.Entity.ResourceKey);
        TestAssert.Equal("adapter.entity.000001.1", spawn.Entity.RuntimeInstanceId);
        TestAssert.Equal(1, spawnedEvents.Count);
        TestAssert.Equal(spawn.Entity.RuntimeInstanceId, spawnedEvents[0].Entity.RuntimeInstanceId);
        TestAssert.Equal("actor.hero", adapter.LastCreateRequest!.SpawnRequest.ResourceKey);
        TestAssert.Equal("scene.default.battle", adapter.LastCreateRequest.SpawnRequest.SceneKey);
        TestAssert.True(adapter.LastCreateRequest.LoadedResource is null, "Core spawn should validate resource keys without carrying Godot objects through Core contracts.");
    }

    public static void AdapterReleaseFailuresKeepLifecycleStateAndStaleHandlesConsistent()
    {
        var adapter = new ReleaseFailingEntityRuntimeAdapter();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            entityRuntimeAdapter: adapter);
        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<IEntityService>();
        var spawn = service.SpawnAsync(
                new EntitySpawnRequest("actor.enemy", EntityKind.Actor, SceneKey: "scene.default.battle"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        adapter.FailRelease = true;
        var failedRelease = service.ReleaseAsync(
                spawn.Entity!.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Recycle, "adapter-failure"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(EntityCommandStatus.AdapterFailed, failedRelease.Status);
        TestAssert.True(service.TryGet(spawn.Entity.Handle, out var afterFailure), "Failed release should keep the active entity queryable.");
        TestAssert.Equal(EntityLifecycleState.Active, afterFailure.State);

        adapter.FailRelease = false;
        var recycled = service.ReleaseAsync(
                spawn.Entity.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Recycle, "room-exit"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var reused = service.SpawnAsync(
                new EntitySpawnRequest("actor.enemy", EntityKind.Actor, SceneKey: "scene.default.battle", AllowRecycled: true),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var staleRelease = service.ReleaseAsync(
                spawn.Entity.Handle,
                new EntityReleaseOptions(EntityReleaseMode.Destroy, "stale-old-handle"),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(recycled.Succeeded, recycled.Message);
        TestAssert.Equal(EntityLifecycleState.Recycled, recycled.Entity!.State);
        TestAssert.True(reused.Reused, "Compatible spawn should reuse the recycled entity record.");
        TestAssert.True(reused.Entity!.Handle.Generation > spawn.Entity.Handle.Generation, "Reused handles should advance generation.");
        TestAssert.Equal(EntityCommandStatus.StaleHandle, staleRelease.Status);
        TestAssert.Equal(EntityService.StaleHandleCode, staleRelease.ErrorCode);
    }

    public static void GodotEntityAdapterPoolPathUsesObjectPoolSemantics()
    {
        var root = TestRepository.FindRepositoryRoot();
        var adapterSource = Read(root, "src/GameFramework.Runtime.Godot/Runtime/GodotEntityRuntimeAdapter.cs");
        var poolSource = Read(root, "src/GameFramework.Runtime.Core/Runtime/ObjectPoolService.cs");

        RequireEvidence(adapterSource, "PoolIdMetadataKey");
        RequireEvidence(adapterSource, "IObjectPoolService");
        RequireEvidence(adapterSource, "Rent<Node>");
        RequireEvidence(adapterSource, "PoolRentOptions");
        RequireEvidence(adapterSource, "PoolReturnOptions");
        RequireEvidence(adapterSource, "allowRetireOnResetFailure: true");
        RequireEvidence(adapterSource, "PoolReturnReason.Completed");
        RequireEvidence(poolSource, "IsQueuedForDeletion");
        RequireEvidence(poolSource, "_invalidReturns");
        RequireEvidence(poolSource, "_totalRetired");
        TestAssert.True(!adapterSource.Contains("QueueFree(instance.PoolLease", StringComparison.Ordinal), "Pooled entity release should return leases instead of queue-freeing reusable nodes directly.");
    }

    public static void EntityRuntimeContractsAndDiagnosticsRemainPlain()
    {
        foreach (var type in PlainContractTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(
                    !IsGodotObjectType(memberType),
                    $"{type.Name} should expose plain public member types, got {memberType.FullName}.");
            }
        }

        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            entityRuntimeAdapter: new ReleaseFailingEntityRuntimeAdapter { FailCreate = true });
        root.BootAsync().GetAwaiter().GetResult();

        var spawn = root.GetService<IEntityService>()
            .SpawnAsync(new EntitySpawnRequest("actor.broken", EntityKind.Actor), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var report = RuntimeDebugServiceSectionBuilder.Build(root.Context.Services, DateTimeOffset.UnixEpoch);
        var entitySection = report.Sections.Single(section => section.SectionId == RuntimeDebugPanelSectionIds.Entity);
        var diagnosticText = string.Join("\n", entitySection.Rows.SelectMany(row => row.Values).Select(value => value.DisplayValue));

        TestAssert.Equal(EntityCommandStatus.AdapterFailed, spawn.Status);
        TestAssert.True(!diagnosticText.Contains("Godot.Node", StringComparison.Ordinal), "Debug rows should not expose Godot node types.");
        TestAssert.True(!diagnosticText.Contains("PackedScene", StringComparison.Ordinal), "Debug rows should not expose PackedScene instances.");
        TestAssert.True(!diagnosticText.Contains("res://", StringComparison.OrdinalIgnoreCase), "Debug rows should not expose resource paths.");
    }

    public static void EvidenceDocumentsEntityPackedSceneAdapterScope()
    {
        var root = TestRepository.FindRepositoryRoot();
        var evidencePath = Path.Combine(root, EvidenceRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var storyPath = Path.Combine(root, StoryRelativePath.Replace('/', Path.DirectorySeparatorChar));
        var godotProbePath = Path.Combine(root, "tests", "integration", "godot", "entity_packedscene_adapter_probe.gd");

        TestAssert.True(File.Exists(evidencePath), "Story 002 entity PackedScene adapter evidence should exist.");
        TestAssert.True(File.Exists(godotProbePath), "Story 002 should include a Godot headless node lifecycle probe.");
        var evidence = File.ReadAllText(evidencePath);
        var story = File.ReadAllText(storyPath);
        var godotProbe = File.ReadAllText(godotProbePath);

        RequireEvidence(evidence, "GodotEntityRuntimeAdapter");
        RequireEvidence(evidence, "GodotSceneNodePoolLifecycleAdapter");
        RequireEvidence(evidence, "IResourceService.LoadAsync<PackedScene>");
        RequireEvidence(evidence, "IObjectPoolService.Rent<Node>");
        RequireEvidence(evidence, "Core stores only runtime instance ids");
        RequireEvidence(evidence, "Godot headless runtime node API probe: PASS");
        RequireEvidence(evidence, "GF_ENTITY_PACKEDSCENE_ADAPTER_PROBE");
        RequireEvidence(evidence, "SDK: out of scope");
        RequireEvidence(evidence, "热更: out of scope");
        RequireEvidence(story, "status: \"Complete\"");
        RequireEvidence(godotProbe, "PackedScene.new()");
        RequireEvidence(godotProbe, "approved_parent.add_child(instance)");
        RequireEvidence(godotProbe, "instance.queue_free()");
    }

    private static string Read(string root, string relativePath)
    {
        return File.ReadAllText(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static IReadOnlyList<Type> PlainContractTypes()
    {
        return
        [
            typeof(IEntityService),
            typeof(IActorService),
            typeof(IEntityRuntimeAdapter),
            typeof(EntitySpawnRequest),
            typeof(EntitySpawnResult),
            typeof(EntityReleaseResult),
            typeof(EntityResourceBindResult),
            typeof(EntitySnapshot),
            typeof(EntityRuntimeCreateRequest),
            typeof(EntityRuntimeReleaseRequest),
            typeof(EntityRuntimeResourceBindRequest),
            typeof(EntityRuntimeAdapterResult),
            typeof(EntitySpawnedEvent),
            typeof(EntityReleasedEvent),
            typeof(EntityRecycledEvent),
            typeof(EntityDestroyedEvent),
            typeof(ActorSnapshot),
            typeof(ActorSpawnResult),
            typeof(ActorReleaseResult)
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

    private static bool IsGodotObjectType(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(IsGodotObjectType);
        }

        if (type.IsArray)
        {
            return IsGodotObjectType(type.GetElementType()!);
        }

        return typeof(Godot.GodotObject).IsAssignableFrom(type);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should mention: {expected}");
    }

    private sealed class RecordingEntityRuntimeAdapter : IEntityRuntimeAdapter
    {
        public string AdapterName => "test.entity.packed-scene.recording";

        public EntityRuntimeCreateRequest? LastCreateRequest { get; private set; }

        public Task<EntityRuntimeAdapterResult> CreateAsync(
            EntityRuntimeCreateRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastCreateRequest = request;
            return Task.FromResult(EntityRuntimeAdapterResult.Success(
                "Recorded adapter create.",
                $"adapter.{request.Entity.Handle.EntityId}.{request.Entity.Handle.Generation}"));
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
            return Task.FromResult(EntityRuntimeAdapterResult.Success("Recorded adapter bind.", request.Entity.RuntimeInstanceId));
        }
    }

    private sealed class ReleaseFailingEntityRuntimeAdapter : IEntityRuntimeAdapter
    {
        public string AdapterName => "test.entity.release-failing";

        public bool FailCreate { get; init; }

        public bool FailRelease { get; set; }

        public Task<EntityRuntimeAdapterResult> CreateAsync(
            EntityRuntimeCreateRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FailCreate
                ? EntityRuntimeAdapterResult.Failure("Synthetic create failure.", EntityService.AdapterFailedCode)
                : EntityRuntimeAdapterResult.Success("Synthetic create success.", $"adapter.{request.Entity.Handle.EntityId}.{request.Entity.Handle.Generation}"));
        }

        public Task<EntityRuntimeAdapterResult> DestroyAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FailRelease
                ? EntityRuntimeAdapterResult.Failure("Synthetic destroy failure.", EntityService.AdapterFailedCode)
                : EntityRuntimeAdapterResult.Success("Synthetic destroy success."));
        }

        public Task<EntityRuntimeAdapterResult> RecycleAsync(
            EntityRuntimeReleaseRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(FailRelease
                ? EntityRuntimeAdapterResult.Failure("Synthetic recycle failure.", EntityService.AdapterFailedCode)
                : EntityRuntimeAdapterResult.Success("Synthetic recycle success."));
        }

        public Task<EntityRuntimeAdapterResult> BindResourceAsync(
            EntityRuntimeResourceBindRequest request,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(EntityRuntimeAdapterResult.Success("Synthetic bind success.", request.Entity.RuntimeInstanceId));
        }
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
            return _resourceKeys.Contains(resourceKey)
                ? ResourceResolveResult.Resolved(CreateEntry(resourceKey))
                : ResourceResolveResult.Unknown(resourceKey);
        }

        public T Load<T>(string resourceKey, ResourceLoadOptions? options = null)
            where T : class
        {
            _ = options;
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
            _ = resourceKey;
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
}
