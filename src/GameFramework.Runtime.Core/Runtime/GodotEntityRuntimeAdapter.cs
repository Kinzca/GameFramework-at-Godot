using Godot;
using System.Globalization;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Resolves the approved Godot parent/container for one entity runtime spawn.
/// </summary>
public delegate Node? GodotEntityParentResolver(EntityRuntimeCreateRequest request);

/// <summary>
/// Godot-facing entity adapter that instantiates resource-keyed PackedScene roots behind <see cref="IEntityRuntimeAdapter"/>.
/// </summary>
public sealed class GodotEntityRuntimeAdapter : IEntityRuntimeAdapter
{
    /// <summary>Metadata key that routes an entity spawn through a registered scene-node pool.</summary>
    public const string PoolIdMetadataKey = "gf.pool.id";

    /// <summary>Metadata key that supplies an adapter-local parent hint to scene-node pools.</summary>
    public const string ParentHintMetadataKey = "gf.parent.hint";

    private const string MissingResourceCode = "gf.entity.godot.resource_missing";
    private const string ResourceLoadFailedCode = "gf.entity.godot.resource_load_failed";
    private const string ParentMissingCode = "gf.entity.godot.parent_missing";
    private const string ParentAttachFailedCode = "gf.entity.godot.parent_attach_failed";
    private const string PoolUnavailableCode = "gf.entity.godot.pool_unavailable";
    private const string PoolRentFailedCode = "gf.entity.godot.pool_rent_failed";
    private const string PoolReturnFailedCode = "gf.entity.godot.pool_return_failed";
    private const string InstanceMissingCode = "gf.entity.godot.instance_missing";
    private const string PoolBindUnsupportedCode = "gf.entity.godot.pool_bind_unsupported";
    private const string ResourceBindFailedCode = "gf.entity.godot.resource_bind_failed";
    private const string ReleaseFailedCode = "gf.entity.godot.release_failed";

    private readonly object _sync = new();
    private readonly IResourceService _resourceService;
    private readonly GodotEntityParentResolver _parentResolver;
    private readonly IObjectPoolService? _objectPoolService;
    private readonly Dictionary<string, GodotEntityInstance> _instancesByEntityId = new(StringComparer.Ordinal);

    /// <summary>Creates a PackedScene-backed Godot entity runtime adapter.</summary>
    public GodotEntityRuntimeAdapter(
        IResourceService resourceService,
        GodotEntityParentResolver parentResolver,
        IObjectPoolService? objectPoolService = null)
    {
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
        _parentResolver = parentResolver ?? throw new ArgumentNullException(nameof(parentResolver));
        _objectPoolService = objectPoolService;
    }

    /// <inheritdoc />
    public string AdapterName => "godot.entity_runtime.packed_scene";

