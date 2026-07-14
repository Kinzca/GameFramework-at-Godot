using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Identifies which runtime proof path is blocked by an actionable diagnostic.</summary>
public enum ProjectDefaultDiagnosticBlockerScope
{
    /// <summary>The reusable Core runtime cannot complete boot.</summary>
    CoreBoot,

    /// <summary>Core remains usable, but the ready-to-use Project Default path is degraded.</summary>
    ProjectDefaultPath
}

/// <summary>Plain-value health snapshot for one Project Default runtime capability.</summary>
public sealed record ProjectDefaultCapabilityHealthSnapshot(
    string CapabilityId,
    string ContractTypeName,
    string ImplementationTypeName,
    string Selection,
    string PackageCategory,
    string LifecycleState,
    string CompositionState,
    string DiagnosticCode);

/// <summary>Plain-value settings state for one framework audio group.</summary>
public sealed record ProjectDefaultAudioGroupHealthSnapshot(
    string Group,
    float NormalizedVolume,
    bool Muted);

/// <summary>
/// Read-only Project Default health/debug snapshot projected from the existing service registry and Core contracts.
/// The model never carries Godot or middleware objects.
/// </summary>
public sealed record ProjectDefaultRuntimeHealthSnapshot
{
    /// <summary>Creates an immutable Project Default runtime snapshot.</summary>
    public ProjectDefaultRuntimeHealthSnapshot(
        DateTimeOffset capturedAtUtc,
        IReadOnlyList<ProjectDefaultCapabilityHealthSnapshot>? capabilities,
        string? activeProcedureId,
        string? activeSceneKey,
        string? activeLocaleId,
        long inputSnapshotVersion,
        IReadOnlyList<ProjectDefaultAudioGroupHealthSnapshot>? audioGroups,
        bool settingsReady,
        bool settingsPersistenceReady,
        int recentCapabilityOperationCount)
    {
        if (inputSnapshotVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(inputSnapshotVersion));
        }

        if (recentCapabilityOperationCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(recentCapabilityOperationCount));
        }

        CapturedAtUtc = capturedAtUtc.ToUniversalTime();
        Capabilities = Array.AsReadOnly((capabilities ?? []).ToArray());
        ActiveProcedureId = Normalize(activeProcedureId);
        ActiveSceneKey = Normalize(activeSceneKey);
        ActiveLocaleId = Normalize(activeLocaleId);
        InputSnapshotVersion = inputSnapshotVersion;
        AudioGroups = Array.AsReadOnly((audioGroups ?? []).ToArray());
        SettingsReady = settingsReady;
        SettingsPersistenceReady = settingsPersistenceReady;
        RecentCapabilityOperationCount = recentCapabilityOperationCount;
    }

    /// <summary>UTC time used for this on-demand capture.</summary>
    public DateTimeOffset CapturedAtUtc { get; }

    /// <summary>Flow, UI, Audio, and Input implementation/lifecycle descriptors.</summary>
    public IReadOnlyList<ProjectDefaultCapabilityHealthSnapshot> Capabilities { get; }

    /// <summary>Active Procedure id, or an empty value when unavailable.</summary>
    public string ActiveProcedureId { get; }

    /// <summary>Active scene key, or an empty value when unavailable.</summary>
    public string ActiveSceneKey { get; }

    /// <summary>Active locale id, or an empty value when unavailable.</summary>
    public string ActiveLocaleId { get; }

    /// <summary>Last adapter-owned input snapshot version.</summary>
    public long InputSnapshotVersion { get; }

    /// <summary>Current plain audio group states.</summary>
    public IReadOnlyList<ProjectDefaultAudioGroupHealthSnapshot> AudioGroups { get; }

    /// <summary>Whether GF-SETTINGS completed lifecycle initialization.</summary>
    public bool SettingsReady { get; }

    /// <summary>Whether GF-SETTINGS is backed by a persistence store.</summary>
    public bool SettingsPersistenceReady { get; }

    /// <summary>Number of bounded Project Default operation records visible at capture time.</summary>
    public int RecentCapabilityOperationCount { get; }

    private static string Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
}

/// <summary>Captures Project Default diagnostics as a plain projection of existing runtime truth.</summary>
public static class ProjectDefaultRuntimeDiagnosticsCapture
{
    private static readonly (ProjectDefaultRuntimeCapability Capability, Type ContractType)[] CapabilityContracts =
    [
        (ProjectDefaultRuntimeCapability.Flow, typeof(IDefaultStartupSettingsState)),
        (ProjectDefaultRuntimeCapability.Ui, typeof(IUiService)),
        (ProjectDefaultRuntimeCapability.Audio, typeof(IAudioService)),
        (ProjectDefaultRuntimeCapability.Input, typeof(IInputService))
    ];

