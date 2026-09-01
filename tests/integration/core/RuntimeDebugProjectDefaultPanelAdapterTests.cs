using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class RuntimeDebugProjectDefaultPanelAdapterTests
{
    private const string EvidenceRelativePath = "ccgs-data/production/qa/evidence/gf-debugger-runtime-panel.md";
    private const string StoryRelativePath = "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/story-004-project-default-runtime-debug-panel-adapter.md";
    private const string EpicRelativePath = "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/EPIC.md";

    public static void ProjectDefaultAdapterOpensRefreshesAndClosesReadOnlyPanel()
    {
        var host = new RecordingRuntimeDebugPanelHost();
        var adapter = CreateAdapter(host, out var diagnostics, out _);
        diagnostics.Warn("gf.debug.panel.test_warning", "Runtime debug panel test warning.");

        var opened = adapter.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
        diagnostics.Error("gf.debug.panel.test_error", "Runtime debug panel test error after open.");
        var refreshed = adapter.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
        var closed = adapter.CloseAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(opened.Succeeded, opened.Message);
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Opened, opened.Status);
        TestAssert.True(refreshed.Succeeded, refreshed.Message);
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Refreshed, refreshed.Status);
        TestAssert.True(closed.Succeeded, closed.Message);
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Closed, closed.Status);
        TestAssert.True(!adapter.IsOpen, "Adapter should not keep the panel open after close.");
        TestAssert.Equal(1, host.OpenReports.Count);
        TestAssert.Equal(1, host.RefreshReports.Count);
        TestAssert.Equal(1, host.CloseCount);
        AssertRequiredSections(refreshed.Report!);
        TestAssert.True(ContainsDiagnosticCode(refreshed.Report!, "gf.debug.panel.test_error"), "Refresh should capture a fresh diagnostics report.");
        AssertReadOnly(refreshed.Report!);
    }

    public static void ProjectDefaultAdapterDocumentsLocalDevelopmentPathAndAvoidsCoreDependency()
    {
        var rootRuntimeSource = ReadRepositoryFile("src/GameFramework.Runtime.Core/Runtime/FrameworkRootRuntime.cs");
        var rootSource = ReadRepositoryFile("src/GameFramework.Runtime.Godot/Runtime/GameFrameworkRoot.cs");

        RequireDoesNotContain(
            rootRuntimeSource,
            "ProjectDefaultRuntimeDebugPanel",
            "Core root runtime should not register or require the Project Default debug panel adapter.");
        RequireDoesNotContain(
            rootSource,
            "ProjectDefaultRuntimeDebugPanel",
            "Core GameFrameworkRoot should not know about the Project Default debug panel adapter.");

        var evidence = ReadRepositoryFile(EvidenceRelativePath);
        RequireContains(evidence, "Current implementation result: `GF_DEBUGGER_STORY_004_PROJECT_DEFAULT_PANEL_READY`", "Evidence should record the Story 004 result.");
        RequireContains(evidence, "`ProjectDefaultRuntimeDebugPanelReportSource.FromContext(root.Context, root.CaptureRuntimeProbeSnapshot)`", "Evidence should document the local-development report source path.");
        RequireContains(evidence, "`ProjectDefaultRuntimeDebugPanelAdapter.OpenAsync()`", "Evidence should document open path.");
        RequireContains(evidence, "`ProjectDefaultRuntimeDebugPanelAdapter.RefreshAsync()`", "Evidence should document refresh path.");
        RequireContains(evidence, "`ProjectDefaultRuntimeDebugPanelAdapter.CloseAsync()`", "Evidence should document close path.");
        RequireContains(evidence, "Godot editor manual visual walkthrough: `NOT RUN`", "Evidence should not claim manual visual proof.");
        RequireContains(evidence, "Core boot dependency: `NONE`", "Evidence should state Core boot independence.");
    }

    public static void ProjectDefaultAdapterHandlesDisabledAndHostFailureWithoutMutatingCore()
    {
        var disabled = CreateAdapter(
            new RecordingRuntimeDebugPanelHost(),
            out _,
            out _,
            new ProjectDefaultRuntimeDebugPanelOptions(enabled: false));
        var disabledOpen = disabled.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!disabledOpen.Succeeded, "Disabled panel should not open.");
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Disabled, disabledOpen.Status);
        TestAssert.Equal("gf.debug.panel.disabled", disabledOpen.ErrorCode);

        var failingHost = new RecordingRuntimeDebugPanelHost
        {
            NextOpenResult = ProjectDefaultRuntimeDebugPanelHostResult.Failed(
                "gf.debug.panel.host.test_failed",
                "Test host failed.")
        };
        var failing = CreateAdapter(failingHost, out _, out _);
        var failedOpen = failing.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
        var refreshWithoutOpen = failing.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!failedOpen.Succeeded, "Host failure should fail only the panel open request.");
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Failed, failedOpen.Status);
        TestAssert.Equal("gf.debug.panel.host.test_failed", failedOpen.ErrorCode);
        TestAssert.True(!failing.IsOpen, "Failed host open should not leave an adapter-owned panel.");
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.NotOpen, refreshWithoutOpen.Status);
    }

    public static void ProjectDefaultAdapterSerializesConcurrentOpenRequests()
    {
        var host = new BlockingOpenRuntimeDebugPanelHost();
        var adapter = CreateAdapter(host, out _, out _);

        var firstOpen = adapter.OpenAsync(CancellationToken.None);
        host.FirstOpenStarted.Task.GetAwaiter().GetResult();
        var secondOpen = adapter.OpenAsync(CancellationToken.None);

        TestAssert.True(!secondOpen.IsCompleted, "Second open should wait for the in-flight open operation.");
        host.AllowFirstOpen.SetResult(true);
        var opened = firstOpen.GetAwaiter().GetResult();
        var alreadyOpen = secondOpen.GetAwaiter().GetResult();

        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Opened, opened.Status);
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.AlreadyOpen, alreadyOpen.Status);
        TestAssert.Equal(opened.PanelId, alreadyOpen.PanelId);
        TestAssert.Equal(1, host.OpenAttempts);
        TestAssert.Equal(1, host.OpenReports.Count);
        TestAssert.Equal(1, host.ActivePanelCount);
        TestAssert.True(adapter.IsOpen, "Adapter should own exactly one panel after concurrent open requests.");
    }

    public static void ProjectDefaultAdapterConvertsHostExceptionsToFailedResults()
    {
        var throwingOpenHost = new ExceptionRuntimeDebugPanelHost { ThrowOnOpen = true };
        var throwingOpenAdapter = CreateAdapter(throwingOpenHost, out _, out _);
        var failedOpen = throwingOpenAdapter.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Failed, failedOpen.Status);
        TestAssert.Equal("gf.debug.panel.host_exception", failedOpen.ErrorCode);
        TestAssert.True(!failedOpen.Message.Contains("/Users/", StringComparison.Ordinal), "Host exception details should not leak local paths.");
        TestAssert.True(!throwingOpenAdapter.IsOpen, "Open exceptions should not leave an adapter-owned panel.");

        var host = new ExceptionRuntimeDebugPanelHost();
        var adapter = CreateAdapter(host, out _, out _);
        var opened = adapter.OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(opened.Succeeded, opened.Message);

        host.ThrowOnRefresh = true;
        var failedRefresh = adapter.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Failed, failedRefresh.Status);
        TestAssert.Equal("gf.debug.panel.host_exception", failedRefresh.ErrorCode);
        TestAssert.True(adapter.IsOpen, "Refresh exceptions should keep the existing panel open for retry or close.");

        host.ThrowOnClose = true;
        var failedClose = adapter.CloseAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.Equal(ProjectDefaultRuntimeDebugPanelOperationStatus.Failed, failedClose.Status);
        TestAssert.Equal("gf.debug.panel.host_exception", failedClose.ErrorCode);
        TestAssert.True(adapter.IsOpen, "Close exceptions should keep adapter state so a later close can retry.");
    }

    public static void StoryAndEpicReferenceRuntimeDebugPanelEvidence()
    {
        var story = ReadRepositoryFile(StoryRelativePath);
        var epic = ReadRepositoryFile(EpicRelativePath);

        RequireContains(story, EvidenceRelativePath, "Story should cite the runtime debug panel evidence.");
        RequireContains(story, "tests/integration/core/RuntimeDebugProjectDefaultPanelAdapterTests.cs", "Story should cite the interaction test.");
        RequireContains(story, "**Status**: [x] Created and passing locally", "Story test evidence should be marked created.");
        RequireContains(story, "Current implementation result: `GF_DEBUGGER_STORY_004_PROJECT_DEFAULT_PANEL_READY`", "Story should record implementation result.");
        RequireContains(epic, "004 | [Project Default Runtime Debug Panel Adapter]", "Epic should keep Story 004 listed.");
        TestAssert.True(
            epic.Contains("| 004 | [Project Default Runtime Debug Panel Adapter](story-004-project-default-runtime-debug-panel-adapter.md) | UI | In Progress |", StringComparison.Ordinal) ||
            epic.Contains("| 004 | [Project Default Runtime Debug Panel Adapter](story-004-project-default-runtime-debug-panel-adapter.md) | UI | Complete |", StringComparison.Ordinal),
            "Epic should reflect Story 004 as active or complete.");
    }

    private static ProjectDefaultRuntimeDebugPanelAdapter CreateAdapter(
        IProjectDefaultRuntimeDebugPanelHost host,
        out DiagnosticsService diagnostics,
        out ServiceRegistry registry,
        ProjectDefaultRuntimeDebugPanelOptions? options = null)
    {
        diagnostics = new DiagnosticsService();
        registry = new ServiceRegistry();
        registry.Register<IDiagnosticsService>(
            diagnostics,
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IUiService>(
            new FallbackUiService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.Core,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        var snapshotRegistry = registry;

        var source = new ProjectDefaultRuntimeDebugPanelReportSource(
            diagnostics,
            snapshotRegistry,
            () => new FrameworkRuntimeProbeSnapshot(
                RootInstantiated: true,
                BootState: FrameworkBootState.Booted.ToString(),
                ServiceDescriptorCount: snapshotRegistry.Descriptors.Count,
                RequiredCoreServiceDescriptorCount: snapshotRegistry.Descriptors.Count(descriptor => descriptor.RequiredForCoreBoot),
                ProjectDefaultServiceDescriptorCount: snapshotRegistry.Descriptors.Count(descriptor => descriptor.Category == FrameworkPackageCategory.ProjectDefault),
                ProcedureServiceAvailable: false,
                CurrentProcedureId: string.Empty,
                ProjectDefaultProcedureCount: 0,
                ConfigServiceAvailable: false,
                ConfigLoaded: false,
                ResourceServiceAvailable: false,
                UiServiceAvailable: true));

        return new ProjectDefaultRuntimeDebugPanelAdapter(
            source,
            host,
            new TestVersionService(VersionBuildMode.Development),
            options,
            () => Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"));
    }

    private static void AssertRequiredSections(RuntimeDebugPanelReport report)
    {
        TestAssert.Equal("gf-debug.project-default", report.Source);
        RequireSection(report, RuntimeDebugPanelSectionIds.Boot);
        RequireSection(report, RuntimeDebugPanelSectionIds.Health);
        RequireSection(report, RuntimeDebugPanelSectionIds.Diagnostics);
        RequireSection(report, RuntimeDebugPanelSectionIds.Services);
        RequireSection(report, RuntimeDebugPanelSectionIds.Ui);
        TestAssert.True(report.Sections.Count >= 8, "Project Default report should include service/module sections beyond diagnostics.");
    }

    private static void AssertReadOnly(RuntimeDebugPanelReport report)
    {
        var allowedActions = new[]
        {
            RuntimeDebugPanelActionKind.Inspect,
            RuntimeDebugPanelActionKind.Copy,
            RuntimeDebugPanelActionKind.OpenDocument,
            RuntimeDebugPanelActionKind.Refresh,
            RuntimeDebugPanelActionKind.Unsupported
        };
        var actions = report.Sections.SelectMany(section => section.Actions)
            .Concat(report.Sections.SelectMany(section => section.Rows).SelectMany(row => row.Actions))
            .ToArray();

        TestAssert.True(
            actions.All(action => allowedActions.Contains(action.Kind)),
            "Runtime debug panel v1 should expose read-only action metadata only.");
        TestAssert.True(
            actions.All(action => !action.ActionId.Contains("mutate", StringComparison.OrdinalIgnoreCase) &&
                !action.ActionId.Contains("replace", StringComparison.OrdinalIgnoreCase) &&
                !action.ActionId.Contains("reset", StringComparison.OrdinalIgnoreCase)),
            "Runtime debug panel action ids should not expose mutation commands.");
    }

    private static RuntimeDebugPanelSection RequireSection(RuntimeDebugPanelReport report, string sectionId)
    {
        var section = report.Sections.FirstOrDefault(item => item.SectionId == sectionId);
        TestAssert.True(section is not null, "Missing runtime debug panel section: " + sectionId);
        TestAssert.True(section!.Rows.Count > 0, "Runtime debug panel section should render rows: " + sectionId);
        return section;
    }

    private static bool ContainsDiagnosticCode(RuntimeDebugPanelReport report, string code)
    {
        return report.Sections
            .SelectMany(section => section.Rows)
            .SelectMany(row => row.Values)
            .Any(value => string.Equals(value.DisplayValue, code, StringComparison.Ordinal));
    }

    private static string ReadRepositoryFile(string relativePath)
    {
        var root = TestRepository.FindRepositoryRoot();
        return File.ReadAllText(Path.Combine(root, relativePath));
    }

    private static void RequireContains(string source, string expected, string message)
    {
        TestAssert.True(source.Contains(expected, StringComparison.Ordinal), message + " Missing: " + expected);
    }

    private static void RequireDoesNotContain(string source, string unexpected, string message)
    {
        TestAssert.True(!source.Contains(unexpected, StringComparison.Ordinal), message + " Unexpected: " + unexpected);
    }

    private sealed class RecordingRuntimeDebugPanelHost : IProjectDefaultRuntimeDebugPanelHost
    {
        private readonly HashSet<Guid> _openPanels = [];

        public ProjectDefaultRuntimeDebugPanelHostResult? NextOpenResult { get; init; }

        public string HostName => "recording.runtime_debug_panel";

        public int ActivePanelCount => _openPanels.Count;

        public List<RuntimeDebugPanelReport> OpenReports { get; } = [];

        public List<RuntimeDebugPanelReport> RefreshReports { get; } = [];

        public int CloseCount { get; private set; }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
            Guid panelId,
            string panelTitle,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (NextOpenResult is not null)
            {
                return Task.FromResult(NextOpenResult);
            }

            _openPanels.Add(panelId);
            OpenReports.Add(report);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Opened());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
            Guid panelId,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openPanels.Contains(panelId))
            {
                return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.UnknownPanel());
            }

            RefreshReports.Add(report);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_openPanels.Remove(panelId))
            {
                return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.UnknownPanel());
            }

            CloseCount++;
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openPanels.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class BlockingOpenRuntimeDebugPanelHost : IProjectDefaultRuntimeDebugPanelHost
    {
        private readonly HashSet<Guid> _openPanels = [];
        private int _openAttempts;

        public string HostName => "blocking.runtime_debug_panel";

        public int ActivePanelCount => _openPanels.Count;

        public int OpenAttempts => _openAttempts;

        public TaskCompletionSource<bool> FirstOpenStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> AllowFirstOpen { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<RuntimeDebugPanelReport> OpenReports { get; } = [];

        public async Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
            Guid panelId,
            string panelTitle,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var attempt = Interlocked.Increment(ref _openAttempts);
            if (attempt == 1)
            {
                FirstOpenStarted.SetResult(true);
                await AllowFirstOpen.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            _openPanels.Add(panelId);
            OpenReports.Add(report);
            return ProjectDefaultRuntimeDebugPanelHostResult.Opened();
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
            Guid panelId,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openPanels.Remove(panelId);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openPanels.Clear();
            return Task.CompletedTask;
        }
    }

    private sealed class ExceptionRuntimeDebugPanelHost : IProjectDefaultRuntimeDebugPanelHost
    {
        private readonly HashSet<Guid> _openPanels = [];

        public string HostName => "exception.runtime_debug_panel";

        public int ActivePanelCount => _openPanels.Count;

        public bool ThrowOnOpen { get; init; }

        public bool ThrowOnRefresh { get; set; }

        public bool ThrowOnClose { get; set; }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> OpenAsync(
            Guid panelId,
            string panelTitle,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnOpen)
            {
                throw new InvalidOperationException("Host open exception at /Users/local/project.");
            }

            _openPanels.Add(panelId);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Opened());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> RefreshAsync(
            Guid panelId,
            RuntimeDebugPanelReport report,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnRefresh)
            {
                throw new InvalidOperationException("Host refresh exception at /Users/local/project.");
            }

            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Refreshed());
        }

        public Task<ProjectDefaultRuntimeDebugPanelHostResult> CloseAsync(Guid panelId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ThrowOnClose)
            {
                throw new InvalidOperationException("Host close exception at /Users/local/project.");
            }

            _openPanels.Remove(panelId);
            return Task.FromResult(ProjectDefaultRuntimeDebugPanelHostResult.Closed());
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _openPanels.Clear();
            return Task.CompletedTask;
        }
    }
}