    /// <inheritdoc />
    public async Task<EntityRuntimeAdapterResult> CreateAsync(
        EntityRuntimeCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (TryGetMetadata(request.SpawnRequest.Metadata, PoolIdMetadataKey, out var poolId))
        {
            return CreateFromPool(request, poolId, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(request.SpawnRequest.ResourceKey))
        {
            return EntityRuntimeAdapterResult.Failure(
                "Godot entity runtime creation requires a resource key.",
                MissingResourceCode);
        }

        var loaded = await LoadPackedSceneAsync(
                request.SpawnRequest.ResourceKey,
                "Godot entity PackedScene load failed",
                cancellationToken)
            .ConfigureAwait(false);
        if (!loaded.Succeeded)
        {
            return loaded.Failure!;
        }

        return CreateFromPackedScene(request, loaded.PackedScene!);
    }

    private EntityRuntimeAdapterResult CreateFromPackedScene(
        EntityRuntimeCreateRequest request,
        PackedScene packedScene)
    {
        var parent = ResolveParent(request);
        if (!IsNodeUsable(parent))
        {
            return EntityRuntimeAdapterResult.Failure(
                "Godot entity parent resolver did not provide an approved parent node.",
                ParentMissingCode);
        }

        var attach = TryInstantiateAndAttach(packedScene, parent!, out var instance, out var failure);
        if (!attach)
        {
            return failure;
        }

        var runtimeInstanceId = CreateRuntimeInstanceId(request.Entity.Handle, instance!);
        TrackInstance(request.Entity.Handle.EntityId, new GodotEntityInstance(runtimeInstanceId, instance!, PoolLease: null));
        return EntityRuntimeAdapterResult.Success("Godot entity PackedScene instance created.", runtimeInstanceId);
    }

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> DestroyAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken)
    {
        return ReleaseAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public Task<EntityRuntimeAdapterResult> RecycleAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken)
    {
        return ReleaseAsync(request, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<EntityRuntimeAdapterResult> BindResourceAsync(
        EntityRuntimeResourceBindRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetTrackedInstance(request.Entity.Handle.EntityId, out var current))
        {
            return EntityRuntimeAdapterResult.Failure(
                "Godot entity runtime instance is not active for resource binding.",
                InstanceMissingCode);
        }

        if (current.PoolLease is not null)
        {
            return EntityRuntimeAdapterResult.Failure(
                "Pooled Godot entity instances must be rebound by their pool descriptor, not active resource binding.",
                PoolBindUnsupportedCode);
        }

        var parentResult = ResolveBindParent(current, out var parent);
        if (!parentResult.Succeeded)
        {
            return parentResult;
        }

        var loaded = await LoadPackedSceneAsync(
                request.ResourceKey,
                "Godot entity PackedScene load failed during binding",
                cancellationToken)
            .ConfigureAwait(false);
        if (!loaded.Succeeded)
        {
            return loaded.Failure!;
        }

        return ReplaceBoundResource(request, current, parent!, loaded.PackedScene!);
    }

    private static EntityRuntimeAdapterResult ResolveBindParent(
        GodotEntityInstance current,
        out Node? parent)
    {
        parent = null;
        try
        {
            parent = current.Node.GetParent();
        }
        catch (Exception ex)
        {
            return EntityRuntimeAdapterResult.Failure(
                $"Godot entity resource binding parent lookup failed: {ex.GetType().Name}.",
                ResourceBindFailedCode);
        }

        if (IsNodeUsable(parent))
        {
            return EntityRuntimeAdapterResult.Success();
        }

        return EntityRuntimeAdapterResult.Failure(
            "Godot entity resource binding requires the current instance to have an approved parent node.",
            ParentMissingCode);
    }

    private EntityRuntimeAdapterResult ReplaceBoundResource(
        EntityRuntimeResourceBindRequest request,
        GodotEntityInstance current,
        Node parent,
        PackedScene packedScene)
    {
        var attach = TryInstantiateAndAttach(packedScene, parent, out var replacement, out var failure);
        if (!attach)
        {
            return failure;
        }

        try
        {
            DetachAndQueueFree(current.Node);
        }
        catch (Exception ex)
        {
            TryRetireNode(replacement!);
            return EntityRuntimeAdapterResult.Failure(
                $"Godot entity resource binding cleanup failed: {ex.GetType().Name}.",
                ResourceBindFailedCode);
        }

        var runtimeInstanceId = CreateRuntimeInstanceId(request.Entity.Handle, replacement!);
        TrackInstance(request.Entity.Handle.EntityId, new GodotEntityInstance(runtimeInstanceId, replacement!, PoolLease: null));
        return EntityRuntimeAdapterResult.Success("Godot entity resource binding replaced runtime instance.", runtimeInstanceId);
    }

    private EntityRuntimeAdapterResult CreateFromPool(
        EntityRuntimeCreateRequest request,
        string poolId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_objectPoolService is null)
        {
            return EntityRuntimeAdapterResult.Failure(
                "Godot entity spawn requested a pool but no object-pool service is configured.",
                PoolUnavailableCode);
        }

        var parentHint = TryGetMetadata(request.SpawnRequest.Metadata, ParentHintMetadataKey, out var explicitParentHint)
            ? explicitParentHint
            : request.SpawnRequest.SceneKey;
        var ownerId = request.SpawnRequest.OwnerId ?? request.Entity.Handle.EntityId;
        var rent = _objectPoolService.Rent<Node>(
            poolId,
            new PoolRentOptions(ownerId, parentHint, allowExpansion: true, reason: request.Entity.EntityKey));
        if (!rent.Succeeded || rent.Lease is null)
        {
            return EntityRuntimeAdapterResult.Failure(
                rent.Message,
                rent.ErrorCode ?? PoolRentFailedCode);
        }

        var runtimeInstanceId = CreateRuntimeInstanceId(request.Entity.Handle, rent.Lease.Instance);
        TrackInstance(request.Entity.Handle.EntityId, new GodotEntityInstance(runtimeInstanceId, rent.Lease.Instance, rent.Lease));
        return EntityRuntimeAdapterResult.Success("Godot entity scene-node pool lease rented.", runtimeInstanceId);
    }

