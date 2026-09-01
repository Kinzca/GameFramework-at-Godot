using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class ProjectDefaultPersistenceLocalizationTests
{
    public static void SettingsAndProjectDefaultSaveRoundTripThroughIsolatedLocalStores()
    {
        using var temp = new Story003TempDirectory();
        var state = new ProjectDefaultRuntimeState();
        var first = CreateRuntime(temp.Root, state);
        first.BootAsync().GetAwaiter().GetResult();

        var localization = first.GetService<ILocalizationService>();
        var localeChange = localization.SetLocaleAsync("locale.en", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        state.Update(DefaultFlowProcedureIds.EnterMain, DefaultStartupSettingsKeys.DefaultMainSceneKey);
        var provider = new ProjectDefaultRuntimeSaveDataProvider(state);
        var capturedPayload = provider.CaptureAsync(
                new SaveCaptureContext("default", DateTimeOffset.UnixEpoch),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var save = first.GetService<ISaveService>().SaveSlotAsync("default", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        first.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        var restoredState = new ProjectDefaultRuntimeState();
        var second = CreateRuntime(temp.Root, restoredState);
        second.BootAsync().GetAwaiter().GetResult();
        var procedureBeforeLoad = second.GetService<IProcedureService>().CurrentProcedureId;
        var load = second.GetService<ISaveService>().LoadSlotAsync("default", CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var procedureAfterLoad = second.GetService<IProcedureService>().CurrentProcedureId;
        var restored = restoredState.Snapshot;

        TestAssert.True(localeChange.Succeeded, localeChange.Message);
        TestAssert.Equal(ProjectDefaultRuntimeSaveDataProvider.ProviderModuleId, provider.ModuleId);
        TestAssert.Equal(ProjectDefaultRuntimeSaveDataProvider.ProviderPayloadVersion, provider.PayloadVersion);
        TestAssert.Equal(SaveProviderCategory.Project, provider.Category);
        TestAssert.Equal(2, capturedPayload.Values.Count);
        TestAssert.True(capturedPayload.Values.ContainsKey(ProjectDefaultRuntimeSaveDataProvider.LastProcedureIdField), "Payload must contain last_procedure_id.");
        TestAssert.True(capturedPayload.Values.ContainsKey(ProjectDefaultRuntimeSaveDataProvider.LastSceneKeyField), "Payload must contain last_scene_key.");
        TestAssert.True(save.Succeeded, save.Message);
        TestAssert.True(load.Succeeded, load.Message);
        TestAssert.Equal("en", second.GetService<ILocalizationService>().CurrentLocaleId);
        TestAssert.Equal(DefaultFlowProcedureIds.EnterMain, restored.LastProcedureId);
        TestAssert.Equal(DefaultStartupSettingsKeys.DefaultMainSceneKey, restored.LastSceneKey);
        TestAssert.Equal(procedureBeforeLoad, procedureAfterLoad);
        TestAssert.True(
            Directory.EnumerateFiles(temp.Root, "*", SearchOption.AllDirectories).All(path => Path.GetFullPath(path).StartsWith(Path.GetFullPath(temp.Root), StringComparison.Ordinal)),
            "Story003 persistence must remain inside the isolated user-data root.");
        TestAssert.True(
            Directory.EnumerateFiles(temp.Root, "*", SearchOption.AllDirectories).All(path =>
                !path.Contains("res://", StringComparison.Ordinal) &&
                !path.Contains(Path.DirectorySeparatorChar + ".godot" + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                !path.Contains(Path.DirectorySeparatorChar + "ccgs-data" + Path.DirectorySeparatorChar, StringComparison.Ordinal)),
            "Story003 persistence must not write res://, .godot, or ccgs-data paths.");
    }

    public static void SettingsStoreRecoversBackupAfterInterruptedOrCorruptPrimary()
    {
        using var temp = new Story003TempDirectory();
        var root = Path.Combine(temp.Root, "settings");
        var store = new LocalJsonSettingsStore(root);
        var first = new Dictionary<string, object?> { [LocalizationValidation.CurrentLocaleSettingsKey] = "zh_CN" };
        var second = new Dictionary<string, object?> { [LocalizationValidation.CurrentLocaleSettingsKey] = "en" };

        TestAssert.True(store.SaveAsync(first, CancellationToken.None).GetAwaiter().GetResult().Succeeded, "Initial settings save should succeed.");
        TestAssert.True(store.SaveAsync(second, CancellationToken.None).GetAwaiter().GetResult().Succeeded, "Replacement settings save should succeed.");

        var primaryPath = Path.Combine(root, LocalJsonSettingsStore.SettingsFileName);
        var backupPath = Path.Combine(root, LocalJsonSettingsStore.BackupFileName);
        TestAssert.True(File.Exists(backupPath), "A successful replacement must preserve the previous settings as backup.");
        File.WriteAllText(primaryPath, "{ invalid-json");

        var recovered = new LocalJsonSettingsStore(root).LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(recovered.Succeeded, recovered.Result.Message);
        TestAssert.Equal("zh_CN", recovered.Values[LocalizationValidation.CurrentLocaleSettingsKey]);
        TestAssert.True(
            recovered.Result.Diagnostics.Any(diagnostic => diagnostic.Code == LocalJsonSettingsStore.RecoveredFromBackupCode),
            "Corrupt primary settings must recover from the backup with a stable diagnostic.");

        File.Delete(primaryPath);
        var backupOnly = new LocalJsonSettingsStore(root).LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(backupOnly.Succeeded, backupOnly.Result.Message);
        TestAssert.Equal("zh_CN", backupOnly.Values[LocalizationValidation.CurrentLocaleSettingsKey]);

        File.WriteAllText(backupPath, "{ invalid-backup-json");
        var corruptBackupOnly = new LocalJsonSettingsStore(root).LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(!corruptBackupOnly.Succeeded, "A missing primary with a corrupt backup must not be reported as a clean first run.");
        TestAssert.True(
            corruptBackupOnly.Result.Diagnostics.Any(diagnostic => diagnostic.Code == LocalJsonSettingsStore.InvalidJsonCode),
            "A corrupt backup must preserve its validation diagnostic when no primary settings file exists.");
    }

    public static void LocaleMappingGeneratedCatalogAndUiFacadeUseOneCanonicalService()
    {
        var config = CreateLoadedConfigService();
        var catalog = ProjectDefaultLocalizationCatalogFactory.Create(config);

        TestAssert.Equal("zh_CN", ProjectDefaultLocalizationCatalogFactory.MapStartupLocaleKey("locale.zh_cn"));
        TestAssert.Equal("zh_TW", ProjectDefaultLocalizationCatalogFactory.MapStartupLocaleKey("locale.zh_tw"));
        TestAssert.Equal("en", ProjectDefaultLocalizationCatalogFactory.MapStartupLocaleKey("locale.en"));
        TestAssert.Equal("ja_JP", ProjectDefaultLocalizationCatalogFactory.MapStartupLocaleKey("locale.ja_jp"));
        TestAssert.Equal("zh_CN", catalog.DefaultLocaleId);
        TestAssert.True(catalog.TextValueCount > 0, "Generated localization tables must contribute text values.");

        using var temp = new Story003TempDirectory();
        var settings = new SettingsService(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings")));
        var service = new LocalizationService(_ => catalog);
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: settings,
            localizationService: service,
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();

        var eventBus = root.GetService<IEventBus>();
        var changed = new List<LocaleChangedEvent>();
        using var subscription = eventBus.Subscribe<LocaleChangedEvent>(changed, changed.Add);
        var facade = new DefaultTemplateLocalizationCatalog(root.GetService<ILocalizationService>());
        var canonicalTextKey = DefaultTemplateLocalizationKeys.HomeTitle;
        var chinese = facade.Translate(canonicalTextKey);
        var result = root.GetService<ILocalizationService>()
            .SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var english = facade.Translate(canonicalTextKey);

        TestAssert.True(result.Succeeded, result.Message);
        TestAssert.Equal(1, changed.Count);
        TestAssert.Equal(DefaultTemplateLocalizationKeys.HomeTitle, canonicalTextKey);
        TestAssert.True(!string.Equals(chinese, english, StringComparison.Ordinal), "The same UI text key should re-resolve after LocaleChangedEvent.");
        TestAssert.Equal("Godot Game Framework", english);
        TestAssert.Equal(DefaultTemplateLocalizationCatalog.EnglishLocaleKey, facade.CurrentLocaleKey);
    }

    public static void RepeatedAndInvalidLocalesDoNotWriteOrLeakUnsafeRequestedValues()
    {
        using var temp = new Story003TempDirectory();
        var countingStore = new CountingSettingsStore(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings")));
        var seed = new SettingsService(countingStore);
        seed.Set(LocalizationValidation.CurrentLocaleSettingsKey, "en");
        seed.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        countingStore.ResetSaveCount();

        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(countingStore),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();
        var service = root.GetService<ILocalizationService>();
        var changed = new List<LocaleChangedEvent>();
        var failed = new List<LocaleChangeFailedEvent>();
        var events = root.GetService<IEventBus>();
        using var changedSubscription = events.Subscribe<LocaleChangedEvent>(changed, changed.Add);
        using var failedSubscription = events.Subscribe<LocaleChangeFailedEvent>(failed, failed.Add);

        var same = service.SetLocaleAsync("EN", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var invalid = service.SetLocaleAsync("/Users/private/save.json", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(same.Succeeded, same.Message);
        TestAssert.Equal(false, same.Persisted);
        TestAssert.Equal(LocaleChangeStatus.Rejected, invalid.Status);
        TestAssert.Equal("en", service.CurrentLocaleId);
        TestAssert.Equal(0, countingStore.SaveCount);
        TestAssert.Equal(0, changed.Count);
        TestAssert.Equal(1, failed.Count);
        TestAssert.Equal("[invalid-locale]", failed[0].RequestedLocaleId);
        TestAssert.True(
            !failed[0].ToString().Contains("/Users/private", StringComparison.Ordinal),
            "Rejected locale events must not expose an unsafe requested path.");
    }

    public static void LocalePersistenceFailureCanRetryWithoutDuplicateChangeEvent()
    {
        var store = new FailOnceSettingsStore();
        var firstRoot = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(store),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        firstRoot.BootAsync().GetAwaiter().GetResult();
        var localization = firstRoot.GetService<ILocalizationService>();
        var changed = new List<LocaleChangedEvent>();
        using var subscription = firstRoot.GetService<IEventBus>().Subscribe<LocaleChangedEvent>(changed, changed.Add);

        var failed = localization.SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None).GetAwaiter().GetResult();
        var retried = localization.SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None).GetAwaiter().GetResult();
        firstRoot.ShutdownFrameworkAsync().GetAwaiter().GetResult();

        var secondRoot = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(store),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        secondRoot.BootAsync().GetAwaiter().GetResult();

        TestAssert.Equal(LocaleChangeStatus.PersistenceFailed, failed.Status);
        TestAssert.Equal(LocaleChangeStatus.Succeeded, retried.Status);
        TestAssert.True(retried.Persisted, "Retrying the active dirty locale should persist it.");
        TestAssert.Equal(2, store.SaveCount);
        TestAssert.Equal(1, changed.Count);
        TestAssert.Equal("en", secondRoot.GetService<ILocalizationService>().CurrentLocaleId);
    }

    public static void ConcurrentLocaleChangesSerializeStatePersistenceAndEvents()
    {
        var store = new BlockingSettingsStore();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(store),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();
        var localization = root.GetService<ILocalizationService>();
        var changed = new List<LocaleChangedEvent>();
        using var subscription = root.GetService<IEventBus>().Subscribe<LocaleChangedEvent>(changed, changed.Add);

        var first = localization.SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None);
        store.FirstSaveStarted.Task.GetAwaiter().GetResult();
        var second = localization.SetLocaleAsync("ja_JP", LocaleChangeOptions.Default, CancellationToken.None);

        TestAssert.Equal(1, store.SaveCount);
        TestAssert.True(!second.IsCompleted, "The second locale transaction must wait for the first transaction.");
        store.ReleaseFirstSave();
        Task.WhenAll(first, second).GetAwaiter().GetResult();

        TestAssert.Equal("ja_JP", localization.CurrentLocaleId);
        TestAssert.Equal(2, store.Snapshots.Count);
        TestAssert.Equal("en", store.Snapshots[0][LocalizationValidation.CurrentLocaleSettingsKey]);
        TestAssert.Equal("ja_JP", store.Snapshots[1][LocalizationValidation.CurrentLocaleSettingsKey]);
        TestAssert.Equal(2, changed.Count);
        TestAssert.Equal(new LocaleChangedEvent("zh_CN", "en", Persisted: true), changed[0]);
        TestAssert.Equal(new LocaleChangedEvent("en", "ja_JP", Persisted: true), changed[1]);
    }

    public static void CanceledLocalePersistenceDoesNotPartiallyCommitLocaleState()
    {
        using var cancellation = new CancellationTokenSource();
        var store = new CancelDuringSaveSettingsStore(cancellation);
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(store),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();

        var events = root.GetService<IEventBus>();
        var changing = new List<LocaleChangingEvent>();
        var changed = new List<LocaleChangedEvent>();
        var failed = new List<LocaleChangeFailedEvent>();
        using var changingSubscription = events.Subscribe<LocaleChangingEvent>(new object(), changing.Add);
        using var changedSubscription = events.Subscribe<LocaleChangedEvent>(new object(), changed.Add);
        using var failedSubscription = events.Subscribe<LocaleChangeFailedEvent>(new object(), failed.Add);
        var localization = root.GetService<ILocalizationService>();

        TestAssert.Throws<OperationCanceledException>(() =>
            localization.SetLocaleAsync("en", LocaleChangeOptions.Default, cancellation.Token)
                .GetAwaiter()
                .GetResult());

        TestAssert.Equal("zh_CN", localization.CurrentLocaleId);
        TestAssert.Equal(
            "zh_CN",
            root.GetService<ISettingsService>().Get(LocalizationValidation.CurrentLocaleSettingsKey, string.Empty));
        TestAssert.Equal(1, changing.Count);
        TestAssert.Equal(0, changed.Count);
        TestAssert.Equal(1, failed.Count);
        TestAssert.Equal(LocalizationService.PersistenceFailedCode, failed[0].ErrorCode);
    }

    public static void ExternalLocaleEventRefreshesVisibleHomeAndCloseDisposesRefreshSubscription()
    {
        using var temp = new Story003TempDirectory();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings"))),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();

        var events = root.GetService<IEventBus>();
        var localization = root.GetService<ILocalizationService>();
        var host = new FairyGuiTemplateUiFormFlowTests.RecordingTemplateBindingHost();
        var ui = new FairyGuiTemplateUiFormFlowTests.RecordingUiService();
        var flow = new FairyGuiTemplateUiFormFlow(
            ui,
            host,
            localizationCatalog: new DefaultTemplateLocalizationCatalog(localization),
            eventBus: events,
            uiThreadDispatcher: new ImmediateDefaultUiThreadDispatcher());

        var open = flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();
        var localeSubscriptionCount = events.ActiveSubscriptions.Count(subscription =>
            subscription.DiagnosticName == "project-default-home-locale-refresh");
        localization.SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(open.Succeeded, open.Message);
        TestAssert.Equal(1, localeSubscriptionCount);
        TestAssert.Equal(2, host.HomeTextRequests.Count);
        TestAssert.Equal("Godot Game Framework", host.HomeTextRequests[1].Text.TitleText);

        var close = flow.NavigateHomeToGuideAsync(CancellationToken.None).GetAwaiter().GetResult();
        var requestCountAfterClose = host.HomeTextRequests.Count;
        localization.SetLocaleAsync("ja_JP", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.True(close.Succeeded, close.Message);
        TestAssert.Equal(requestCountAfterClose, host.HomeTextRequests.Count);
        TestAssert.Equal(
            0,
            events.ActiveSubscriptions.Count(subscription =>
                subscription.DiagnosticName is "project-default-home-locale-refresh" or "project-default-home-close-cleanup"));
    }

    public static void LocaleEventRefreshRequiresExplicitUiThreadDispatcher()
    {
        TestAssert.Throws<ArgumentNullException>(() =>
            _ = new FairyGuiTemplateUiFormFlow(
                new FairyGuiTemplateUiFormFlowTests.RecordingUiService(),
                new FairyGuiTemplateUiFormFlowTests.RecordingTemplateBindingHost(),
                eventBus: new EventBus()));
    }

    public static void BackgroundLocaleEventRefreshesHomeOnCapturedUiThread()
    {
        using var temp = new Story003TempDirectory();
        var root = CreateRuntime(temp.Root, new ProjectDefaultRuntimeState());
        root.BootAsync().GetAwaiter().GetResult();
        var uiContext = new PumpSynchronizationContext();
        var uiThreadId = Environment.CurrentManagedThreadId;
        var host = new FairyGuiTemplateUiFormFlowTests.RecordingTemplateBindingHost();
        var flow = new FairyGuiTemplateUiFormFlow(
            new FairyGuiTemplateUiFormFlowTests.RecordingUiService(),
            host,
            localizationCatalog: new DefaultTemplateLocalizationCatalog(root.GetService<ILocalizationService>()),
            eventBus: root.GetService<IEventBus>(),
            uiThreadDispatcher: new SynchronizationContextDefaultUiThreadDispatcher(uiContext));
        flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(uiContext);
        try
        {
            var localeChange = Task.Run(() =>
                root.GetService<ILocalizationService>()
                    .SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None));
            uiContext.PumpUntilCompleted(localeChange);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        TestAssert.Equal(2, host.HomeTextRequests.Count);
        TestAssert.Equal(uiThreadId, host.HomeTextThreadIds[^1]);
    }

    public static void QueuedLocaleRefreshIsInvalidatedWhenHomeClosesBeforeDispatch()
    {
        using var temp = new Story003TempDirectory();
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings"))),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();

        var dispatcher = new QueuedUiThreadDispatcher();
        var host = new FairyGuiTemplateUiFormFlowTests.RecordingTemplateBindingHost();
        var flow = new FairyGuiTemplateUiFormFlow(
            new FairyGuiTemplateUiFormFlowTests.RecordingUiService(),
            host,
            localizationCatalog: new DefaultTemplateLocalizationCatalog(root.GetService<ILocalizationService>()),
            eventBus: root.GetService<IEventBus>(),
            uiThreadDispatcher: dispatcher);
        flow.OpenHomeAsync(CancellationToken.None).GetAwaiter().GetResult();

        root.GetService<ILocalizationService>()
            .SetLocaleAsync("en", LocaleChangeOptions.Default, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        TestAssert.Equal(1, dispatcher.PendingCount);
        flow.NavigateHomeToGuideAsync(CancellationToken.None).GetAwaiter().GetResult();
        var requestsAfterClose = host.HomeTextRequests.Count;
        dispatcher.DrainAsync().GetAwaiter().GetResult();

        TestAssert.Equal(requestsAfterClose, host.HomeTextRequests.Count);
        TestAssert.Equal(0, dispatcher.PendingCount);
    }

    public static void InvalidPersistedLocaleFallsBackWithoutSilentRewriteAndStateUpdateIsAtomic()
    {
        using var temp = new Story003TempDirectory();
        var countingStore = new CountingSettingsStore(new LocalJsonSettingsStore(Path.Combine(temp.Root, "settings")));
        var seed = new SettingsService(countingStore);
        seed.Set(LocalizationValidation.CurrentLocaleSettingsKey, "fr");
        seed.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
        countingStore.ResetSaveCount();

        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(countingStore),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            configService: CreateConfigService());
        root.BootAsync().GetAwaiter().GetResult();
        var settings = root.GetService<ISettingsService>();
        var diagnostics = root.GetService<IDiagnosticsService>().Recent();

        TestAssert.Equal("zh_CN", root.GetService<ILocalizationService>().CurrentLocaleId);
        TestAssert.Equal("fr", settings.Get(LocalizationValidation.CurrentLocaleSettingsKey, "missing"));
        TestAssert.Equal(0, countingStore.SaveCount);
        TestAssert.True(
            diagnostics.Any(record => record.Code == LocalizationService.InvalidPersistedLocaleCode),
            "Invalid persisted locale fallback must emit a stable diagnostic.");

        var state = new ProjectDefaultRuntimeState();
        state.Update(DefaultFlowProcedureIds.EnterMain, DefaultStartupSettingsKeys.DefaultMainSceneKey);
        TestAssert.Throws<ArgumentException>(() => state.Update(DefaultFlowProcedureIds.Loading, "res://unsafe-scene"));
        TestAssert.Equal(
            new ProjectDefaultRuntimeStateSnapshot(DefaultFlowProcedureIds.EnterMain, DefaultStartupSettingsKeys.DefaultMainSceneKey),
            state.Snapshot);
    }

    public static void ProductionGodotWiringGlobalizesUserDataBeforeHeadlessDisplayGate()
    {
        var root = TestRepository.FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(
            root,
            "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime",
            "DefaultFlowStartupExtension.cs"));
        var dataWiring = source.IndexOf("ConfigureRuntimeDataServices", StringComparison.Ordinal);
        var headlessGate = source.IndexOf("if (IsHeadlessDisplayServer())", StringComparison.Ordinal);

        TestAssert.True(dataWiring >= 0 && dataWiring < headlessGate, "Persistence/localization wiring must run before the headless display gate.");
        TestAssert.True(source.Contains("LocalJsonSettingsStore.CreateForGodotUserData(ProjectSettings.GlobalizePath)", StringComparison.Ordinal), "Settings wiring must globalize the approved user:// root.");
        TestAssert.True(source.Contains("LocalJsonSaveStore.CreateForGodotUserData(ProjectSettings.GlobalizePath)", StringComparison.Ordinal), "Save wiring must globalize the approved user:// root.");
        TestAssert.True(source.Contains("new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create)", StringComparison.Ordinal), "Production localization must build its immutable catalog after GF-CONFIG is ready.");
        TestAssert.True(!source.Contains("new ImmediateDefaultUiThreadDispatcher", StringComparison.Ordinal), "Display-backed production wiring must not fall back to inline UI dispatch.");

        foreach (var flowFile in new[]
                 {
                     "FairyGuiTemplateUiFormFlow.cs",
                     "FairyGuiUiFormDefaultFlowIntegration.cs",
                     "FairyGuiUiFormTemplateStackIntegration.cs",
                     "FairyGuiUiFormAdapter.cs",
                     "GodotFairyGuiRuntimeHost.cs",
                     "GodotFairyGuiUiFormSurfaceHost.cs"
                 })
        {
            var flowSource = File.ReadAllText(Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime", flowFile));
            TestAssert.True(
                !flowSource.Contains("ConfigureAwait(false)", StringComparison.Ordinal),
                $"Godot-facing FairyGUI flow {flowFile} must preserve the captured UI synchronization context.");
        }
    }

    public static void AsyncSettingsLoadKeepsRemainingServiceInitializationOnCapturedContext()
    {
        var previousContext = SynchronizationContext.Current;
        var context = new PumpSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var expectedThreadId = Environment.CurrentManagedThreadId;
            var recorder = new ThreadRecordingService();
            var extension = new ThreadRecordingStartupExtension(recorder);
            var root = new FrameworkRootRuntime(
                new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
                settingsService: new SettingsService(new AsyncYieldSettingsStore()),
                startupExtensions: [extension]);

            var boot = root.BootAsync();
            context.PumpUntilCompleted(boot);

            TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
            TestAssert.Equal(expectedThreadId, recorder.InitializedThreadId);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }
    }

    public static void SettingsDiagnosticsExposeLogicalRootWithoutAbsoluteFilesystemPath()
    {
        using var temp = new Story003TempDirectory();
        var physicalRoot = Path.Combine(temp.Root, "settings");
        var testStore = new LocalJsonSettingsStore(physicalRoot);
        var missing = testStore.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var testDiagnostic = missing.Result.Diagnostics.Single();
        var godotStore = LocalJsonSettingsStore.CreateForGodotUserData(_ => physicalRoot);
        var godotMissing = godotStore.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        var godotDiagnostic = godotMissing.Result.Diagnostics.Single();

        TestAssert.Equal("[test-settings-root]", testDiagnostic.Context["storage_root"]);
        TestAssert.Equal("[redacted]", godotDiagnostic.Context["storage_root"]);
        TestAssert.True(
            testDiagnostic.Context.Values.All(value => !value.Contains(temp.Root, StringComparison.Ordinal)) &&
            godotDiagnostic.Context.Values.All(value => !value.Contains(temp.Root, StringComparison.Ordinal)),
            "Public settings diagnostics must not expose the globalized absolute user-data path.");
    }

    private static FrameworkRootRuntime CreateRuntime(string root, ProjectDefaultRuntimeState state)
    {
        var save = new SaveService(new LocalJsonSaveStore(Path.Combine(root, "saves")));
        save.RegisterProvider(new ProjectDefaultRuntimeSaveDataProvider(state));
        return new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService: new SettingsService(new LocalJsonSettingsStore(Path.Combine(root, "settings"))),
            localizationService: new LocalizationService(ProjectDefaultLocalizationCatalogFactory.Create),
            saveService: save,
            configService: CreateConfigService());
    }

    private static ConfigService CreateLoadedConfigService()
    {
        var config = CreateConfigService();
        var load = config.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        TestAssert.True(load.Succeeded, "Real generated localization tables should load through ConfigService.");
        return config;
    }

    private static ConfigService CreateConfigService()
    {
        return new ConfigService(new GeneratedConfigTablesLoader(
            ProjectDefaultGeneratedConfig.CreateSourcePackageLoadOptions(TestRepository.FindRepositoryRoot())));
    }

    private sealed class CountingSettingsStore : ISettingsPersistenceStore
    {
        private readonly ISettingsPersistenceStore _inner;

        public CountingSettingsStore(ISettingsPersistenceStore inner)
        {
            _inner = inner;
        }

        public int SaveCount { get; private set; }

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            return _inner.LoadAsync(cancellationToken);
        }

        public Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            SaveCount++;
            return _inner.SaveAsync(values, cancellationToken);
        }

        public void ResetSaveCount()
        {
            SaveCount = 0;
        }
    }

    private sealed class FailOnceSettingsStore : ISettingsPersistenceStore
    {
        private IReadOnlyDictionary<string, object?> _persisted = new Dictionary<string, object?>(StringComparer.Ordinal);

        public int SaveCount { get; private set; }

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SettingsStoreLoadResult(
                SettingsLoadResult.Success(TimeSpan.Zero),
                _persisted,
                missingFile: _persisted.Count == 0));
        }

        public Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCount++;
            if (SaveCount == 1)
            {
                return Task.FromResult(SettingsSaveResult.Failure(
                    "Injected first-save failure.",
                    "gf.test.settings.first_save_failed",
                    [],
                    TimeSpan.Zero));
            }

            _persisted = new Dictionary<string, object?>(values, StringComparer.Ordinal);
            return Task.FromResult(SettingsSaveResult.Success(TimeSpan.Zero));
        }
    }

    private sealed class BlockingSettingsStore : ISettingsPersistenceStore
    {
        private readonly object _sync = new();
        private readonly TaskCompletionSource _releaseFirstSave = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _saveCount;

        public TaskCompletionSource FirstSaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int SaveCount => Volatile.Read(ref _saveCount);

        public List<IReadOnlyDictionary<string, object?>> Snapshots { get; } = [];

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SettingsStoreLoadResult(SettingsLoadResult.Success(TimeSpan.Zero), missingFile: true));
        }

        public async Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            var saveIndex = Interlocked.Increment(ref _saveCount);
            if (saveIndex == 1)
            {
                FirstSaveStarted.TrySetResult();
                await _releaseFirstSave.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            lock (_sync)
            {
                Snapshots.Add(new Dictionary<string, object?>(values, StringComparer.Ordinal));
            }

            return SettingsSaveResult.Success(TimeSpan.Zero);
        }

        public void ReleaseFirstSave()
        {
            _releaseFirstSave.TrySetResult();
        }
    }

    private sealed class CancelDuringSaveSettingsStore : ISettingsPersistenceStore
    {
        private readonly CancellationTokenSource _cancellation;

        public CancelDuringSaveSettingsStore(CancellationTokenSource cancellation)
        {
            _cancellation = cancellation;
        }

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SettingsStoreLoadResult(SettingsLoadResult.Success(TimeSpan.Zero), missingFile: true));
        }

        public Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            _ = values;
            _cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The injected cancellation token should have canceled the settings save.");
        }
    }

    private sealed class QueuedUiThreadDispatcher : IDefaultUiThreadDispatcher
    {
        private readonly Queue<(Func<Task> Callback, TaskCompletionSource Completion)> _pending = new();

        public int PendingCount => _pending.Count;

        public Task DispatchAsync(Func<Task> callback)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Enqueue((callback, completion));
            return completion.Task;
        }

        public async Task DrainAsync()
        {
            while (_pending.TryDequeue(out var work))
            {
                try
                {
                    await work.Callback();
                    work.Completion.SetResult();
                }
                catch (Exception ex)
                {
                    work.Completion.SetException(ex);
                }
            }
        }
    }

    private sealed class AsyncYieldSettingsStore : ISettingsPersistenceStore
    {
        public async Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(10, cancellationToken).ConfigureAwait(false);
            return new SettingsStoreLoadResult(SettingsLoadResult.Success(TimeSpan.Zero), missingFile: true);
        }

        public Task<SettingsSaveResult> SaveAsync(
            IReadOnlyDictionary<string, object?> values,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(SettingsSaveResult.Success(TimeSpan.Zero));
        }
    }

    private sealed class ThreadRecordingService : IFrameworkService
    {
        public string ServiceName => "test.story003.thread_recorder";

        public IReadOnlyList<Type> RequiredServices => [typeof(ISettingsService)];

        public IReadOnlyList<Type> OptionalServices => [];

        public int InitializedThreadId { get; private set; }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            InitializedThreadId = Environment.CurrentManagedThreadId;
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class ThreadRecordingStartupExtension : IFrameworkStartupExtension
    {
        private readonly ThreadRecordingService _service;

        public ThreadRecordingStartupExtension(ThreadRecordingService service)
        {
            _service = service;
        }

        public string ExtensionId => "story003-thread-recorder";

        public FrameworkPackageCategory Category => FrameworkPackageCategory.ProjectDefault;

        public void RegisterStartupServices(IServiceRegistry services)
        {
            services.Register(
                _service,
                new ServiceRegistrationOptions(
                    FrameworkPackageCategory.ProjectDefault,
                    requiredForCoreBoot: false));
        }

        public FrameworkExtensionRegistrationResult RegisterStartupProcedures(IProcedureService procedureService)
        {
            return FrameworkExtensionRegistrationResult.Success(ExtensionId, [], "No procedures required.");
        }
    }

    private sealed class PumpSynchronizationContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();
        private readonly AutoResetEvent _posted = new(initialState: false);

        public override void Post(SendOrPostCallback d, object? state)
        {
            _queue.Enqueue((d, state));
            _posted.Set();
        }

        public void PumpUntilCompleted(Task task)
        {
            while (!task.IsCompleted)
            {
                if (_queue.TryDequeue(out var work))
                {
                    work.Callback(work.State);
                    continue;
                }

                _posted.WaitOne(TimeSpan.FromSeconds(1));
            }

            while (_queue.TryDequeue(out var remaining))
            {
                remaining.Callback(remaining.State);
            }

            task.GetAwaiter().GetResult();
        }
    }

    private sealed class Story003TempDirectory : IDisposable
    {
        public Story003TempDirectory()
        {
            Root = Path.Combine(Path.GetTempPath(), "gfg-story003", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
    }
}
