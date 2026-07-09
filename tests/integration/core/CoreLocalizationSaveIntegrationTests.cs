using GameFrameworkAtGodot.Core;

internal static class CoreLocalizationSaveIntegrationTests
{
    public static void RootBootRegistersLocalizationAndSaveAsRequiredCoreServices()
    {
        var root = BootRoot();
        var localization = root.GetService<ILocalizationService>();
        var save = root.GetService<ISaveService>();
        var localizationDescriptor = Descriptor(root.Context.Services, typeof(ILocalizationService));
        var saveDescriptor = Descriptor(root.Context.Services, typeof(ISaveService));
        var diagnostics = root.GetService<IDiagnosticsService>();
        var localizationHealth = HealthResult(diagnostics, "gf.localization.health");
        var saveHealth = HealthResult(diagnostics, "gf.save.health");

        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        TestAssert.True(localization is LocalizationService, "Root should register the Core LocalizationService implementation.");
        TestAssert.True(save is SaveService, "Root should register the Core SaveService implementation.");
        TestAssert.Equal(typeof(LocalizationService), localizationDescriptor.ImplementationType);
        TestAssert.Equal(typeof(SaveService), saveDescriptor.ImplementationType);
        TestAssert.Equal(FrameworkPackageCategory.Core, localizationDescriptor.Category);
        TestAssert.Equal(FrameworkPackageCategory.Core, saveDescriptor.Category);
        TestAssert.True(localizationDescriptor.RequiredForCoreBoot, "ILocalizationService should be required for Core boot.");
        TestAssert.True(saveDescriptor.RequiredForCoreBoot, "ISaveService should be required for Core boot.");
        TestAssert.Equal(ServiceLifecycleState.Ready, localizationDescriptor.State);
        TestAssert.Equal(ServiceLifecycleState.Ready, saveDescriptor.State);
        TestAssert.True(
            IndexOf(root.Context.Services, typeof(ILocalizationService)) > IndexOf(root.Context.Services, typeof(ISettingsService)),
            "Localization should initialize after settings so locale.current can be read.");
        TestAssert.True(
            IndexOf(root.Context.Services, typeof(ISaveService)) > IndexOf(root.Context.Services, typeof(ISettingsService)),
            "Save should initialize after settings/config foundation services.");
        TestAssert.Equal("GF-LOCALIZATION", localizationHealth.SystemId);
        TestAssert.Equal("GF-SAVE", saveHealth.SystemId);
        TestAssert.Equal(HealthStatus.Healthy, localizationHealth.Status);
        TestAssert.Equal(HealthStatus.Healthy, saveHealth.Status);
    }

    public static void LocalizationFallsBackFormatsPublishesEventsAndPersistsLocale()
    {
        var settings = new SettingsService();
        settings.Set(LocalizationValidation.CurrentLocaleSettingsKey, "ja");
        var localization = new LocalizationService(CreateCatalog());
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settings,
            localization);

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<ILocalizationService>();
        var events = root.GetService<IEventBus>();
        var changed = new List<LocaleChangedEvent>();
        events.Subscribe("localization-test", (LocaleChangedEvent evt) => changed.Add(evt));

        var fallback = service.ResolveText(
            "ui.greeting",
            new LocalizationArgs(new Dictionary<string, object?> { ["name"] = "Ada" }));
        var pluralOne = service.Plural("ui.item_count", 1);
        var pluralMany = service.Plural("ui.item_count", 3);
        TestAssert.Equal("ja", service.CurrentLocaleId);