    private Task<EntityRuntimeAdapterResult> ReleaseAsync(
        EntityRuntimeReleaseRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (!UntrackInstance(request.Entity.Handle.EntityId, out var instance))
        {
            return Task.FromResult(EntityRuntimeAdapterResult.Success("Godot entity runtime instance was already absent."));
        }

        return instance.PoolLease is not null
            ? Task.FromResult(ReleasePooled(request, instance))
            : Task.FromResult(ReleaseUnpooled(request, instance));
    }

    private EntityRuntimeAdapterResult ReleasePooled(
        EntityRuntimeReleaseRequest request,
        GodotEntityInstance instance)
    {
        if (_objectPoolService is null)
        {
            TrackInstance(request.Entity.Handle.EntityId, instance);
            return EntityRuntimeAdapterResult.Failure(
                "Godot entity pooled instance cannot be returned because no object-pool service is configured.",
                PoolUnavailableCode);
        }

        var returned = _objectPoolService.Return(
            instance.PoolLease!,
            new PoolReturnOptions(MapReturnReason(request.Options), allowRetireOnResetFailure: true));
        if (returned.Succeeded)
        {
            return EntityRuntimeAdapterResult.Success("Godot entity pool lease returned.");
        }

        return HandleFailedPoolReturn(request, instance, returned);
    }

    private EntityRuntimeAdapterResult HandleFailedPoolReturn(
        EntityRuntimeReleaseRequest request,
        GodotEntityInstance instance,
        PoolReturnResult returned)
    {
        if (IsRetryablePoolReturnFailure(returned))
        {
            TrackInstance(request.Entity.Handle.EntityId, instance);
            return EntityRuntimeAdapterResult.Failure(returned.Message, returned.ErrorCode ?? PoolReturnFailedCode);
        }

        _ = TryRetireNode(instance.Node);
        return EntityRuntimeAdapterResult.Success(
            $"Godot entity pool lease was rejected and retired after pool diagnostics reported {returned.ErrorCode ?? returned.Status.ToString()}.");
    }

    private EntityRuntimeAdapterResult ReleaseUnpooled(
        EntityRuntimeReleaseRequest request,
        GodotEntityInstance instance)
    {
        try
        {
            DetachAndQueueFree(instance.Node);
        }
        catch (Exception ex)
        {
            TrackInstance(request.Entity.Handle.EntityId, instance);
            return EntityRuntimeAdapterResult.Failure(
                $"Godot entity runtime release failed: {ex.GetType().Name}.",
                ReleaseFailedCode);
        }

        return EntityRuntimeAdapterResult.Success("Godot entity runtime instance released.");
    }

    private async Task<PackedSceneLoadResult> LoadPackedSceneAsync(
        string resourceKey,
        string failureMessagePrefix,
        CancellationToken cancellationToken)
    {
        try
        {
            var packedScene = await _resourceService
                .LoadAsync<PackedScene>(resourceKey, null, cancellationToken)
                .ConfigureAwait(false);
            return PackedSceneLoadResult.Loaded(packedScene);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return PackedSceneLoadResult.Failed(
                EntityRuntimeAdapterResult.Failure(
                    $"{failureMessagePrefix}: {ex.GetType().Name}.",
                    ResourceLoadFailedCode));
        }
    }

