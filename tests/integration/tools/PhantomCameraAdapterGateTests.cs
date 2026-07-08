using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;
using GameFrameworkManager.Core.Services;

internal static class PhantomCameraAdapterGateTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-camera-phantom-adapter-gate.md";
    private const string StoryRelativePath =
        "ccgs-data/production/epics/gf-camera-contract-default-phantom-adapter/story-004-phantom-camera-adapter-gate-and-replaceable-default-slot.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-camera-contract-default-phantom-adapter/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";
    private const string ProjectRelativePath = "project.godot";
    private const string AddonId = "phantom_camera";
    private const string PluginConfigPath = "addons/phantom_camera/plugin.cfg";
    private const string AutoloadName = "PhantomCameraManager";

    public static void GateSeparatesManifestLockLocalEditorAutoloadAndRuntimeStates()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var projectText = ReadRepositoryFile(ProjectRelativePath);
        var pluginConfig = ReadRepositoryFile(PluginConfigPath);
        var addon = manifest.Addons.Single(entry => entry.Id.Equals(AddonId, StringComparison.OrdinalIgnoreCase));
        var lockEntry = lockFile.Installed.SingleOrDefault(entry => entry.Id.Equals(AddonId, StringComparison.OrdinalIgnoreCase));
        var snapshot = PhantomCameraAdapterGate.Evaluate(PhantomCameraAdapterGateInput.CurrentInstalledButDeferred());

        TestAssert.Equal("core", addon.Category);
        TestAssert.Equal("godot_addon", addon.Kind);
        TestAssert.Equal("zip", addon.SourceKind);
        TestAssert.Equal("addons/phantom_camera", addon.TargetPath);
        TestAssert.Equal("phantom_camera", addon.PluginName);
        TestAssert.True(addon.EnablePlugin, "Phantom Camera manifest should declare editor plugin enablement intent.");
        TestAssert.True(addon.IsInstallable, "Phantom Camera should keep a pinned install plan.");
        TestAssert.True(!addon.SourceUrl.Contains("/refs/heads/", StringComparison.OrdinalIgnoreCase), "Phantom Camera source must not use a moving branch archive.");
        TestAssert.True(lockEntry is not null, "Phantom Camera should have a lock entry in the current checkout.");
        TestAssert.Equal(addon.Version, lockEntry!.Version);
        TestAssert.Equal(addon.TargetPath, lockEntry.TargetPath);
        TestAssert.True(File.Exists(Path.Combine(root, PluginConfigPath)), "Phantom Camera plugin.cfg should exist locally.");
        RequireContains(pluginConfig, "name=\"Phantom Camera\"", "plugin.cfg should expose the Phantom Camera plugin name.");
        RequireContains(projectText, "res://addons/phantom_camera/plugin.cfg", "project.godot should enable Phantom Camera as an editor plugin.");
        RequireContains(projectText, AutoloadName + "=", "project.godot should record Phantom Camera autoload state separately.");

        TestAssert.Equal(PhantomCameraGateStageStatus.Present, snapshot.ManifestStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Present, snapshot.LockStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Present, snapshot.LocalPluginStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Present, snapshot.EditorPluginStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Present, snapshot.ProjectAutoloadStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Deferred, snapshot.RuntimeApiStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Deferred, snapshot.NodeDiscoveryStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Deferred, snapshot.SceneBindingStatus);
        TestAssert.Equal(PhantomCameraGateStageStatus.Blocked, snapshot.AdapterImplementationStatus);
        TestAssert.Equal(PhantomCameraGateFailurePoint.RuntimeApiVerification, snapshot.FirstFailurePoint);
        TestAssert.True(snapshot.IsInstalledLocally, "Local install state should be separated from runtime readiness.");
        TestAssert.True(snapshot.IsEnabledInProject, "Project enablement should be separated from runtime readiness.");
        TestAssert.True(!snapshot.IsRuntimeReady, "Enabled plugin state must not imply production adapter readiness.");
    }

    public static void GateEdgeCasesFindFirstFailureWithoutChangingSelectionContract()
    {
        var missingLocal = PhantomCameraAdapterGate.Evaluate(new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: false,
            EditorPluginEnabled: true,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: true,
            NodeDiscoveryVerified: true,
            SceneBindingVerified: true,
            AdapterImplementationPresent: true,
            PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true));
        var disabledPlugin = PhantomCameraAdapterGate.Evaluate(new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: true,
            EditorPluginEnabled: false,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: true,
            NodeDiscoveryVerified: true,
            SceneBindingVerified: true,
            AdapterImplementationPresent: true,
            PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true));
        var adapterMissing = PhantomCameraAdapterGate.Evaluate(new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: true,
            EditorPluginEnabled: true,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: true,
            NodeDiscoveryVerified: true,
            SceneBindingVerified: true,
            AdapterImplementationPresent: false,
            PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true));

        TestAssert.Equal(PhantomCameraGateFailurePoint.LocalPluginDescriptor, missingLocal.FirstFailurePoint);
        TestAssert.Equal(PhantomCameraAdapterSelection.GodotNative, missingLocal.EffectiveSelection);
        TestAssert.Equal(PhantomCameraGateFailurePoint.EditorPluginEnablement, disabledPlugin.FirstFailurePoint);
        TestAssert.Equal(PhantomCameraAdapterSelection.GodotNative, disabledPlugin.EffectiveSelection);
        TestAssert.Equal(PhantomCameraGateFailurePoint.AdapterImplementation, adapterMissing.FirstFailurePoint);
        TestAssert.Equal(PhantomCameraAdapterSelection.GodotNative, adapterMissing.EffectiveSelection);
        TestAssert.True(adapterMissing.CanUseFallback, "Fallback path should remain available while Phantom is blocked.");
        TestAssert.True(adapterMissing.CanUseGodotNative, "Godot-native adapter should remain the preferred concrete path while Phantom is blocked.");
    }

    public static void PhantomAdapterCandidateMapsCoreCommandsBehindProjectDefaultBoundary()
    {
        var snapshot = PhantomCameraAdapterGate.Evaluate(new PhantomCameraAdapterGateInput(
            ManifestEntryPresent: true,
            LockEntryPresent: true,
            LocalPluginDescriptorPresent: true,
            EditorPluginEnabled: true,
            ProjectAutoloadPresent: true,
            RuntimeApiVerified: true,
            NodeDiscoveryVerified: true,
            SceneBindingVerified: true,
            AdapterImplementationPresent: true,
            PhantomCameraAdapterSelection.PhantomCandidate,
            FallbackAvailable: true,
            GodotNativeAvailable: true));
        var mappedCommands = snapshot.CommandMappings.Select(mapping => mapping.CoreCommand).ToHashSet(StringComparer.Ordinal);

        TestAssert.True(snapshot.CanSelectPhantom, "Fully verified state should allow Phantom candidate selection.");
        TestAssert.Equal(PhantomCameraAdapterSelection.PhantomCandidate, snapshot.EffectiveSelection);
        RequireMappedCommand(mappedCommands, nameof(ICameraService.ActivateAsync));
        RequireMappedCommand(mappedCommands, nameof(ICameraService.FollowAsync));
        RequireMappedCommand(mappedCommands, nameof(ICameraService.MoveToAsync));
        RequireMappedCommand(mappedCommands, nameof(ICameraService.ShakeAsync));
        RequireMappedCommand(mappedCommands, nameof(ICameraService.ClearTargetAsync));
        TestAssert.True(
            snapshot.CommandMappings.All(mapping => mapping.PhantomResponsibility.Contains("Phantom", StringComparison.Ordinal)),
            "Mappings should stay Project Default proof text and not mutate Core contracts.");
    }

    public static void CoreAndPublicCameraContractsRemainPhantomFree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        foreach (var file in Directory.EnumerateFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "PhantomCamera", "Core runtime must not reference Phantom Camera types: " + Path.GetFileName(file));
            RejectContains(content, "phantom_camera", "Core runtime must not reference Phantom Camera plugin ids: " + Path.GetFileName(file));
        }

        AssertPublicApiIsPlain(typeof(ICameraService));
        AssertPublicApiIsPlain(typeof(CameraState));
        AssertPublicApiIsPlain(typeof(CameraCommandResult));
        AssertPublicApiIsPlain(typeof(CameraActivatedEvent));
        AssertPublicApiIsPlain(typeof(CameraTargetChangedEvent));
    }

    public static void FallbackOrGodotNativeSelectionStaysUsableWhenPhantomBlocked()
    {
        var snapshot = PhantomCameraAdapterGate.Evaluate(PhantomCameraAdapterGateInput.CurrentInstalledButDeferred());
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var camera = root.GetService<ICameraService>();
        var activation = camera.ActivateAsync("camera.default.main", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(PhantomCameraAdapterSelection.GodotNative, snapshot.EffectiveSelection);
        TestAssert.True(snapshot.Diagnostics.Contains("gf.camera.phantom.deferred_to:GodotNative", StringComparer.Ordinal), "Gate should record fallback from Phantom candidate to Godot-native path.");
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(camera is FallbackCameraService, "Core boot should still expose fallback camera when no concrete Project Default adapter is registered.");
        TestAssert.Equal(CameraFallbackStatus.FallbackActive, camera.FallbackStatus);
        TestAssert.Equal(CameraCommandStatus.FallbackUnavailable, activation.Status);
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-CAMERA"),
            "Deferred Phantom adapter gate must not create Core boot blockers.");
    }

    public static void EvidenceAndStoryRecordPhantomGateWithoutFalseRuntimePass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(evidence, "Current implementation result: `GF_CAMERA_STORY_004_PHANTOM_GATE_INSTALLED_ENABLED_RUNTIME_DEFERRED`", "Evidence should record current result.");
        RequireContains(evidence, "| Manifest entry | `PRESENT` |", "Evidence should record manifest state.");
        RequireContains(evidence, "| Lock entry | `PRESENT` |", "Evidence should record lock state.");
        RequireContains(evidence, "| Local plugin descriptor | `PRESENT` |", "Evidence should record local plugin descriptor state.");
        RequireContains(evidence, "| Editor plugin enabled | `ENABLED` |", "Evidence should record editor plugin state.");
        RequireContains(evidence, "| Autoload/project state | `AUTOLOAD_PRESENT` |", "Evidence should record autoload state.");
        RequireContains(evidence, "| Runtime API verification | `DEFERRED` |", "Evidence should record runtime API as deferred.");
        RequireContains(evidence, "| Production adapter selected | `NO` |", "Evidence should not claim Phantom selected.");
        RequireContains(evidence, "First deferred stage: `runtime API verification`", "Evidence should name first deferred stage.");
        RequireContains(evidence, "Fallback decision: keep `FallbackCameraService` and `GodotNativeCameraAdapter` usable.", "Evidence should record fallback decision.");
        RejectContains(evidence, "| Phantom Camera runtime adapter | `PASS` |", "Evidence must not claim Phantom runtime adapter success.");
        RejectContains(evidence, "| Phantom Camera selected adapter | `PASS` |", "Evidence must not claim Phantom selected adapter success.");

        RequireContains(story, EvidenceRelativePath, "Story should cite Phantom gate evidence.");
        RequireContains(story, "tests/integration/tools/PhantomCameraAdapterGateTests.cs", "Story should cite Phantom gate tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `GF_CAMERA_STORY_004_PHANTOM_GATE_INSTALLED_ENABLED_RUNTIME_DEFERRED`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-004-phantom-camera-adapter-gate-and-replaceable-default-slot.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 004 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 004 as active or complete: " + row);
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(!fullName.Contains("Phantom", StringComparison.OrdinalIgnoreCase), $"{type.Name} should not expose Phantom type {fullName}.");
            TestAssert.True(!IsGodotEngineTypeName(fullName), $"{type.Name} should not expose Godot engine type {fullName}.");
        }
    }

    private static bool IsGodotEngineTypeName(string fullName)
    {
        return fullName.StartsWith("Godot.", StringComparison.Ordinal)
               || fullName.Contains("[[Godot.", StringComparison.Ordinal)
               || fullName.Contains("GodotSharp", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            yield return property.PropertyType;
        }

        foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (method.DeclaringType == typeof(object))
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

    private static string ReadRepositoryFile(string relativePath)
    {
        var path = Path.Combine(TestRepository.FindRepositoryRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
        TestAssert.True(File.Exists(path), "Expected repository file to exist: " + relativePath);
        return File.ReadAllText(path);
    }

    private static void RequireMappedCommand(ISet<string> mappedCommands, string command)
    {
        TestAssert.True(mappedCommands.Contains(command), "Expected Phantom gate to map Core camera command: " + command);
    }

    private static void RequireContains(string value, string expected, string message)
    {
        TestAssert.True(value.Contains(expected, StringComparison.Ordinal), message);
    }

    private static void RejectContains(string value, string unexpected, string message)
    {
        TestAssert.True(!value.Contains(unexpected, StringComparison.Ordinal), message);
    }
}