    /// <summary>Captures current state without mutating services or traversing the Godot scene tree.</summary>
    public static ProjectDefaultRuntimeHealthSnapshot Capture(
        IServiceRegistry services,
        DateTimeOffset? capturedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var capturedAt = (capturedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        services.TryGet<ProjectDefaultRuntimeComposition>(out var composition);
        var compositionByCapability = composition?.Capabilities.ToDictionary(item => item.Capability);

        var capabilities = CapabilityContracts
            .Select(pair => CaptureCapability(services, compositionByCapability, pair.Capability, pair.ContractType))
            .ToArray();

        var procedureId = services.TryGet<IProcedureService>(out var procedureService)
            ? procedureService.CurrentProcedureId
            : string.Empty;
        var sceneKey = services.TryGet<ISceneService>(out var sceneService)
            ? sceneService.ActiveSceneKey
            : string.Empty;
        var localeId = services.TryGet<ILocalizationService>(out var localizationService)
            ? localizationService.CurrentLocaleId
            : string.Empty;
        var inputVersion = services.TryGet<IInputService>(out var inputService) && inputService is IInputFrameUpdater updater
            ? updater.SnapshotVersion
            : 0L;
        var audioGroups = services.TryGet<IAudioService>(out var audioService)
            ? audioService.GroupStates
                .OrderBy(state => state.Group)
                .Select(state => new ProjectDefaultAudioGroupHealthSnapshot(
                    state.Group.ToString(),
                    state.NormalizedVolume,
                    state.Muted))
                .ToArray()
            : [];

        var settings = services.TryGet<ISettingsService>(out var settingsService)
            ? settingsService.GetHealthSnapshot()
            : null;
        var operationCount = services.TryGet<IProjectDefaultCapabilityOperationStore>(out var operationStore)
            ? operationStore.Recent.Count
            : 0;

        return new ProjectDefaultRuntimeHealthSnapshot(
            capturedAt,
            capabilities,
            procedureId,
            sceneKey,
            localeId,
            inputVersion,
            audioGroups,
            settings?.Ready ?? false,
            settings?.UsesPersistenceStore ?? false,
            operationCount);
    }

    private static ProjectDefaultCapabilityHealthSnapshot CaptureCapability(
        IServiceRegistry services,
        IReadOnlyDictionary<ProjectDefaultRuntimeCapability, ProjectDefaultRuntimeCapabilityDescriptor>? composition,
        ProjectDefaultRuntimeCapability capability,
        Type contractType)
    {
        var descriptor = services.Descriptors.SingleOrDefault(item => item.ServiceType == contractType);
        ProjectDefaultRuntimeCapabilityDescriptor? compositionDescriptor = null;
        if (composition is not null)
        {
            composition.TryGetValue(capability, out compositionDescriptor);
        }

        return new ProjectDefaultCapabilityHealthSnapshot(
            capability.ToString(),
            contractType.FullName ?? contractType.Name,
            descriptor is null ? string.Empty : descriptor.ImplementationType.FullName ?? descriptor.ImplementationType.Name,
            compositionDescriptor?.Selection.ToString() ?? ProjectDefaultRuntimeSelection.Unavailable.ToString(),
            descriptor?.Category.ToString() ?? "Unavailable",
            descriptor?.State.ToString() ?? "Unavailable",
            compositionDescriptor?.State.ToString() ?? ProjectDefaultRuntimeCapabilityState.Failed.ToString(),
            compositionDescriptor?.DiagnosticCode ?? string.Empty);
    }
}

/// <summary>GF-LOG health reporter for the Project Default proof path.</summary>
public sealed class ProjectDefaultRuntimeDiagnosticsReporter : IDiagnosticReporter
{
    /// <summary>Stable GF-LOG reporter identifier consumed by GF-DEBUG.</summary>
    public const string StableReporterId = "gf.project_default.runtime_health";

    /// <summary>Stable owning systems identifier for Project Default runtime diagnostics.</summary>
    public const string StableSystemId = "GF-DEFAULT-*";

    private readonly IServiceRegistry _services;