        var change = service.SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(LocalizationLookupStatus.Fallback, fallback.Status);
        TestAssert.Equal("en", fallback.AppliedLocaleId);
        TestAssert.Equal("Hello Ada", fallback.Value);
        TestAssert.Equal("1 item", pluralOne);
        TestAssert.Equal("3 items", pluralMany);
        TestAssert.Equal(LocaleChangeStatus.Succeeded, change.Status);
        TestAssert.Equal("en", service.CurrentLocaleId);
        TestAssert.Equal("en", settings.Get(LocalizationValidation.CurrentLocaleSettingsKey, "missing"));
        TestAssert.Equal(1, changed.Count);
        TestAssert.Equal("ja", changed[0].PreviousLocaleId);
        TestAssert.Equal("en", changed[0].CurrentLocaleId);
        TestAssert.True(changed[0].Persisted, "Locale change should persist through GF-SETTINGS.");
    }

    public static void LocalizationMissingKeysRemainDiagnosableAndVisibleInDebugSection()
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            localizationService: new LocalizationService(CreateCatalog()));

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<ILocalizationService>();
        var events = root.GetService<IEventBus>();
        var missingEvents = new List<LocalizationMissingTextEvent>();
        events.Subscribe("missing-localization-test", (LocalizationMissingTextEvent evt) => missingEvents.Add(evt));

        var text = service.Text("ui.missing_text");
        var diagnostics = root.GetService<IDiagnosticsService>();
        var report = RuntimeDebugServiceSectionBuilder.Build(root.Context.Services, DateTimeOffset.UnixEpoch);
        var section = Section(report, RuntimeDebugPanelSectionIds.Localization);
        var state = Row(section, "localization.state");

        TestAssert.Equal("[missing:ui.missing_text]", text);
        TestAssert.Equal(1, missingEvents.Count);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == LocalizationService.MissingTextCode),
            "Missing localization text should emit a stable diagnostic.");
        TestAssert.Equal(RuntimeDebugPanelStatus.Visible, section.Status);
        TestAssert.Equal("true", Value(state, "Ready").DisplayValue);
        TestAssert.Equal("1", Value(state, "Missing Text").DisplayValue);
    }

    public static void SaveServiceWritesListsLoadsDeletesProviderSnapshots()
    {
        var save = new SaveService(new InMemorySaveStore());
        var provider = new RecordingSaveProvider();
        save.RegisterProvider(provider);
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            saveService: save);

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<ISaveService>();
        var write = service.SaveSlotAsync(
            "slot-001",
            new SaveSlotWriteOptions("Slot 1", "config-test"),
            CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var list = service.ListSlotsAsync(CancellationToken.None).GetAwaiter().GetResult();
        var load = service.LoadSlotAsync("slot-001", CancellationToken.None).GetAwaiter().GetResult();
        var delete = service.DeleteSlotAsync("slot-001", CancellationToken.None).GetAwaiter().GetResult();
        var afterDelete = service.ListSlotsAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(write.Succeeded, write.Message);
        TestAssert.Equal("slot-001", write.Slot!.SlotId);
        TestAssert.Equal(1, list.Slots.Count);
        TestAssert.True(load.Succeeded, load.Message);
        TestAssert.Equal(1, provider.CaptureCount);
        TestAssert.Equal(1, provider.RestoreCount);
        TestAssert.Equal("slot-001", provider.LastRestoredSlotId);
        TestAssert.Equal("value-1", provider.LastPayloadValue);
        TestAssert.True(delete.Deleted, "Delete should remove the written slot.");
        TestAssert.Equal(0, afterDelete.Slots.Count);
    }

    public static void SaveServicePreservesUnknownModulePayloadsAcrossRewrite()
    {
        var store = new InMemorySaveStore();
        var now = DateTimeOffset.UnixEpoch;
        store.WriteSlotAsync(
                new SaveSlotDocument(
                    "slot-unknown",
                    "Slot Unknown",
                    now,
                    now,
                    new Dictionary<string, SavePayload>
                    {
                        ["core.test_save"] = new("core.test_save", 1, new Dictionary<string, object?> { ["value"] = "old" }),
                        ["optional.removed_save"] = new("optional.removed_save", 1, new Dictionary<string, object?> { ["legacy"] = "keep" })
                    }),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var save = new SaveService(store);
        save.RegisterProvider(new RecordingSaveProvider());
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            saveService: save);

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<ISaveService>();
        var write = service.SaveSlotAsync("slot-unknown", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var persisted = store.LoadSlotAsync("slot-unknown", CancellationToken.None)
            .GetAwaiter()
            .GetResult()
            .Document!;
        var load = service.LoadSlotAsync("slot-unknown", CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var saveHealth = HealthResult(root.GetService<IDiagnosticsService>(), "gf.save.health");

        TestAssert.True(write.Succeeded, write.Message);
        TestAssert.Equal(2, persisted.Modules.Count);
        TestAssert.Equal("value-1", persisted.Modules["core.test_save"].Values["value"] as string);
        TestAssert.Equal("keep", persisted.Modules["optional.removed_save"].Values["legacy"] as string);
        TestAssert.Equal(SaveOperationStatus.Partial, load.Status);
        TestAssert.True(load.UnknownModuleIds.Contains("optional.removed_save"), "Unknown payload should remain present for later providers.");
        TestAssert.Equal(HealthStatus.Degraded, saveHealth.Status);
    }

    public static void SaveProviderIssuesRemainDiagnosableAndVisibleInDebugSection()
    {
        var save = new SaveService(new InMemorySaveStore());
        save.RegisterProvider(new ThrowingSaveProvider());
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            saveService: save);

        root.BootAsync().GetAwaiter().GetResult();

        var service = root.GetService<ISaveService>();
        var write = service.SaveSlotAsync("slot-issue", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var report = RuntimeDebugServiceSectionBuilder.Build(root.Context.Services, DateTimeOffset.UnixEpoch);
        var section = Section(report, RuntimeDebugPanelSectionIds.Save);
        var state = Row(section, "save.state");

        TestAssert.Equal(SaveOperationStatus.ProviderFailed, write.Status);
        TestAssert.True(
            diagnostics.Recent().Any(record => record.Code == SaveService.ProviderCaptureFailedCode),
            "Provider capture failure should emit a stable diagnostic.");
        TestAssert.Equal(RuntimeDebugPanelStatus.Degraded, section.Status);
        TestAssert.Equal("true", Value(state, "Ready").DisplayValue);
        TestAssert.Equal("1", Value(state, "Providers").DisplayValue);
        TestAssert.Equal(SaveOperationStatus.ProviderFailed.ToString(), Value(state, "Last Write").DisplayValue);
    }

    public static void StageOneEvidenceDocumentsLocalizationAndSaveScope()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "framework-production-hardening-stage-1.md");

        TestAssert.True(File.Exists(evidencePath), "Stage 1 evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);
        RequireEvidence(evidence, "ILocalizationService");
        RequireEvidence(evidence, "LocalizationService");
        RequireEvidence(evidence, "ISaveService");
        RequireEvidence(evidence, "SaveService");
        RequireEvidence(evidence, "RuntimeDebugServiceSectionBuilder");
        RequireEvidence(evidence, "Godot `TranslationServer` backend");
        RequireEvidence(evidence, "SDK");
        RequireEvidence(evidence, "热更");
    }

    private static FrameworkRootRuntime BootRoot()
    {
        var root = new FrameworkRootRuntime();
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static LocalizationCatalog CreateCatalog()
    {
        return new LocalizationCatalog(
            "en",
            [
                new LocaleDescriptor("en", "locale.en"),
                new LocaleDescriptor("ja", "locale.ja", fallbackLocaleIds: ["en"])
            ],
            [
                new LocalizationTextEntry("ui.greeting"),
                new LocalizationTextEntry("ui.item_count")
            ],
            [
                new LocalizationTextValue("ui.greeting", "en", "Hello {name}"),
                new LocalizationTextValue("ui.item_count", "en", "{count} item", PluralCategory.One),
                new LocalizationTextValue("ui.item_count", "en", "{count} items", PluralCategory.Other)
            ]);
    }

    private static HealthCheckResult HealthResult(IDiagnosticsService diagnostics, string reporterId)
    {
        return diagnostics
            .GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
            .Results
            .Single(result => result.ReporterId == reporterId);
    }

    private static ServiceDescriptor Descriptor(IServiceRegistry registry, Type serviceType)
    {
        return registry.Descriptors.Single(descriptor => descriptor.ServiceType == serviceType);
    }

    private static int IndexOf(IServiceRegistry registry, Type serviceType)
    {
        var descriptors = registry.Descriptors;
        for (var index = 0; index < descriptors.Count; index++)
        {
            if (descriptors[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        throw new InvalidOperationException($"Service descriptor not found: {serviceType.FullName}");
    }

    private static RuntimeDebugPanelSection Section(RuntimeDebugPanelReport report, string sectionId)
    {
        return report.Sections.Single(section => section.SectionId == sectionId);
    }

    private static RuntimeDebugPanelRow Row(RuntimeDebugPanelSection section, string rowId)
    {
        return section.Rows.Single(row => row.RowId == rowId);
    }

    private static RuntimeDebugPanelValue Value(RuntimeDebugPanelRow row, string label)
    {
        return row.Values.Single(value => value.Label == label);
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(
            evidence.Contains(expected, StringComparison.Ordinal),
            $"Stage 1 evidence should mention {expected}.");
    }

    private sealed class RecordingSaveProvider : ISaveDataProvider
    {
        public string ModuleId => "core.test_save";

        public int PayloadVersion => 1;

        public SaveProviderCategory Category => SaveProviderCategory.Core;

        public int CaptureCount { get; private set; }

        public int RestoreCount { get; private set; }

        public string? LastRestoredSlotId { get; private set; }

        public string? LastPayloadValue { get; private set; }

        public Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CaptureCount++;
            return Task.FromResult(new SavePayload(
                ModuleId,
                PayloadVersion,
                new Dictionary<string, object?> { ["value"] = "value-1" }));
        }

        public Task<SaveProviderRestoreResult> RestoreAsync(
            SavePayload payload,
            SaveRestoreContext context,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RestoreCount++;
            LastRestoredSlotId = context.SlotId;
            LastPayloadValue = payload.Values.TryGetValue("value", out var value) ? value as string : null;
            return Task.FromResult(SaveProviderRestoreResult.Success());
        }
    }

    private sealed class ThrowingSaveProvider : ISaveDataProvider
    {
        public string ModuleId => "core.throwing_save";

        public int PayloadVersion => 1;

        public SaveProviderCategory Category => SaveProviderCategory.Core;

        public Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("capture failed");
        }

        public Task<SaveProviderRestoreResult> RestoreAsync(
            SavePayload payload,
            SaveRestoreContext context,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(SaveProviderRestoreResult.Success());
        }
    }
}
