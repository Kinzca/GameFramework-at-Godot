using GameFrameworkAtGodot.Core;
using Godot;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Godot-native camera host that resolves Camera2D/Camera3D and target nodes from a scene root.
/// </summary>
public sealed class GodotNativeCameraHost : IGodotNativeCameraHost
{
    private readonly Node _root;
    private readonly IReadOnlyDictionary<string, NodePath> _cameraNodePaths;
    private readonly IReadOnlyDictionary<string, NodePath> _targetNodePaths;

    /// <summary>Creates a camera host backed by a Godot scene root and adapter-local node paths.</summary>
    public GodotNativeCameraHost(
        Node root,
        IReadOnlyDictionary<string, NodePath> cameraNodePaths,
        IReadOnlyDictionary<string, NodePath>? targetNodePaths = null)
    {
        _root = root ?? throw new ArgumentNullException(nameof(root));
        var cameraPaths = NormalizeCameraPaths(cameraNodePaths);
        var targetPaths = NormalizeTargetPaths(targetNodePaths);
        _cameraNodePaths = cameraPaths.Paths;
        _targetNodePaths = targetPaths.Paths;
        MappingIssues = cameraPaths.Issues.Concat(targetPaths.Issues).ToArray();
    }

    /// <inheritdoc />
    public string HostName => "godot.native.camera_node";

    /// <inheritdoc />
    public bool IsAvailable => true;

    /// <inheritdoc />
    public IReadOnlyList<GodotNativeCameraHostMappingIssue> MappingIssues { get; }

    /// <inheritdoc />
    public bool HasCamera(string cameraKey)
    {
        return CameraKey.TryNormalize(cameraKey, out var normalizedKey) &&
            ResolveCamera(normalizedKey) is not null;
    }

    /// <inheritdoc />
    public bool HasTarget(string targetKey)
    {
        return CameraTargetKey.TryNormalize(targetKey, out var normalizedKey) &&
            ResolveTarget(normalizedKey) is not null;
    }

    /// <inheritdoc />
    public Task<GodotNativeCameraHostResult> ActivateAsync(
        string cameraKey,
        CameraActivationOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedKey = CameraKey.Require(cameraKey);
        var camera = ResolveCamera(normalizedKey);
        if (camera is null)
        {
            return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(normalizedKey));
        }