    /// <summary>Creates a reporter that reads only service registry and Core contract snapshots.</summary>
    public ProjectDefaultRuntimeDiagnosticsReporter(IServiceRegistry services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    /// <inheritdoc />
    public string ReporterId => StableReporterId;

    /// <inheritdoc />
    public string SystemId => StableSystemId;

    /// <inheritdoc />
    public HealthCheckResult CheckHealth(HealthCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var diagnostics = new List<FrameworkDiagnosticRecord>();

        foreach (var descriptor in _services.Descriptors
                     .Where(item => item.RequiredForCoreBoot && item.State != ServiceLifecycleState.Ready))
        {
            diagnostics.Add(CreateDiagnostic(
                "gf.project_default.health.core_service_not_ready",
                "GF-SERVICES",
                descriptor.ServiceType.FullName ?? descriptor.ServiceType.Name,
                "Required Core service lifecycle is Ready.",
                descriptor.State.ToString(),
                "Repair the Required Core registration or initialization failure before boot validation.",
                ProjectDefaultDiagnosticBlockerScope.CoreBoot,
                context.CapturedAtUtc));
        }

        var snapshot = ProjectDefaultRuntimeDiagnosticsCapture.Capture(_services, context.CapturedAtUtc);
        foreach (var capability in snapshot.Capabilities.Where(item =>
                     !string.Equals(item.CompositionState, ProjectDefaultRuntimeCapabilityState.Ready.ToString(), StringComparison.Ordinal)))
        {
            diagnostics.Add(CreateDiagnostic(
                string.IsNullOrWhiteSpace(capability.DiagnosticCode)
                    ? "gf.project_default.health.capability_not_ready"
                    : capability.DiagnosticCode,
                "GF-PROJECT-DEFAULT",
                capability.CapabilityId,
                "Selected Project Default capability lifecycle is Ready.",
                $"selection={capability.Selection}; category={capability.PackageCategory}; lifecycle={capability.LifecycleState}; composition={capability.CompositionState}",
                "Install or repair the default adapter, or register an approved explicit replacement during extension composition.",
                ProjectDefaultDiagnosticBlockerScope.ProjectDefaultPath,
                context.CapturedAtUtc));
        }

        var status = diagnostics.Any(item => item.BlocksBoot)
            ? HealthStatus.Failed
            : diagnostics.Count > 0
                ? HealthStatus.Degraded
                : HealthStatus.Healthy;
        return new HealthCheckResult(
            ReporterId,
            SystemId,
            status,
            diagnostics.Count == 0
                ? "Project Default Flow, UI, Audio, and Input are Ready."
                : $"Project Default health has {diagnostics.Count} actionable issue(s).",
            diagnostics);
    }

    private static FrameworkDiagnosticRecord CreateDiagnostic(
        string code,
        string owner,
        string subject,
        string expected,
        string actual,
        string nextAction,
        ProjectDefaultDiagnosticBlockerScope scope,
        DateTimeOffset capturedAtUtc)
    {
        var blocksCoreBoot = scope == ProjectDefaultDiagnosticBlockerScope.CoreBoot;
        return new FrameworkDiagnosticRecord(
            blocksCoreBoot ? FrameworkDiagnosticSeverity.Error : FrameworkDiagnosticSeverity.Warning,
            code,
            owner,
            "Runtime capability is not Ready",
            $"{subject} is not Ready for {scope}.",
            [new FrameworkDiagnosticAction("Resolve runtime capability", nextAction)],
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["owner"] = owner,
                ["expected"] = expected,
                ["actual"] = actual,
                ["nextAction"] = nextAction,
                ["scope"] = scope.ToString(),
                ["subject"] = subject
            },
            ["ADR-0002", "ADR-0016"],
            ["TR-game-concept-003", "TR-game-concept-004", "TR-systems-index-002", "TR-systems-index-017", "TR-systems-index-021"],
            capturedAtUtc,
            blocksCoreBoot,
            FrameworkDiagnosticAudience.Developer);
    }
}

internal static class ProjectDefaultRuntimeDebugSectionBuilder
{
    public const string SectionId = "project_default";

