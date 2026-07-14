using System.Diagnostics;
using System.Text.RegularExpressions;

internal static class ProjectDefaultRuntimeClosureSmokeTests
{
    public const string CompletionRunnerName = "Project Default closure run passes the complete Story 001-005 inventory";

    private const string StoryPath = "ccgs-data/production/epics/gf-project-default-runtime-wiring-closure/story-006-godot-47-default-runtime-closure-evidence.md";
    private const string RootProjectPath = "GameFramework-at-Godot.csproj";
    private const string TestProjectPath = "tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj";
    private const string RunnerPath = "tests/GameFrameworkManager.Tests/Program.cs";
    private const string HarnessPath = "tests/integration/godot/run_project_default_runtime_closure.py";
    private const string ProbeBridgePath = "tests/integration/godot/ProjectDefaultRuntimeClosureProbeBridge.cs";

    private static readonly ClosureInventoryTarget[] Inventory =
    [
        new(
            "Story-001",
            ["AC-1", "AC-2", "AC-3", "AC-4"],
            "tests/integration/core/ProjectDefaultRuntimeCompositionTests.cs",
            nameof(ProjectDefaultRuntimeCompositionTests),
            [
                nameof(ProjectDefaultRuntimeCompositionTests.CompositionRunsOnceBetweenRequiredCoreReadyAndProcedureStart),
                nameof(ProjectDefaultRuntimeCompositionTests.DefaultDescriptorsSelectProjectDefaultImplementationsWithoutFallbackCalls),
                nameof(ProjectDefaultRuntimeCompositionTests.MissingFactoriesAndPrevalidationFailuresDegradeWithoutBlockingCore),
                nameof(ProjectDefaultRuntimeCompositionTests.FailedCompositionSkipsDefaultFlowAndDoesNotInvokeFallback),
                nameof(ProjectDefaultRuntimeCompositionTests.AdapterInitializationFailureAndMissingInputActionsStayFailed),
                nameof(ProjectDefaultRuntimeCompositionTests.ExplicitReplacementsArePreservedAndNotReportedMissing),
                nameof(ProjectDefaultRuntimeCompositionTests.ProductionDefaultFlowAcceptsLegalCustomFlowReplacement),
                nameof(ProjectDefaultRuntimeCompositionTests.CoreBoundaryAndCompositionInventoryExcludeConcreteAndGameplayBindings)
            ]),
        new(
            "Story-002",
            ["AC-1", "AC-2", "AC-3", "AC-4"],
            "tests/integration/core/ProjectDefaultStartupChainWiringTests.cs",
            nameof(ProjectDefaultStartupChainWiringTests),
            [
                nameof(ProjectDefaultStartupChainWiringTests.StartupChainUsesOneProcedureGraphAndConfiguredSceneRequests),
                nameof(ProjectDefaultStartupChainWiringTests.StartupChainUsesConfigResourceSceneAndUiContractsOnly),
                nameof(ProjectDefaultStartupChainWiringTests.LoadingProgressIsZeroSixtyFiveHundredBeforeCloseAndDoesNotRepeat),
                nameof(ProjectDefaultStartupChainWiringTests.StartupFailuresAreNonBlockingDiagnosticsAndNeverEnterFailedProcedure)
            ]),
        new(
            "Story-002",
            ["AC-2", "AC-3"],
            "tests/integration/core/FairyGuiUiFormDefaultFlowIntegrationTests.cs",
            nameof(FairyGuiUiFormDefaultFlowIntegrationTests),
            FairyGuiMethodNames()),
        new(
            "Story-003",
            ["AC-1", "AC-2", "AC-3", "AC-4"],
            "tests/integration/core/ProjectDefaultPersistenceLocalizationTests.cs",
            nameof(ProjectDefaultPersistenceLocalizationTests),
            [
                nameof(ProjectDefaultPersistenceLocalizationTests.SettingsAndProjectDefaultSaveRoundTripThroughIsolatedLocalStores),
                nameof(ProjectDefaultPersistenceLocalizationTests.SettingsStoreRecoversBackupAfterInterruptedOrCorruptPrimary),
                nameof(ProjectDefaultPersistenceLocalizationTests.LocaleMappingGeneratedCatalogAndUiFacadeUseOneCanonicalService),
                nameof(ProjectDefaultPersistenceLocalizationTests.RepeatedAndInvalidLocalesDoNotWriteOrLeakUnsafeRequestedValues),
                nameof(ProjectDefaultPersistenceLocalizationTests.LocalePersistenceFailureCanRetryWithoutDuplicateChangeEvent),
                nameof(ProjectDefaultPersistenceLocalizationTests.ConcurrentLocaleChangesSerializeStatePersistenceAndEvents),
                nameof(ProjectDefaultPersistenceLocalizationTests.CanceledLocalePersistenceDoesNotPartiallyCommitLocaleState),
                nameof(ProjectDefaultPersistenceLocalizationTests.ExternalLocaleEventRefreshesVisibleHomeAndCloseDisposesRefreshSubscription),
                nameof(ProjectDefaultPersistenceLocalizationTests.LocaleEventRefreshRequiresExplicitUiThreadDispatcher),
                nameof(ProjectDefaultPersistenceLocalizationTests.BackgroundLocaleEventRefreshesHomeOnCapturedUiThread),
                nameof(ProjectDefaultPersistenceLocalizationTests.QueuedLocaleRefreshIsInvalidatedWhenHomeClosesBeforeDispatch),
                nameof(ProjectDefaultPersistenceLocalizationTests.InvalidPersistedLocaleFallsBackWithoutSilentRewriteAndStateUpdateIsAtomic),
                nameof(ProjectDefaultPersistenceLocalizationTests.ProductionGodotWiringGlobalizesUserDataBeforeHeadlessDisplayGate),
                nameof(ProjectDefaultPersistenceLocalizationTests.AsyncSettingsLoadKeepsRemainingServiceInitializationOnCapturedContext),
                nameof(ProjectDefaultPersistenceLocalizationTests.SettingsDiagnosticsExposeLogicalRootWithoutAbsoluteFilesystemPath)
            ]),
        new(
            "Story-004",
            ["AC-1", "AC-2", "AC-3", "AC-4"],
            "tests/integration/core/ProjectDefaultUiAudioInputWiringTests.cs",
            nameof(ProjectDefaultUiAudioInputWiringTests),
            [
                nameof(ProjectDefaultUiAudioInputWiringTests.DefaultInputEventsDriveExistingHomeGuideRoute),
                nameof(ProjectDefaultUiAudioInputWiringTests.DefaultFlowUsesStory002LoadingAndOneHomeUiForm),
                nameof(ProjectDefaultUiAudioInputWiringTests.InputSamplingIsOncePerFrameAndKeepsOneSnapshotVersion),
                nameof(ProjectDefaultUiAudioInputWiringTests.DefaultAudioUsesBundledStableResourceAndUiSettings),
                nameof(ProjectDefaultUiAudioInputWiringTests.CapabilityFailuresNormalizeWithoutCrossCapabilityPollution)
            ]),
        new(
            "Story-004",
            ["AC-2", "AC-4"],
            "tests/integration/core/DefaultFlowInputNavigationTests.cs",
            nameof(DefaultFlowInputNavigationTests),
            [
                nameof(DefaultFlowInputNavigationTests.InputActionsDriveHomeGuideHomeRoute),
                nameof(DefaultFlowInputNavigationTests.RuntimeInputEventsDriveAlreadyOpenHomeGuideRoute),
                nameof(DefaultFlowInputNavigationTests.RuntimeInputShutdownWaitsAndDiscardsQueuedNavigation),
                nameof(DefaultFlowInputNavigationTests.MissingInputAdapterFallsBackToGeneratedButtonRoute),
                nameof(DefaultFlowInputNavigationTests.AvailableInputActionWithoutPressRecordsClearFailure),
                nameof(DefaultFlowInputNavigationTests.InputNavigationPayloadsAndSourceKeepBoundaries),
                nameof(DefaultFlowInputNavigationTests.EvidenceDocumentsInputNavigationBoundaries)
            ]),
        new(
            "Story-004",
            ["AC-1", "AC-3", "AC-4"],
            "tests/integration/core/FairyGuiUiFormDefaultFlowIntegrationTests.cs",
            nameof(FairyGuiUiFormDefaultFlowIntegrationTests),
            FairyGuiMethodNames()),
        new(
            "Story-005",
            ["AC-1", "AC-2", "AC-3", "AC-4"],
            "tests/integration/core/ProjectDefaultRemovalDiagnosticsTests.cs",
            nameof(ProjectDefaultRemovalDiagnosticsTests),
            [
                nameof(ProjectDefaultRemovalDiagnosticsTests.ProjectDefaultSnapshotProjectsCapabilitiesAndRuntimeStateAsPlainValues),
                nameof(ProjectDefaultRemovalDiagnosticsTests.FailureDiagnosticsCarryActionableFieldsAndSeparateBlockerScopes),
                nameof(ProjectDefaultRemovalDiagnosticsTests.CoreOnlyRuntimeReachesIdleAndHasNoProjectDefaultResidue),
                nameof(ProjectDefaultRemovalDiagnosticsTests.ReleaseGateBlocksPanelRedactsOutputAndCaptureStaysOnDemand)
            ]),
        new(
            "Story-005",
            ["AC-4"],
            "tests/integration/tools/GodotMcpRuntimeReleaseGateTests.cs",
            nameof(GodotMcpRuntimeReleaseGateTests),
            [
                nameof(GodotMcpRuntimeReleaseGateTests.ProjectAutoloadUsesTrackedReleaseGateInsteadOfVendorRuntime),
                nameof(GodotMcpRuntimeReleaseGateTests.ReleaseGateFailsClosedBeforeLoadingOrProcessingVendorRuntime),
                nameof(GodotMcpRuntimeReleaseGateTests.ManagerRepairsOnlyTheKnownUngatedVendorAutoload)
            ]),
        new(
            "Story-005",
            ["AC-4"],
            "tests/integration/tools/BuildPreflightValidationTests.cs",
            nameof(BuildPreflightValidationTests),
            [
                nameof(BuildPreflightValidationTests.LocalProfilePassesBaselinePreflightWithoutPlatformSdks),
                nameof(BuildPreflightValidationTests.ToolAvailabilityRecordsPassWarningBlockerAndNotRunEvidence),
                nameof(BuildPreflightValidationTests.BuildInfoInvalidFieldTypesBlockPreflight),
                nameof(BuildPreflightValidationTests.MissingGeneratedConfigBlocksWithoutRegeneration),
                nameof(BuildPreflightValidationTests.SelectedPackageRequiresLockTargetAndPluginDescriptor),
                nameof(BuildPreflightValidationTests.SelectedPackageUnsafeTargetPathBlocksWithoutThrowing),
                nameof(BuildPreflightValidationTests.ManifestAndLockUnsafePathsBlockBeforeExternalRead),
                nameof(BuildPreflightValidationTests.ManualSelectedPackageIsBlockedAsNonReproducible),
                nameof(BuildPreflightValidationTests.PlatformSdkSelectionRequiresTargetPlatformAdrBeforeSdkFiles),
                nameof(BuildPreflightValidationTests.ReleaseDiagnosticsPolicyBlocksDebugSurfacesAndRedactsContext),
                nameof(BuildPreflightValidationTests.ReleaseDiagnosticsInspectMcpRuntimeAutoloadInsteadOfTrustingOptionFlags),
                nameof(BuildPreflightValidationTests.EvidenceDocumentsPreflightBoundariesAndStoryStatus)
            ])
    ];