    private Node? ResolveParent(EntityRuntimeCreateRequest request)
    {
        try
        {
            return _parentResolver(request);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryInstantiateAndAttach(
        PackedScene packedScene,
        Node parent,
        out Node? instance,
        out EntityRuntimeAdapterResult failure)
    {
        instance = null;
        failure = EntityRuntimeAdapterResult.Success();
        try
        {
            instance = packedScene.Instantiate();
            parent.AddChild(instance);
            return true;
        }
        catch (Exception ex)
        {
            if (instance is not null)
            {
                TryRetireNode(instance);
            }

            failure = EntityRuntimeAdapterResult.Failure(
                $"Godot entity PackedScene attach failed: {ex.GetType().Name}.",
                ParentAttachFailedCode);
            return false;
        }
    }

    private static bool IsRetryablePoolReturnFailure(PoolReturnResult result)
    {
        return result.Status == PoolCommandStatus.HookFailed &&
            string.Equals(result.ErrorCode, "gf.pool.scene.lifecycle_thread_required", StringComparison.Ordinal);
    }

    private static bool TryRetireNode(Node node)
    {
        try
        {
            DetachAndQueueFree(node);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsNodeUsable(Node? node)
    {
        return node is not null &&
            GodotObject.IsInstanceValid(node) &&
            !node.IsQueuedForDeletion();
    }

    private static PoolReturnReason MapReturnReason(EntityReleaseOptions options)
    {
        return options.Reason.Contains("error", StringComparison.OrdinalIgnoreCase) ||
            options.Reason.Contains("fail", StringComparison.OrdinalIgnoreCase)
            ? PoolReturnReason.Error
            : PoolReturnReason.Completed;
    }

    private static string CreateRuntimeInstanceId(EntityHandle handle, Node node)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"godot.entity.{handle.EntityId}.{handle.Generation}.{node.GetInstanceId()}");
    }

    private static bool TryGetMetadata(
        IReadOnlyDictionary<string, string>? metadata,
        string key,
        out string value)
    {
        value = string.Empty;
        if (metadata is null ||
            !metadata.TryGetValue(key, out var candidate) ||
            string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        value = candidate.Trim();
        return true;
    }

    private void TrackInstance(string entityId, GodotEntityInstance instance)
    {
        lock (_sync)
        {
            _instancesByEntityId[entityId] = instance;
        }
    }

    private bool TryGetTrackedInstance(string entityId, out GodotEntityInstance instance)
    {
        lock (_sync)
        {
            return _instancesByEntityId.TryGetValue(entityId, out instance);
        }
    }

    private bool UntrackInstance(string entityId, out GodotEntityInstance instance)
    {
        lock (_sync)
        {
            if (!_instancesByEntityId.TryGetValue(entityId, out instance))
            {
                return false;
            }

            _instancesByEntityId.Remove(entityId);
            return true;
        }
    }

    private static void DetachAndQueueFree(Node node)
    {
        var parent = node.GetParent();
        if (parent is not null)
        {
            parent.RemoveChild(node);
        }

        SafeQueueFree(node);
    }

    private static void SafeQueueFree(Node node)
    {
        if (!node.IsQueuedForDeletion())
        {
            node.QueueFree();
        }
    }

    private sealed record GodotEntityInstance(
        string RuntimeInstanceId,
        Node Node,
        PoolLease<Node>? PoolLease);

    private sealed record PackedSceneLoadResult(
        PackedScene? PackedScene,
        EntityRuntimeAdapterResult? Failure)
    {
        public bool Succeeded => PackedScene is not null;

        public static PackedSceneLoadResult Loaded(PackedScene packedScene)
        {
            ArgumentNullException.ThrowIfNull(packedScene);
            return new PackedSceneLoadResult(packedScene, Failure: null);
        }

        public static PackedSceneLoadResult Failed(EntityRuntimeAdapterResult failure)
        {
            return new PackedSceneLoadResult(null, failure);
        }
    }
}
