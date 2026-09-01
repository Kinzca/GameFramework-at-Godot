using Godot;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Godot implementation of scene-node pool lifecycle hooks for PackedScene-backed pools.
/// </summary>
public sealed class GodotSceneNodePoolLifecycleAdapter : ISceneNodePoolLifecycleAdapter
{
    private readonly Func<string?, Node?> _parentResolver;
    private readonly Func<bool> _lifecycleThreadGuard;
    private readonly Node? _inactiveParent;
    private readonly int _lifecycleThreadId;

    /// <summary>Creates a Godot scene-node lifecycle adapter.</summary>
    public GodotSceneNodePoolLifecycleAdapter(
        Func<string?, Node?> parentResolver,
        Node? inactiveParent = null,
        Func<bool>? lifecycleThreadGuard = null)
    {
        _parentResolver = parentResolver ?? throw new ArgumentNullException(nameof(parentResolver));
        _inactiveParent = inactiveParent;
        _lifecycleThreadId = System.Environment.CurrentManagedThreadId;
        _lifecycleThreadGuard = lifecycleThreadGuard ?? IsCapturedLifecycleThread;
    }

    /// <inheritdoc />
    public string AdapterName => "godot.pool.scene_node.lifecycle";

    /// <inheritdoc />
    public bool SupportsRequestReady => true;

    /// <inheritdoc />
    public bool IsLifecycleThread => _lifecycleThreadGuard();

    /// <inheritdoc />
    public SceneNodePoolInstantiateResult Instantiate(SceneNodePoolInstantiateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.LoadedResource is not PackedScene packedScene)
        {
            return SceneNodePoolInstantiateResult.Failed(
                "gf.pool.scene.resource_type_mismatch",
                "Scene-node pool resource is not a PackedScene.");
        }

        Node? instance = null;
        try
        {
            instance = packedScene.Instantiate();
            if (!request.ExpectedRootType.IsInstanceOfType(instance))
            {
                TryQueueFree(instance);
                return SceneNodePoolInstantiateResult.Failed(
                    "gf.pool.scene.root_type_mismatch",
                    "PackedScene root does not match the pool descriptor root type.");
            }

            return SceneNodePoolInstantiateResult.Created(instance);
        }
        catch (Exception ex)
        {
            if (instance is not null)
            {
                TryQueueFree(instance);
            }

            return SceneNodePoolInstantiateResult.Failed(
                "gf.pool.scene.instantiate_failed",
                $"PackedScene instantiation failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public SceneNodePoolLifecycleResult StoreInactive(SceneNodePoolLifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var node = RequireNode(request.Instance, "store inactive");
        if (node is null)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.node_type_mismatch",
                "Scene-node pool instance is not a Godot Node.");
        }

        try
        {
            MoveToParent(node, _inactiveParent);
            node.ProcessMode = Node.ProcessModeEnum.Disabled;
            return SceneNodePoolLifecycleResult.Ok("Godot scene-node stored inactive.");
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.store_inactive_failed",
                $"Godot scene-node store inactive failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public SceneNodePoolLifecycleResult Activate(SceneNodePoolLifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var node = RequireNode(request.Instance, "activate");
        if (node is null)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.node_type_mismatch",
                "Scene-node pool instance is not a Godot Node.");
        }

        var parentResult = ResolveActivationParent(request, out var parent);
        if (!parentResult.Succeeded)
        {
            return parentResult;
        }

        try
        {
            MoveToParent(node, parent);
            node.ProcessMode = Node.ProcessModeEnum.Inherit;
            return SceneNodePoolLifecycleResult.Ok("Godot scene-node activated.");
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.activate_failed",
                $"Godot scene-node activation failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public SceneNodePoolLifecycleResult Deactivate(SceneNodePoolLifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var node = RequireNode(request.Instance, "deactivate");
        if (node is null)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.node_type_mismatch",
                "Scene-node pool instance is not a Godot Node.");
        }

        try
        {
            MoveToParent(node, _inactiveParent);
            node.ProcessMode = Node.ProcessModeEnum.Disabled;
            return SceneNodePoolLifecycleResult.Ok("Godot scene-node deactivated.");
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.deactivate_failed",
                $"Godot scene-node deactivation failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public SceneNodePoolLifecycleResult RequestReady(SceneNodePoolLifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var node = RequireNode(request.Instance, "request ready");
        if (node is null)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.node_type_mismatch",
                "Scene-node pool instance is not a Godot Node.");
        }

        try
        {
            RequestReadyRecursive(node);
            return SceneNodePoolLifecycleResult.Ok("Godot scene-node ready requested.");
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.request_ready_failed",
                $"Godot scene-node request-ready failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public SceneNodePoolLifecycleResult Dispose(SceneNodePoolLifecycleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var node = RequireNode(request.Instance, "dispose");
        if (node is null)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.node_type_mismatch",
                "Scene-node pool instance is not a Godot Node.");
        }

        try
        {
            Detach(node);
            SafeQueueFree(node);
            return SceneNodePoolLifecycleResult.Ok("Godot scene-node disposed.");
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.dispose_failed",
                $"Godot scene-node dispose failed: {ex.GetType().Name}.");
        }
    }

    /// <inheritdoc />
    public bool IsInstanceValid(object instance)
    {
        return instance is GodotObject godotObject && GodotObject.IsInstanceValid(godotObject);
    }

    /// <inheritdoc />
    public bool IsQueuedForDeletion(object instance)
    {
        return instance is Node node && node.IsQueuedForDeletion();
    }

    private static Node? RequireNode(object instance, string operation)
    {
        _ = operation;
        return instance as Node;
    }

    private SceneNodePoolLifecycleResult ResolveActivationParent(
        SceneNodePoolLifecycleRequest request,
        out Node? parent)
    {
        parent = null;
        try
        {
            parent = _parentResolver(request.ParentHint);
        }
        catch (Exception ex)
        {
            return SceneNodePoolLifecycleResult.Failed(
                "gf.pool.scene.parent_resolve_failed",
                $"Scene-node pool parent resolver failed: {ex.GetType().Name}.");
        }

        if (parent is not null ||
            (request.ParentPolicy != PoolParentPolicy.CallerSuppliedParentHint && request.ParentHint is null))
        {
            return SceneNodePoolLifecycleResult.Ok("Scene-node pool parent resolved.");
        }

        return SceneNodePoolLifecycleResult.Failed(
            "gf.pool.scene.parent_missing",
            "Scene-node pool activation requires an approved parent for the supplied hint.");
    }

    private bool IsCapturedLifecycleThread()
    {
        return System.Environment.CurrentManagedThreadId == _lifecycleThreadId;
    }

    private static void MoveToParent(Node node, Node? parent)
    {
        var currentParent = node.GetParent();
        if (ReferenceEquals(currentParent, parent))
        {
            return;
        }

        if (currentParent is not null)
        {
            currentParent.RemoveChild(node);
        }

        parent?.AddChild(node);
    }

    private static void Detach(Node node)
    {
        var parent = node.GetParent();
        parent?.RemoveChild(node);
    }

    private static void SafeQueueFree(Node node)
    {
        if (!node.IsQueuedForDeletion())
        {
            node.QueueFree();
        }
    }

    private static void TryQueueFree(Node node)
    {
        try
        {
            SafeQueueFree(node);
        }
        catch
        {
            // Best-effort cleanup only; caller returns the stable failure result.
        }
    }

    private static void RequestReadyRecursive(Node node)
    {
        node.RequestReady();
        foreach (var child in node.GetChildren())
        {
            if (child is Node childNode)
            {
                RequestReadyRecursive(childNode);
            }
        }
    }
}
