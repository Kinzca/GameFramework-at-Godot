namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Builds GF-DEBUG service registry and runtime module sections from the active service registry.
/// </summary>
public static class RuntimeDebugServiceSectionBuilder
{
    private static readonly IReadOnlyList<RuntimeDebugModuleDescriptor> ModuleDescriptors =
        Array.AsReadOnly(
        [
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Procedure, "Procedure", [typeof(IProcedureService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Scene, "Scene", [typeof(ISceneService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Config, "Config", [typeof(IConfigService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Resource, "Resource", [typeof(IResourceService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Ui, "UI", [typeof(IUiService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Localization, "Localization", []),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Audio, "Audio", [typeof(IAudioService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Input, "Input", [typeof(IInputService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Camera, "Camera", [typeof(ICameraService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Timer, "Timer", [typeof(ITimerService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Pool, "Pool", [typeof(IObjectPoolService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Settings, "Settings", [typeof(ISettingsService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Version, "Version", [typeof(IVersionService)]),
            new RuntimeDebugModuleDescriptor(RuntimeDebugPanelSectionIds.Build, "Build", []),
            new RuntimeDebugModuleDescriptor(
                RuntimeDebugPanelSectionIds.Network,
                "Network",
                [typeof(INetworkHealthService), typeof(INetworkRequestService), typeof(IDownloadService), typeof(IRealtimeConnectionService)])
        ]);

    /// <summary>Builds service registry and runtime module sections from the provided registry.</summary>
    public static RuntimeDebugPanelReport Build(
        IServiceRegistry serviceRegistry,
        DateTimeOffset? capturedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(serviceRegistry);

        var capturedAt = (capturedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var descriptors = serviceRegistry.Descriptors
            .OrderBy(descriptor => FormatType(descriptor.ServiceType), StringComparer.Ordinal)
            .ToArray();
        var sections = new List<RuntimeDebugPanelSection>
        {
            BuildServicesSection(descriptors, capturedAt)
        };

        foreach (var module in ModuleDescriptors)
        {
            sections.Add(BuildModuleSection(module, serviceRegistry, descriptors, capturedAt));
        }

        return new RuntimeDebugPanelReport(capturedAt, sections, "gf-debug.services");
    }

    private static RuntimeDebugPanelSection BuildServicesSection(
        IReadOnlyList<ServiceDescriptor> descriptors,
        DateTimeOffset capturedAtUtc)
    {
        if (descriptors.Count == 0)
        {
            return new RuntimeDebugPanelSection(
                RuntimeDebugPanelSectionIds.Services,
                "Service Registry",
                RuntimeDebugPanelStatus.Unsupported,
                [
                    new RuntimeDebugPanelRow(
                        "services.empty",
                        "Service Registry",
                        RuntimeDebugPanelStatus.Unsupported,
                        [
                            RuntimeDebugPanelValue.Plain("services.empty.status", "Status", "No services registered."),
                            RuntimeDebugPanelValue.Plain("services.empty.count", "Count", "0", RuntimeDebugPanelValueKind.Number)
                        ],
                        updatedAtUtc: capturedAtUtc)
                ],
                summary: "No service descriptors are available.",
                updatedAtUtc: capturedAtUtc);
        }

        var rows = new List<RuntimeDebugPanelRow>
        {
            new(
                "services.summary",
                "Service Registry Summary",
                AggregateServiceSectionStatus(descriptors),
                [
                    RuntimeDebugPanelValue.Plain("services.summary.total", "Total", descriptors.Count.ToString(), RuntimeDebugPanelValueKind.Number),
                    RuntimeDebugPanelValue.Plain(
                        "services.summary.required_core",
                        "Required Core",
                        descriptors.Count(descriptor => descriptor.RequiredForCoreBoot).ToString(),
                        RuntimeDebugPanelValueKind.Number),
                    RuntimeDebugPanelValue.Plain(
                        "services.summary.replaceable_slots",
                        "Replaceable Slots",
                        descriptors.Count(descriptor => descriptor.ReplaceableAdapterSlot).ToString(),
                        RuntimeDebugPanelValueKind.Number),
                    RuntimeDebugPanelValue.Plain(
                        "services.summary.failed",
                        "Failed",
                        descriptors.Count(descriptor => descriptor.State == ServiceLifecycleState.Failed).ToString(),
                        RuntimeDebugPanelValueKind.Number)
                ],
                updatedAtUtc: capturedAtUtc)
        };

        for (var index = 0; index < descriptors.Count; index++)
        {
            rows.Add(CreateServiceDescriptorRow(descriptors[index], $"services.descriptor.{index + 1}", capturedAtUtc));
        }

        return new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Services,
            "Service Registry",
            AggregateRows(rows),
            rows,
            summary: $"{descriptors.Count} service descriptor(s) captured from IServiceRegistry.",
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelSection BuildModuleSection(
        RuntimeDebugModuleDescriptor module,
        IServiceRegistry serviceRegistry,
        IReadOnlyList<ServiceDescriptor> descriptors,
        DateTimeOffset capturedAtUtc)
    {
        if (module.ServiceContracts.Count == 0)
        {
            return CreateUnsupportedModuleSection(
                module,
                "No runtime service contract has been approved for this module boundary yet.",
                capturedAtUtc);
        }

        var matches = descriptors
            .Where(descriptor => module.ServiceContracts.Contains(descriptor.ServiceType))
            .OrderBy(descriptor => ModuleContractIndex(module, descriptor.ServiceType))
            .ThenBy(descriptor => FormatType(descriptor.ServiceType), StringComparer.Ordinal)
            .ToArray();

        if (matches.Length == 0)
        {
            return CreateUnsupportedModuleSection(
                module,
                "No matching service is registered. This is an optional or deferred module boundary, not a Core boot failure.",
                capturedAtUtc);
        }

        var rows = new List<RuntimeDebugPanelRow>();
        var stateRow = CreateModuleStateRow(module, serviceRegistry, capturedAtUtc);
        if (stateRow is not null)
        {
            rows.Add(stateRow);
        }

        rows.AddRange(matches.Select((descriptor, index) => CreateModuleServiceRow(module, descriptor, index + 1, capturedAtUtc)));

        return new RuntimeDebugPanelSection(
            module.SectionId,
            module.Title,
            AggregateRows(rows),
            rows,
            summary: $"{matches.Length} service contract(s) registered for {module.Title}.",
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelRow? CreateModuleStateRow(
        RuntimeDebugModuleDescriptor module,
        IServiceRegistry serviceRegistry,
        DateTimeOffset capturedAtUtc)
    {
        var rowId = $"{module.SectionId}.state";
        var values = module.SectionId switch
        {
            RuntimeDebugPanelSectionIds.Procedure => ProcedureStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Scene => SceneStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Config => ConfigStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Settings => SettingsStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Ui => UiStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Audio => AudioStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Input => InputStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Camera => CameraStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Timer => TimerStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Pool => PoolStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Version => VersionStateValues(serviceRegistry, rowId),
            RuntimeDebugPanelSectionIds.Network => NetworkStateValues(serviceRegistry, rowId),
            _ => []
        };

        if (values.Count == 0)
        {
            return null;
        }

        return new RuntimeDebugPanelRow(
            rowId,
            $"{module.Title} State",
            RuntimeDebugPanelStatus.Visible,
            values,
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelSection CreateUnsupportedModuleSection(
        RuntimeDebugModuleDescriptor module,
        string reason,
        DateTimeOffset capturedAtUtc)
    {
        return new RuntimeDebugPanelSection(
            module.SectionId,
            module.Title,
            RuntimeDebugPanelStatus.Unsupported,
            [
                new RuntimeDebugPanelRow(
                    $"{module.SectionId}.availability",
                    $"{module.Title} Availability",
                    RuntimeDebugPanelStatus.Unsupported,
                    [
                        RuntimeDebugPanelValue.Plain($"{module.SectionId}.availability.status", "Status", "Unsupported"),
                        RuntimeDebugPanelValue.Plain($"{module.SectionId}.availability.registered", "Registered", "false", RuntimeDebugPanelValueKind.Boolean),
                        RuntimeDebugPanelValue.Plain($"{module.SectionId}.availability.reason", "Reason", reason),
                        RuntimeDebugPanelValue.Plain(
                            $"{module.SectionId}.availability.contracts",
                            "Contracts",
                            module.ServiceContracts.Count == 0
                                ? "none"
                                : string.Join(", ", module.ServiceContracts.Select(FormatType)))
                    ],
                    updatedAtUtc: capturedAtUtc)
            ],
            summary: reason,
            updatedAtUtc: capturedAtUtc);
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> ProcedureStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IProcedureService>(out var service))
        {
            return [];
        }

        return
        [
            StateValue(rowId, "current_procedure", "Current Procedure", OptionalText(service.CurrentProcedureId)),
            StateValue(rowId, "state", "State", service.State.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "procedure_count", "Procedure Count", service.Procedures.Count.ToString(), RuntimeDebugPanelValueKind.Number)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> SceneStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<ISceneService>(out var service))
        {
            return [];
        }

        return
        [
            StateValue(rowId, "active_scene_key", "Active Scene Key", OptionalText(service.ActiveSceneKey)),
            StateValue(rowId, "transition_state", "Transition State", service.State.ToString(), RuntimeDebugPanelValueKind.Status)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> ConfigStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IConfigService>(out var service))
        {
            return [];
        }

        var snapshot = service.SnapshotInfo;
        return
        [
            StateValue(rowId, "is_loaded", "Loaded", FormatBool(service.IsLoaded), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "schema_version", "Schema Version", snapshot.SchemaVersion),
            StateValue(rowId, "build_id", "Build Id", snapshot.BuildId),
            StateValue(rowId, "table_count", "Table Count", snapshot.TableDescriptors.Count.ToString(), RuntimeDebugPanelValueKind.Number)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> SettingsStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<ISettingsService>(out var service))
        {
            return [];
        }

        var snapshot = service.GetHealthSnapshot();
        return
        [
            StateValue(rowId, "ready", "Ready", FormatBool(snapshot.Ready), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "uses_store", "Uses Store", FormatBool(snapshot.UsesPersistenceStore), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "loaded_defaults", "Loaded Defaults", FormatBool(snapshot.LoadedDefaults), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "value_count", "Value Count", snapshot.ValueCount.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "last_load_status", "Last Load", OptionalText(snapshot.LastLoadStatus?.ToString())),
            StateValue(rowId, "last_save_status", "Last Save", OptionalText(snapshot.LastSaveStatus?.ToString()))
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> UiStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IUiService>(out var service))
        {
            return [];
        }

        return
        [
            StateValue(rowId, "open_handle_count", "Open Handles", service.OpenHandles.Count.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "open_keys", "Open Keys", JoinOrNone(service.OpenHandles.Select(handle => handle.UiKey).Distinct(StringComparer.Ordinal)))
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> AudioStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IAudioService>(out var service))
        {
            return [];
        }

        return
        [
            StateValue(rowId, "active_handle_count", "Active Handles", service.ActiveHandles.Count.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "group_count", "Groups", service.GroupStates.Count.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "muted_groups", "Muted Groups", JoinOrNone(service.GroupStates.Where(group => group.Muted).Select(group => group.Group.ToString())))
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> InputStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IInputService>(out var service))
        {
            return [];
        }

        return
        [
            StateValue(rowId, "active_profile", "Active Profile", service.ActiveProfileId),
            StateValue(rowId, "device_family", "Device Family", service.CurrentDeviceFamily.ToString()),
            StateValue(rowId, "fallback_status", "Fallback Status", service.FallbackStatus.ToString(), RuntimeDebugPanelValueKind.Status)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> CameraStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<ICameraService>(out var service))
        {
            return [];
        }

        var state = service.State;
        return
        [
            StateValue(rowId, "active_camera", "Active Camera", OptionalText(state.ActiveCameraKey)),
            StateValue(rowId, "target", "Target", OptionalText(state.TargetKey)),
            StateValue(rowId, "mode", "Mode", state.Mode.ToString()),
            StateValue(rowId, "transition_state", "Transition State", state.TransitionState.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "fallback_status", "Fallback Status", state.FallbackStatus.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "adapter_kind", "Adapter Kind", state.AdapterKind.ToString())
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> TimerStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<ITimerService>(out var service))
        {
            return [];
        }

        var health = service.HealthSnapshot;
        return
        [
            StateValue(rowId, "fallback_status", "Fallback Status", health.FallbackStatus.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "active_timer_count", "Active Timers", health.ActiveTimerCount.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "paused_owner_count", "Paused Owners", health.PausedOwnerCount.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "gameplay_paused", "Gameplay Paused", FormatBool(health.GameplayPaused), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "time_scale", "Time Scale", health.GameplayTimeScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "callback_failures", "Callback Failures", health.CallbackFailureCount.ToString(), RuntimeDebugPanelValueKind.Number)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> PoolStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IObjectPoolService>(out var service))
        {
            return [];
        }

        var snapshots = service.GetAllSnapshots();
        return
        [
            StateValue(rowId, "fallback_status", "Fallback Status", service.FallbackStatus.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "pool_count", "Pools", snapshots.Count.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "rented_count", "Rented", snapshots.Sum(snapshot => snapshot.RentedCount).ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "available_count", "Available", snapshots.Sum(snapshot => snapshot.AvailableCount).ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "leak_candidates", "Leak Candidates", snapshots.Sum(snapshot => snapshot.LeakCandidateCount).ToString(), RuntimeDebugPanelValueKind.Number)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> VersionStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<IVersionService>(out var service))
        {
            return [];
        }

        var current = service.Current;
        return
        [
            StateValue(rowId, "framework_version", "Framework Version", current.FrameworkVersion),
            StateValue(rowId, "app_version", "App Version", current.AppVersion),
            StateValue(rowId, "build_id", "Build Id", current.BuildId),
            StateValue(rowId, "channel", "Channel", current.Channel),
            StateValue(rowId, "environment", "Environment", current.Environment),
            StateValue(rowId, "platform", "Platform", current.Platform),
            StateValue(rowId, "build_mode", "Build Mode", current.BuildMode.ToString(), RuntimeDebugPanelValueKind.Status)
        ];
    }

    private static IReadOnlyList<RuntimeDebugPanelValue> NetworkStateValues(
        IServiceRegistry serviceRegistry,
        string rowId)
    {
        if (!serviceRegistry.TryGet<INetworkHealthService>(out var service))
        {
            return [];
        }

        var snapshot = service.GetHealthSnapshot();
        return
        [
            StateValue(rowId, "core_ready", "Core Ready", FormatBool(snapshot.CoreReady), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "offline_fallback", "Offline Fallback", FormatBool(snapshot.OfflineFallbackActive), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "service_count", "Services", snapshot.Services.Count.ToString(), RuntimeDebugPanelValueKind.Number),
            StateValue(rowId, "endpoint_policy", "Endpoint Policy", snapshot.EndpointPolicyStatus.ToString(), RuntimeDebugPanelValueKind.Status),
            StateValue(rowId, "blocks_boot", "Blocks Boot", FormatBool(snapshot.BlocksBoot), RuntimeDebugPanelValueKind.Boolean),
            StateValue(rowId, "last_issue", "Last Issue", OptionalText(snapshot.LastIssueCode))
        ];
    }

    private static RuntimeDebugPanelRow CreateModuleServiceRow(
        RuntimeDebugModuleDescriptor module,
        ServiceDescriptor descriptor,
        int rowIndex,
        DateTimeOffset capturedAtUtc)
    {
        var rowId = $"{module.SectionId}.service.{rowIndex}";
        return new RuntimeDebugPanelRow(
            rowId,
            FormatType(descriptor.ServiceType),
            MapServiceStatus(descriptor),
            [
                RuntimeDebugPanelValue.Plain($"{rowId}.contract", "Contract", FormatType(descriptor.ServiceType)),
                RuntimeDebugPanelValue.Plain($"{rowId}.implementation", "Implementation", FormatType(descriptor.ImplementationType)),
                RuntimeDebugPanelValue.Plain($"{rowId}.category", "Category", descriptor.Category.ToString()),
                RuntimeDebugPanelValue.Plain($"{rowId}.lifecycle", "Lifecycle", descriptor.State.ToString()),
                RuntimeDebugPanelValue.Plain($"{rowId}.required_core", "Required Core", FormatBool(descriptor.RequiredForCoreBoot), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain($"{rowId}.replaceable_adapter", "Replaceable Adapter", FormatBool(descriptor.ReplaceableAdapterSlot), RuntimeDebugPanelValueKind.Boolean)
            ],
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelRow CreateServiceDescriptorRow(
        ServiceDescriptor descriptor,
        string rowId,
        DateTimeOffset capturedAtUtc)
    {
        return new RuntimeDebugPanelRow(
            rowId,
            FormatType(descriptor.ServiceType),
            MapServiceStatus(descriptor),
            [
                RuntimeDebugPanelValue.Plain($"{rowId}.service_type", "Service Type", FormatType(descriptor.ServiceType)),
                RuntimeDebugPanelValue.Plain($"{rowId}.implementation_type", "Implementation Type", FormatType(descriptor.ImplementationType)),
                RuntimeDebugPanelValue.Plain($"{rowId}.replaced_implementation_type", "Replaced Implementation", FormatOptionalType(descriptor.ReplacedImplementationType)),
                RuntimeDebugPanelValue.Plain($"{rowId}.category", "Category", descriptor.Category.ToString()),
                RuntimeDebugPanelValue.Plain($"{rowId}.lifecycle", "Lifecycle", descriptor.State.ToString()),
                RuntimeDebugPanelValue.Plain($"{rowId}.required_core", "Required Core", FormatBool(descriptor.RequiredForCoreBoot), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain($"{rowId}.editor_only", "Editor Only", FormatBool(descriptor.EditorOnly), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain($"{rowId}.replaceable_adapter", "Replaceable Adapter", FormatBool(descriptor.ReplaceableAdapterSlot), RuntimeDebugPanelValueKind.Boolean),
                RuntimeDebugPanelValue.Plain($"{rowId}.required_services", "Required Services", FormatTypeList(descriptor.RequiredServices)),
                RuntimeDebugPanelValue.Plain($"{rowId}.optional_services", "Optional Services", FormatTypeList(descriptor.OptionalServices))
            ],
            updatedAtUtc: capturedAtUtc);
    }

    private static RuntimeDebugPanelStatus AggregateServiceSectionStatus(IReadOnlyList<ServiceDescriptor> descriptors)
    {
        if (descriptors.Any(descriptor => descriptor.State == ServiceLifecycleState.Failed))
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        if (descriptors.Any(descriptor => descriptor.RequiredForCoreBoot && descriptor.State != ServiceLifecycleState.Ready) ||
            descriptors.Any(descriptor => descriptor.State is ServiceLifecycleState.Initializing or ServiceLifecycleState.ShuttingDown))
        {
            return RuntimeDebugPanelStatus.Degraded;
        }

        return RuntimeDebugPanelStatus.Visible;
    }

    private static RuntimeDebugPanelStatus AggregateRows(IReadOnlyList<RuntimeDebugPanelRow> rows)
    {
        if (rows.Any(row => row.Status == RuntimeDebugPanelStatus.Failed))
        {
            return RuntimeDebugPanelStatus.Failed;
        }

        if (rows.Any(row => row.Status == RuntimeDebugPanelStatus.Degraded))
        {
            return RuntimeDebugPanelStatus.Degraded;
        }

        if (rows.All(row => row.Status == RuntimeDebugPanelStatus.Unsupported))
        {
            return RuntimeDebugPanelStatus.Unsupported;
        }

        return RuntimeDebugPanelStatus.Visible;
    }

    private static RuntimeDebugPanelStatus MapServiceStatus(ServiceDescriptor descriptor)
    {
        return descriptor.State switch
        {
            ServiceLifecycleState.Ready => RuntimeDebugPanelStatus.Visible,
            ServiceLifecycleState.Failed => RuntimeDebugPanelStatus.Failed,
            ServiceLifecycleState.Registered when descriptor.RequiredForCoreBoot => RuntimeDebugPanelStatus.Degraded,
            ServiceLifecycleState.Initializing or ServiceLifecycleState.ShuttingDown => RuntimeDebugPanelStatus.Degraded,
            _ => RuntimeDebugPanelStatus.Visible
        };
    }

    private static RuntimeDebugPanelValue StateValue(
        string rowId,
        string suffix,
        string label,
        string? displayValue,
        RuntimeDebugPanelValueKind kind = RuntimeDebugPanelValueKind.Text)
    {
        return RuntimeDebugPanelValue.Plain($"{rowId}.{suffix}", label, displayValue, kind);
    }

    private static string OptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "none" : value.Trim();
    }

    private static string JoinOrNone(IEnumerable<string> values)
    {
        var copy = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        return copy.Length == 0 ? "none" : string.Join(", ", copy);
    }

    private static string FormatOptionalType(Type? type)
    {
        return type is null ? "none" : FormatType(type);
    }

    private static string FormatTypeList(IReadOnlyList<Type> types)
    {
        return types.Count == 0 ? "none" : string.Join(", ", types.Select(FormatType));
    }

    private static string FormatType(Type type)
    {
        return type.FullName ?? type.Name;
    }

    private static string FormatBool(bool value)
    {
        return value ? "true" : "false";
    }

    private static int ModuleContractIndex(RuntimeDebugModuleDescriptor module, Type serviceType)
    {
        for (var index = 0; index < module.ServiceContracts.Count; index++)
        {
            if (module.ServiceContracts[index] == serviceType)
            {
                return index;
            }
        }

        return int.MaxValue;
    }

    private sealed record RuntimeDebugModuleDescriptor(
        string SectionId,
        string Title,
        IReadOnlyList<Type> ServiceContracts);
}