    public static RuntimeDebugPanelSection Build(
        ProjectDefaultRuntimeHealthSnapshot snapshot,
        HealthCheckResult health)
    {
        var rows = new List<RuntimeDebugPanelRow>();
        foreach (var capability in snapshot.Capabilities)
        {
            var ready = string.Equals(
                capability.CompositionState,
                ProjectDefaultRuntimeCapabilityState.Ready.ToString(),
                StringComparison.Ordinal);
            var rowId = $"project_default.capability.{capability.CapabilityId.ToLowerInvariant()}";
            rows.Add(new RuntimeDebugPanelRow(
                rowId,
                capability.CapabilityId,
                ready ? RuntimeDebugPanelStatus.Visible : RuntimeDebugPanelStatus.Degraded,
                [
                    RuntimeDebugPanelValue.Plain(rowId + ".implementation", "Implementation", capability.ImplementationTypeName),
                    RuntimeDebugPanelValue.Plain(rowId + ".selection", "Selection", capability.Selection),
                    RuntimeDebugPanelValue.Plain(rowId + ".category", "Package Category", capability.PackageCategory),
                    RuntimeDebugPanelValue.Plain(rowId + ".lifecycle", "Lifecycle", capability.LifecycleState, RuntimeDebugPanelValueKind.Status),
                    RuntimeDebugPanelValue.Plain(rowId + ".composition", "Composition", capability.CompositionState, RuntimeDebugPanelValueKind.Status)
                ],
                updatedAtUtc: snapshot.CapturedAtUtc));
        }

        rows.Add(new RuntimeDebugPanelRow(
            "project_default.runtime_state",
            "Runtime State",
            health.Status == HealthStatus.Healthy ? RuntimeDebugPanelStatus.Visible : RuntimeDebugPanelStatus.Degraded,
            [
                RuntimeDebugPanelValue.Plain("project_default.active_procedure", "Active Procedure", snapshot.ActiveProcedureId),
                RuntimeDebugPanelValue.Plain("project_default.active_scene", "Active Scene", snapshot.ActiveSceneKey),
                RuntimeDebugPanelValue.Plain("project_default.active_locale", "Active Locale", snapshot.ActiveLocaleId),
                RuntimeDebugPanelValue.Plain("project_default.input_snapshot_version", "Input Snapshot Version", snapshot.InputSnapshotVersion.ToString(), RuntimeDebugPanelValueKind.Number),
                RuntimeDebugPanelValue.Plain("project_default.settings_ready", "Settings Ready", Format(snapshot.SettingsReady), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain("project_default.settings_persistence", "Settings Persistence", Format(snapshot.SettingsPersistenceReady), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain("project_default.operation_count", "Recent Operations", snapshot.RecentCapabilityOperationCount.ToString(), RuntimeDebugPanelValueKind.Count)
            ],
            updatedAtUtc: snapshot.CapturedAtUtc));

        foreach (var group in snapshot.AudioGroups)
        {
            var rowId = "project_default.audio_group." + group.Group.ToLowerInvariant();
            rows.Add(new RuntimeDebugPanelRow(
                rowId,
                "Audio " + group.Group,
                RuntimeDebugPanelStatus.Visible,
                [
                    RuntimeDebugPanelValue.Plain(rowId + ".volume", "Volume", group.NormalizedVolume.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), RuntimeDebugPanelValueKind.Number),
                    RuntimeDebugPanelValue.Plain(rowId + ".muted", "Muted", Format(group.Muted), RuntimeDebugPanelValueKind.Boolean)
                ],
                updatedAtUtc: snapshot.CapturedAtUtc));
        }

        foreach (var diagnostic in health.Diagnostics)
        {
            var index = rows.Count;
            var rowId = $"project_default.diagnostic.{index}";
            rows.Add(new RuntimeDebugPanelRow(
                rowId,
                diagnostic.Code,
                diagnostic.BlocksBoot ? RuntimeDebugPanelStatus.Failed : RuntimeDebugPanelStatus.Degraded,
                [
                    RuntimeDebugPanelValue.Plain(rowId + ".owner", "Owner", Value(diagnostic, "owner")),
                    RuntimeDebugPanelValue.Plain(rowId + ".expected", "Expected", Value(diagnostic, "expected")),
                    RuntimeDebugPanelValue.Plain(rowId + ".actual", "Actual", Value(diagnostic, "actual")),
                    RuntimeDebugPanelValue.Plain(rowId + ".next_action", "Next Action", Value(diagnostic, "nextAction")),
                    RuntimeDebugPanelValue.Plain(rowId + ".scope", "Scope", Value(diagnostic, "scope"), RuntimeDebugPanelValueKind.Status)
                ],
                updatedAtUtc: snapshot.CapturedAtUtc));
        }

        return new RuntimeDebugPanelSection(
            SectionId,
            "Project Default",
            health.Status switch
            {
                HealthStatus.Healthy => RuntimeDebugPanelStatus.Visible,
                HealthStatus.Failed => RuntimeDebugPanelStatus.Failed,
                _ => RuntimeDebugPanelStatus.Degraded
            },
            rows,
            summary: health.Summary,
            updatedAtUtc: snapshot.CapturedAtUtc);
    }

    private static string Value(FrameworkDiagnosticRecord diagnostic, string key) =>
        diagnostic.Context.TryGetValue(key, out var value) ? value : string.Empty;

    private static string Format(bool value) => value ? "true" : "false";
}