    private static readonly Dictionary<string, RunnerResult> Results = new(StringComparer.Ordinal);
    private static IReadOnlyList<string> _requiredRunnerNames = [];

    public static void FixedInventoryFilesCompileAndMapEveryStoryAcceptanceCriterionToOneRunner()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var projectText = File.ReadAllText(Path.Combine(repositoryRoot, TestProjectPath));
        var registrations = ReadRunnerRegistrations(repositoryRoot);

        foreach (var target in Inventory)
        {
            var absolutePath = Path.Combine(repositoryRoot, target.SourcePath);
            TestAssert.True(File.Exists(absolutePath), $"Closure inventory file is missing: {target.SourcePath}");
            var includePath = "../" + target.SourcePath["tests/".Length..];
            TestAssert.Equal(1, CountOccurrences(projectText, $"Include=\"{includePath}\""));
            AssertSourceMethodsMatchInventory(absolutePath, target);
        }

        var required = ResolveRequiredRegistrations(registrations);
        ValidateRegistrationSet(required.Select(item => item.RunnerName), registrations.Select(item => item.RunnerName));
        TestAssert.Equal(65, required.Count);

        for (var storyNumber = 1; storyNumber <= 5; storyNumber++)
        {
            var storyId = $"Story-{storyNumber:000}";
            for (var acceptanceCriterion = 1; acceptanceCriterion <= 4; acceptanceCriterion++)
            {
                var acId = $"AC-{acceptanceCriterion}";
                TestAssert.True(
                    Inventory.Any(item => item.StoryId == storyId && item.AcceptanceCriteria.Contains(acId, StringComparer.Ordinal)),
                    $"Closure inventory must deterministically trace {storyId}/{acId} to a concrete file and runner.");
            }
        }
    }

    public static void ClosureValidationRejectsDuplicateMissingZeroDiscoverySkippedAndFailedEvidence()
    {
        TestAssert.Throws<InvalidOperationException>(() => ValidateRegistrationSet(["required"], []));
        TestAssert.Throws<InvalidOperationException>(() => ValidateRegistrationSet(["required"], ["other"]));
        TestAssert.Throws<InvalidOperationException>(() => ValidateRegistrationSet(["required"], ["required", "required"]));
        TestAssert.Throws<InvalidOperationException>(() => ValidateResultSet(["required"], []));
        TestAssert.Throws<InvalidOperationException>(() => ValidateResultSet(
            ["required"],
            [new RunnerResult("required", Passed: true, Skipped: true)]));
        TestAssert.Throws<InvalidOperationException>(() => ValidateResultSet(
            ["required"],
            [new RunnerResult("required", Passed: false, Skipped: false)]));
        TestAssert.Throws<InvalidOperationException>(() => ValidateResultSet(
            ["required"],
            [
                new RunnerResult("required", Passed: true, Skipped: false),
                new RunnerResult("required", Passed: true, Skipped: false)
            ]));
    }

    public static void StoryRequiresIsolatedBoundedGodotEvidenceAndIsComplete()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var story = File.ReadAllText(Path.Combine(repositoryRoot, StoryPath));
        var frontmatterEnd = story.IndexOf("---", 4, StringComparison.Ordinal);
        TestAssert.True(frontmatterEnd > 0, "Story frontmatter must be present.");
        TestAssert.True(
            story[..frontmatterEnd].Contains("status: \"Complete\"", StringComparison.Ordinal),
            "Story-006 must retain its verified Complete status after closure.");

        var acceptanceStart = story.IndexOf("## Acceptance Criteria", StringComparison.Ordinal);
        var implementationStart = story.IndexOf("## Implementation Notes", acceptanceStart, StringComparison.Ordinal);
        TestAssert.True(acceptanceStart >= 0 && implementationStart > acceptanceStart, "Story must retain bounded acceptance criteria.");
        var acceptanceText = story[acceptanceStart..implementationStart];
        TestAssert.Equal(4, Regex.Matches(acceptanceText, @"(?m)^- \[[ xX]\] ").Count);

        var requiredContractMarkers = new[]
        {
            "GF_PD_CLOSURE:PASS",
            "GF_PD_CLOSURE:FAIL",
            "GF_CORE_ONLY_PROBE:PASS",
            "Phase A",
            "Phase B",
            "隔离用户命名空间",
            "正常 DisplayServer",
            "不得使用 `--headless`",
            "有界帧数/超时",
            "PASS/FAIL/NOT RUN",
            "tests/integration/core/ProjectDefaultRuntimeClosureSmokeTests.cs",
            "tests/integration/godot/project_default_runtime_closure_probe.gd",
            "tests/integration/godot/core_only_runtime_probe.gd",
            "ccgs-data/production/qa/evidence/gf-project-default-runtime-wiring-closure.md"
        };
        foreach (var marker in requiredContractMarkers)
        {
            TestAssert.True(story.Contains(marker, StringComparison.Ordinal), $"Story closure contract is missing marker: {marker}");
        }
    }

    public static void ProbeCompileItemStaysOutOfEveryExportConfiguration()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        TestAssert.True(EvaluateProbeCompileItem(repositoryRoot, "Debug", enabled: true), "Debug probe build should include the bridge.");
        TestAssert.True(!EvaluateProbeCompileItem(repositoryRoot, "Debug", enabled: false), "Regular Debug must exclude the bridge.");
        TestAssert.True(!EvaluateProbeCompileItem(repositoryRoot, "ExportDebug", enabled: true), "ExportDebug must exclude the bridge even when enabled.");
        TestAssert.True(!EvaluateProbeCompileItem(repositoryRoot, "ExportRelease", enabled: true), "ExportRelease must exclude the bridge even when enabled.");
    }

    public static void RuntimeHarnessEnforcesIsolationTimeoutAndDurableEvidence()
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var harness = File.ReadAllText(Path.Combine(repositoryRoot, HarnessPath));
        foreach (var marker in new[]
                 {
                     "tempfile.mkdtemp", "directory_fingerprint", "subprocess.run", "timeout=timeout_seconds",
                     "assembly_hash_after != assembly_hash_before", "production_after != production_before",
                     "for phase in (\"A\", \"B\")", "phase-{phase.lower()}.marker.txt",
                     "core-only.marker.txt", "summary.json", "initialize_evidence",
                     "\"status\": \"RUNNING\"", "\"status\": \"FAIL\"",
                     "required_fields", "core-only.console.log",
                     "validate_core_log", "GF_STORY006_HARNESS:PASS"
                 })
        {
            TestAssert.True(harness.Contains(marker, StringComparison.Ordinal), "Story-006 harness is missing guard: " + marker);
        }
    }

    public static void VerifyClosureRunContainsOnePassingStoryInventory()
    {
        ValidateResultSet(_requiredRunnerNames, Results.Values);
    }

    public static void BeginClosureRun(IEnumerable<string> discoveredRunnerNames)
    {
        var repositoryRoot = TestRepository.FindRepositoryRoot();
        var registrations = ReadRunnerRegistrations(repositoryRoot);
        var required = ResolveRequiredRegistrations(registrations).Select(item => item.RunnerName).ToArray();
        var discovered = discoveredRunnerNames.ToArray();
        ValidateRegistrationSet(required, discovered);
        TestAssert.True(
            Array.IndexOf(discovered, CompletionRunnerName) > required.Max(name => Array.IndexOf(discovered, name)),
            "Closure completion runner must execute after every Story 001-005 inventory test.");
        Results.Clear();
        _requiredRunnerNames = required;
    }

    public static void RecordRunnerResult(string runnerName, bool passed)
    {
        if (!Results.TryAdd(runnerName, new RunnerResult(runnerName, passed, Skipped: false)))
        {
            throw new InvalidOperationException($"Runner result was recorded more than once: {runnerName}");
        }
    }

    private static bool EvaluateProbeCompileItem(string repositoryRoot, string configuration, bool enabled)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = repositoryRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        foreach (var argument in new[]
                 {
                     "msbuild", RootProjectPath, "-nologo", "-getItem:Compile",
                     "-property:Configuration=" + configuration,
                     "-property:GF_ENABLE_PD_CLOSURE_PROBE=" + enabled.ToString().ToLowerInvariant()
                 })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start dotnet msbuild.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        try
        {
            process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
        }
        catch (TimeoutException timeout)
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new InvalidOperationException("MSBuild item evaluation timed out.", timeout);
        }
        var output = outputTask.GetAwaiter().GetResult();
        var error = errorTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("MSBuild item evaluation failed: " + error);
        }
        return output.Contains(ProbeBridgePath, StringComparison.Ordinal);
    }

    private static IReadOnlyList<RunnerRegistration> ResolveRequiredRegistrations(
        IReadOnlyList<RunnerRegistration> registrations)
    {
        var required = new List<RunnerRegistration>();
        foreach (var testId in Inventory
                     .SelectMany(target => target.MethodNames.Select(method => $"{target.ClassName}.{method}"))
                     .Distinct(StringComparer.Ordinal))
        {
            var matches = registrations.Where(item => item.TestId == testId).ToArray();
            if (matches.Length != 1)
            {
                throw new InvalidOperationException($"Expected exactly one runner registration for {testId}, found {matches.Length}.");
            }

            required.Add(matches[0]);
        }

        return required;
    }

    private static IReadOnlyList<RunnerRegistration> ReadRunnerRegistrations(string repositoryRoot)
    {
        var program = File.ReadAllText(Path.Combine(repositoryRoot, RunnerPath));
        var listStart = program.IndexOf("var tests = new List<(string Name, Action Test)>", StringComparison.Ordinal);
        var listEnd = program.IndexOf("\n};", listStart, StringComparison.Ordinal);
        if (listStart < 0 || listEnd <= listStart)
        {
            throw new InvalidOperationException("Could not locate the registered runner list.");
        }

        var runnerList = program[listStart..listEnd];
        return Regex.Matches(
                runnerList,
                "\\(\\\"(?<name>[^\\\"]+)\\\",\\s*(?<class>[A-Za-z0-9_]+)\\.(?<method>[A-Za-z0-9_]+)\\)")
            .Select(match => new RunnerRegistration(
                match.Groups["name"].Value,
                $"{match.Groups["class"].Value}.{match.Groups["method"].Value}"))
            .ToArray();
    }

    private static void AssertSourceMethodsMatchInventory(string absolutePath, ClosureInventoryTarget target)
    {
        var source = File.ReadAllText(absolutePath);
        var actualMethods = Regex.Matches(source, @"public static void (?<method>[A-Za-z0-9_]+)\s*\(")
            .Select(match => match.Groups["method"].Value)
            .ToHashSet(StringComparer.Ordinal);
        var expectedMethods = Inventory
            .Where(item => item.SourcePath == target.SourcePath && item.ClassName == target.ClassName)
            .SelectMany(item => item.MethodNames)
            .ToHashSet(StringComparer.Ordinal);
        TestAssert.True(
            actualMethods.SetEquals(expectedMethods),
            $"Closure inventory method map drifted for {target.SourcePath}.");
    }

    private static void ValidateRegistrationSet(
        IEnumerable<string> requiredRunnerNames,
        IEnumerable<string> discoveredRunnerNames)
    {
        var required = requiredRunnerNames.ToArray();
        var discovered = discoveredRunnerNames.ToArray();
        if (required.Length == 0 || discovered.Length == 0)
        {
            throw new InvalidOperationException("Closure test discovery returned zero tests.");
        }

        var duplicate = discovered
            .GroupBy(name => name, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() != 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Runner name is registered more than once: {duplicate.Key}");
        }

        foreach (var name in required)
        {
            if (discovered.Count(candidate => candidate == name) != 1)
            {
                throw new InvalidOperationException($"Required closure runner is missing or duplicated: {name}");
            }
        }
    }

    private static void ValidateResultSet(
        IEnumerable<string> requiredRunnerNames,
        IEnumerable<RunnerResult> observedResults)
    {
        var required = requiredRunnerNames.ToArray();
        var results = observedResults.ToArray();
        if (required.Length == 0 || results.Length == 0)
        {
            throw new InvalidOperationException("Closure run produced zero result evidence.");
        }

        foreach (var name in required)
        {
            var matches = results.Where(item => item.RunnerName == name).ToArray();
            if (matches.Length != 1)
            {
                throw new InvalidOperationException($"Closure result is missing or duplicated: {name}");
            }

            if (matches[0].Skipped || !matches[0].Passed)
            {
                throw new InvalidOperationException($"Closure result is not PASS: {name}");
            }
        }
    }

    private static int CountOccurrences(string value, string search)
    {
        var count = 0;
        var index = 0;
        while ((index = value.IndexOf(search, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += search.Length;
        }

        return count;
    }

    private static string[] FairyGuiMethodNames() =>
    [
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.DefaultFlowSelectsFairyGuiUiFormRouteAndKeepsFallbackSelectable),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.ConfigProfileAndRuntimeOptionSelectRouteWithoutMutatingCoreCatalog),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.UiReadyAudioRunsOnlyAfterCompletedHomeRoute),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.FailureScenariosProduceActionableFallbackDiagnostics),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.CoreOnlyBootAndGodotNativeDefaultFlowRemainPassing),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.ProductionHostAndDefaultFlowSourcesStayInProjectDefaultBoundary),
        nameof(FairyGuiUiFormDefaultFlowIntegrationTests.DefaultGodotDiscoverySelectsUiFormRouteAndExcludesLegacyWalkthrough)
    ];

    private sealed record ClosureInventoryTarget(
        string StoryId,
        IReadOnlyList<string> AcceptanceCriteria,
        string SourcePath,
        string ClassName,
        IReadOnlyList<string> MethodNames);

    private sealed record RunnerRegistration(string RunnerName, string TestId);

    private sealed record RunnerResult(string RunnerName, bool Passed, bool Skipped);
}
