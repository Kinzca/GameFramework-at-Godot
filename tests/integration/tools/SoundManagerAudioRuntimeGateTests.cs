using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkManager.Core.Services;

internal static class SoundManagerAudioRuntimeGateTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-audio-soundmanager-runtime-gate.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-audio-contract-default-adapter/story-005-soundmanager-adapter-handoff-and-runtime-gate-evidence.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-audio-contract-default-adapter/EPIC.md";
    private const string ManifestRelativePath = "framework.addons.json";
    private const string LockRelativePath = "framework.addons.lock.json";

    public static void GateSeparatesManifestLockLocalEditorApiAndRuntimeStates()
    {
        var root = TestRepository.FindRepositoryRoot();
        var manifest = new ManifestService().Load(Path.Combine(root, ManifestRelativePath));
        var lockFile = new LockFileService().Load(Path.Combine(root, LockRelativePath));
        var addon = manifest.Addons.Single(entry => entry.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));
        var report = ProjectDefaultMiddlewarePanelPresenter.Present(root);
        var row = report.Rows.Single(item => item.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));

        TestAssert.True(addon.IsInstallable, "SoundManager manifest should provide a pinned install plan.");
        TestAssert.True(!new LockFileService().IsInstalled(lockFile, "sound_manager"), "Lock file must not claim SoundManager installed in the current checkout.");
        TestAssert.Equal("PINNED_ZIP", row.SourceState);
        TestAssert.Equal("INSTALL_PLAN_AVAILABLE", row.Installability);
        TestAssert.Equal("ABSENT", row.LockState);
        TestAssert.Equal("TARGET_MISSING", row.LocalFilePresence);
        TestAssert.Equal("NOT_ENABLED", row.EditorPluginEnablement);
        TestAssert.Equal("FILES_INSTALLABLE_EDITOR_NOT_READY", row.ProjectReadiness);
        TestAssert.True(row.CanInstallFromPanel, "Pinned zip package should remain installable from the panel.");
        TestAssert.True(!row.BlocksCoreBoot, "SoundManager middleware state must not block Core boot.");
        TestAssert.True(!row.BlocksDefaultFlow, "SoundManager middleware state must not block the current Default Flow fallback.");
    }

    public static void EvidenceRecordsBlockedFirstStageWithoutFalseRuntimePass()
    {
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "Current implementation result: `GF_AUDIO_STORY_005_SOUNDMANAGER_RUNTIME_GATE_BLOCKED_LOCAL_TARGET`", "Evidence should record the current gate result.");
        RequireContains(evidence, "| Manifest installability | `INSTALL_PLAN_AVAILABLE` |", "Evidence should record manifest installability.");
        RequireContains(evidence, "| Local target files | `TARGET_MISSING` |", "Evidence should record missing local target.");
        RequireContains(evidence, "| Editor plugin enablement | `NOT_ENABLED` |", "Evidence should record editor plugin state separately.");
        RequireContains(evidence, "| API compatibility | `NOT RUN` |", "Evidence should avoid API compatibility claims before plugin availability.");
        RequireContains(evidence, "| Runtime playback | `NOT RUN` |", "Evidence should avoid playback claims before plugin availability.");
        RequireContains(evidence, "First failed stage: `local target files`", "Evidence should name the first failed stage.");
        RequireContains(evidence, "Fallback decision: keep `FallbackAudioService` / Godot-native adapter path available; do not replace it with SoundManager.", "Evidence should record fallback decision.");
        RequireContains(evidence, "BlocksCoreBoot=no", "Evidence should keep Core boot impact visible.");
        RequireContains(evidence, "BlocksDefaultFlow=no", "Evidence should keep Default Flow impact visible.");
        RejectContains(evidence, "| SoundManager runtime playback | PASS |", "Evidence must not claim SoundManager playback success.");
        RejectContains(evidence, "| SoundManager API compatibility | PASS |", "Evidence must not claim API compatibility success.");
        RejectContains(evidence, "| SoundManager audio adapter | PASS |", "Evidence must not claim adapter success.");
    }

    public static void CoreAndPublicAudioContractsRemainSoundManagerFree()
    {
        var root = TestRepository.FindRepositoryRoot();
        var coreRuntimePath = Path.Combine(root, "src", "GameFramework.Runtime.Core", "Runtime");

        foreach (var file in Directory.EnumerateFiles(coreRuntimePath, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var content = File.ReadAllText(file);
            RejectContains(content, "SoundManager", "Core runtime must not reference SoundManager types: " + Path.GetFileName(file));
            RejectContains(content, "sound_manager", "Core runtime must not reference SoundManager plugin ids: " + Path.GetFileName(file));
        }

        AssertPublicApiIsPlain(typeof(IAudioService));
        AssertPublicApiIsPlain(typeof(AudioPlaybackResult));
        AssertPublicApiIsPlain(typeof(AudioStopResult));
        AssertPublicApiIsPlain(typeof(AudioCommandResult));
        AssertPublicApiIsPlain(typeof(AudioHandle));
    }

    public static void FallbackAudioBootRemainsUsableWhenSoundManagerIsBlocked()
    {
        var root = new FrameworkRootRuntime();

        root.BootAsync(CancellationToken.None).GetAwaiter().GetResult();
        var audio = root.GetService<IAudioService>();
        var playback = audio.PlayUiAsync("audio.default.ui.click", new AudioPlayOptions(), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var health = root.GetService<IDiagnosticsService>().GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch));

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(audio is FallbackAudioService, "Core boot should keep fallback audio when SoundManager is absent or blocked.");
        TestAssert.Equal(AudioPlaybackStatus.Fallback, playback.Status);
        TestAssert.True(!playback.Succeeded, "Fallback audio is a diagnostic no-op, not a false playback success.");
        TestAssert.True(
            health.BlockingDiagnostics.All(record => record.SystemId != "GF-AUDIO"),
            "Blocked SoundManager runtime gate must not create Core boot blockers.");
    }

    public static void PanelStateAndDiagnosticsMatchRuntimeGateEvidence()
    {
        var report = ProjectDefaultMiddlewarePanelPresenter.Present(TestRepository.FindRepositoryRoot());
        var row = report.Rows.Single(item => item.Id.Equals("sound_manager", StringComparison.OrdinalIgnoreCase));
        var diagnostics = row.Diagnostics.Select(diagnostic => diagnostic.Code).ToHashSet(StringComparer.Ordinal);
        var evidence = ReadRepositoryFile(EvidenceRelativePath);

        RequireContains(evidence, "| Panel installability | `" + row.Installability + "` |", "Evidence should reflect panel installability.");
        RequireContains(evidence, "| Local file presence | `" + row.LocalFilePresence + "` |", "Evidence should reflect local file state.");
        RequireContains(evidence, "| Project readiness | `" + row.ProjectReadiness + "` |", "Evidence should reflect project readiness.");
        RequireDiagnostic(diagnostics, "gf.middleware.lock_absent");
        RequireDiagnostic(diagnostics, "gf.middleware.target_missing");
        RequireDiagnostic(diagnostics, "gf.middleware.plugin_not_enabled");
        RequireDiagnostic(diagnostics, "gf.middleware.install_plan_available");
        TestAssert.True(report.Diagnostics.All(diagnostic => !diagnostic.BlocksCoreBoot), "Panel diagnostics must not block Runtime Core boot.");
        TestAssert.True(report.Diagnostics.All(diagnostic => !diagnostic.BlocksDefaultFlow), "Panel diagnostics must not block the current Default Flow fallback.");
    }

    public static void StoryAndEpicReferenceRuntimeGateEvidenceAndActiveStatus()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        TestAssert.True(
            story.Contains("status: \"In Progress\"", StringComparison.Ordinal) || story.Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story should be active or complete after implementation.");
        RequireContains(story, EvidenceRelativePath, "Story should cite SoundManager runtime gate evidence.");
        RequireContains(story, "tests/integration/tools/SoundManagerAudioRuntimeGateTests.cs", "Story should cite SoundManager runtime gate tests.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story should mark evidence created.");
        RequireContains(story, "Current implementation result: `GF_AUDIO_STORY_005_SOUNDMANAGER_RUNTIME_GATE_BLOCKED_LOCAL_TARGET`", "Story should record implementation result.");

        var row = epic
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("story-005-soundmanager-adapter-handoff-and-runtime-gate-evidence.md", StringComparison.Ordinal));
        TestAssert.True(row is not null, "Epic should include Story 005 row.");
        TestAssert.True(
            row!.Contains("| In Progress |", StringComparison.Ordinal) || row.Contains("| Complete |", StringComparison.Ordinal),
            "Epic should mirror Story 005 as active or complete: " + row);
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            var fullName = memberType.FullName ?? memberType.Name;
            TestAssert.True(!fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase), $"{type.Name} should not expose SoundManager type {fullName}.");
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

    private static void RequireDiagnostic(ISet<string> codes, string code)
    {
        TestAssert.True(codes.Contains(code), "Expected diagnostic code: " + code);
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