        try
        {
            switch (camera)
            {
                case Camera2D camera2D:
                    camera2D.Enabled = true;
                    return Task.FromResult(GodotNativeCameraHostResult.Applied(
                        normalizedKey,
                        targetKey: null,
                        PoseFromCamera2D(camera2D)));
                case Camera3D camera3D:
                    camera3D.Current = true;
                    return Task.FromResult(GodotNativeCameraHostResult.Applied(
                        normalizedKey,
                        targetKey: null,
                        PoseFromCamera3D(camera3D)));
                default:
                    return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(normalizedKey));
            }
        }
        catch (Exception ex)
        {
            return Task.FromResult(GodotNativeCameraHostResult.Failed(
                normalizedKey,
                targetKey: null,
                "gf.camera.godot.host_failed",
                "Godot-native camera host failed during activation: " + ex.GetType().Name + "."));
        }
    }

    /// <inheritdoc />
    public Task<GodotNativeCameraHostResult> FollowAsync(
        string cameraKey,
        string targetKey,
        CameraFollowOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedCameraKey = CameraKey.Require(cameraKey);
        var normalizedTargetKey = CameraTargetKey.Require(targetKey);
        var camera = ResolveCamera(normalizedCameraKey);
        if (camera is null)
        {
            return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(normalizedCameraKey));
        }

        var target = ResolveTarget(normalizedTargetKey);
        if (target is null)
        {
            return Task.FromResult(GodotNativeCameraHostResult.TargetMissing(normalizedCameraKey, normalizedTargetKey));
        }

        try
        {
            return Task.FromResult(ApplyFollow(normalizedCameraKey, normalizedTargetKey, camera, target));
        }
        catch (Exception ex)
        {
            return Task.FromResult(GodotNativeCameraHostResult.Failed(
                normalizedCameraKey,
                normalizedTargetKey,
                "gf.camera.godot.host_failed",
                "Godot-native camera host failed during follow: " + ex.GetType().Name + "."));
        }
    }

    /// <inheritdoc />
    public Task<GodotNativeCameraHostResult> MoveToAsync(
        string cameraKey,
        CameraPose pose,
        CameraMoveOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedCameraKey = CameraKey.Require(cameraKey);
        var camera = ResolveCamera(normalizedCameraKey);
        if (camera is null)
        {
            return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(normalizedCameraKey));
        }

        try
        {
            switch (camera)
            {
                case Camera2D camera2D:
                    camera2D.Position = new Vector2(pose.PositionX, pose.PositionY);
                    camera2D.Rotation = pose.RotationZ;
                    camera2D.Zoom = new Vector2(pose.ZoomOrFov, pose.ZoomOrFov);
                    return Task.FromResult(GodotNativeCameraHostResult.Applied(normalizedCameraKey, targetKey: null, PoseFromCamera2D(camera2D)));
                case Camera3D camera3D:
                    camera3D.Position = new Vector3(pose.PositionX, pose.PositionY, pose.PositionZ);
                    camera3D.Rotation = new Vector3(pose.RotationX, pose.RotationY, pose.RotationZ);
                    camera3D.Fov = pose.ZoomOrFov;
                    return Task.FromResult(GodotNativeCameraHostResult.Applied(normalizedCameraKey, targetKey: null, PoseFromCamera3D(camera3D)));
                default:
                    return Task.FromResult(GodotNativeCameraHostResult.CameraMissing(normalizedCameraKey));
            }
        }
        catch (Exception ex)
        {
            return Task.FromResult(GodotNativeCameraHostResult.Failed(
                normalizedCameraKey,
                targetKey: null,
                "gf.camera.godot.host_failed",
                "Godot-native camera host failed during move: " + ex.GetType().Name + "."));
        }
    }

    /// <inheritdoc />
    public Task<GodotNativeCameraHostResult> ShakeAsync(
        string cameraKey,
        CameraShakeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var normalizedCameraKey = CameraKey.Require(cameraKey);
        var camera = ResolveCamera(normalizedCameraKey);
        return Task.FromResult(camera switch
        {
            Camera2D camera2D => GodotNativeCameraHostResult.Applied(normalizedCameraKey, targetKey: null, PoseFromCamera2D(camera2D)),
            Camera3D camera3D => GodotNativeCameraHostResult.Applied(normalizedCameraKey, targetKey: null, PoseFromCamera3D(camera3D)),
            _ => GodotNativeCameraHostResult.CameraMissing(normalizedCameraKey)
        });
    }

    /// <inheritdoc />
    public Task ShutdownAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static NormalizedPathSet NormalizeCameraPaths(IReadOnlyDictionary<string, NodePath> cameraNodePaths)
    {
        ArgumentNullException.ThrowIfNull(cameraNodePaths);
        return NormalizePaths(
            cameraNodePaths,
            GodotNativeCameraHostMappingKind.Camera,
            static key => CameraKey.TryNormalize(key, out var normalizedKey) ? normalizedKey : null,
            "gf.camera.godot.invalid_camera_mapping",
            "Godot-native camera mapping key is invalid and was skipped.",
            "gf.camera.godot.duplicate_camera_mapping",
            "Godot-native camera mapping key is duplicated and the later entry was skipped.",
            "gf.camera.godot.invalid_camera_mapping_path",
            "Godot-native camera mapping path is invalid and was skipped.");
    }

    private static NormalizedPathSet NormalizeTargetPaths(IReadOnlyDictionary<string, NodePath>? targetNodePaths)
    {
        return NormalizePaths(
            targetNodePaths ?? new Dictionary<string, NodePath>(),
            GodotNativeCameraHostMappingKind.Target,
            static key => CameraTargetKey.TryNormalize(key, out var normalizedKey) ? normalizedKey : null,
            "gf.camera.godot.invalid_target_mapping",
            "Godot-native target mapping key is invalid and was skipped.",
            "gf.camera.godot.duplicate_target_mapping",
            "Godot-native target mapping key is duplicated and the later entry was skipped.",
            "gf.camera.godot.invalid_target_mapping_path",
            "Godot-native target mapping path is invalid and was skipped.");
    }

    private static NormalizedPathSet NormalizePaths(
        IReadOnlyDictionary<string, NodePath> nodePaths,
        GodotNativeCameraHostMappingKind kind,
        Func<string, string?> normalizeKey,
        string invalidKeyCode,
        string invalidKeyMessage,
        string duplicateCode,
        string duplicateMessage,
        string invalidPathCode,
        string invalidPathMessage)
    {
        var paths = new Dictionary<string, NodePath>(StringComparer.Ordinal);
        var issues = new List<GodotNativeCameraHostMappingIssue>();
        foreach (var pair in nodePaths)
        {
            var normalizedKey = normalizeKey(pair.Key);
            if (normalizedKey is null)
            {
                issues.Add(new GodotNativeCameraHostMappingIssue(kind, pair.Key, invalidKeyCode, invalidKeyMessage));
                continue;
            }

            if (pair.Value is null)
            {
                issues.Add(new GodotNativeCameraHostMappingIssue(kind, normalizedKey, invalidPathCode, invalidPathMessage));
                continue;
            }

            if (!paths.TryAdd(normalizedKey, pair.Value))
            {
                issues.Add(new GodotNativeCameraHostMappingIssue(kind, normalizedKey, duplicateCode, duplicateMessage));
            }
        }

        return new NormalizedPathSet(paths, issues);
    }

    private Node? ResolveCamera(string cameraKey)
    {
        return _cameraNodePaths.TryGetValue(cameraKey, out var path)
            ? _root.GetNodeOrNull<Node>(path)
            : null;
    }

    private Node? ResolveTarget(string targetKey)
    {
        return _targetNodePaths.TryGetValue(targetKey, out var path)
            ? _root.GetNodeOrNull<Node>(path)
            : null;
    }

    private static GodotNativeCameraHostResult ApplyFollow(
        string cameraKey,
        string targetKey,
        Node camera,
        Node target)
    {
        if (camera is Camera2D camera2D && target is Node2D target2D)
        {
            camera2D.Position = target2D.Position;
            return GodotNativeCameraHostResult.Applied(cameraKey, targetKey, PoseFromCamera2D(camera2D));
        }

        if (camera is Camera3D camera3D && target is Node3D target3D)
        {
            camera3D.Position = target3D.Position;
            return GodotNativeCameraHostResult.Applied(cameraKey, targetKey, PoseFromCamera3D(camera3D));
        }

        return GodotNativeCameraHostResult.TargetDimensionMismatch(cameraKey, targetKey);
    }

    private static CameraPose PoseFromCamera2D(Camera2D camera)
    {
        var zoom = camera.Zoom.X > 0f ? camera.Zoom.X : 1f;
        return new CameraPose(
            camera.Position.X,
            camera.Position.Y,
            positionZ: 0f,
            rotationX: 0f,
            rotationY: 0f,
            camera.Rotation,
            zoom);
    }

    private static CameraPose PoseFromCamera3D(Camera3D camera)
    {
        return new CameraPose(
            camera.Position.X,
            camera.Position.Y,
            camera.Position.Z,
            camera.Rotation.X,
            camera.Rotation.Y,
            camera.Rotation.Z,
            camera.Fov > 0f ? camera.Fov : 75f);
    }

    private sealed record NormalizedPathSet(
        IReadOnlyDictionary<string, NodePath> Paths,
        IReadOnlyList<GodotNativeCameraHostMappingIssue> Issues);
}
