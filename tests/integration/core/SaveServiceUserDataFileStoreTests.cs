using System.Text.Json;
using GameFrameworkAtGodot.Core;

internal static class SaveServiceUserDataFileStoreTests
{
    public static void LocalJsonSaveStoreWritesListsLoadsDeletesInsideInjectedRoot()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);
        var store = new LocalJsonSaveStore(saveRoot, "0.2.0", "config-test");
        var provider = new RecordingProvider("value-1");
        var root = Boot(store, provider);
        var service = root.GetService<ISaveService>();
        var events = root.GetService<IEventBus>();
        var writtenEvents = new List<SaveSlotWrittenEvent>();
        var loadedEvents = new List<SaveSlotLoadedEvent>();
        var deletedEvents = new List<SaveSlotDeletedEvent>();
        events.Subscribe("save-file-write-test", (SaveSlotWrittenEvent evt) => writtenEvents.Add(evt));
        events.Subscribe("save-file-load-test", (SaveSlotLoadedEvent evt) => loadedEvents.Add(evt));
        events.Subscribe("save-file-delete-test", (SaveSlotDeletedEvent evt) => deletedEvents.Add(evt));

        var write = service.SaveSlotAsync("slot-001", new SaveSlotWriteOptions("Slot 1", "config-test"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var fileExistsAfterWrite = File.Exists(SlotPath(saveRoot, "slot-001"));
        var list = service.ListSlotsAsync(CancellationToken.None).GetAwaiter().GetResult();
        var load = service.LoadSlotAsync("slot-001", CancellationToken.None).GetAwaiter().GetResult();
        var delete = service.DeleteSlotAsync("slot-001", CancellationToken.None).GetAwaiter().GetResult();
        var afterDelete = service.ListSlotsAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(write.Succeeded, write.Message);
        TestAssert.True(fileExistsAfterWrite, "Save slot file should be written under the injected save root.");
        TestAssert.Equal(1, list.Slots.Count);
        TestAssert.Equal("slot-001", list.Slots[0].SlotId);
        TestAssert.True(load.Succeeded, load.Message);
        TestAssert.Equal("value-1", provider.LastPayloadValue);
        TestAssert.True(delete.Deleted, "Delete should remove the target and backup files.");
        TestAssert.Equal(0, afterDelete.Slots.Count);
        TestAssert.Equal(1, writtenEvents.Count);
        TestAssert.Equal(SaveOperationStatus.Succeeded, writtenEvents[0].Status);
        TestAssert.Equal(1, loadedEvents.Count);
        TestAssert.Equal(SaveOperationStatus.Succeeded, loadedEvents[0].Status);
        TestAssert.Equal(1, deletedEvents.Count);
        TestAssert.True(deletedEvents[0].Deleted, "Delete event should report only plain delete status.");
        AssertOnlyGameFrameworkFilesWereWritten(temp.Root);
    }

    public static void SaveSlotEnvelopeContainsVersionedMetadataAndPlainPayloads()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);
        var store = new LocalJsonSaveStore(saveRoot, "0.2.0", "config-test");
        var root = Boot(store, new RecordingProvider("value-1"));
        var service = root.GetService<ISaveService>();

        var write = service.SaveSlotAsync("slot-meta", new SaveSlotWriteOptions("Meta Slot", "config-test"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        using var document = JsonDocument.Parse(File.ReadAllText(SlotPath(saveRoot, "slot-meta")));
        var envelope = document.RootElement;
        var module = envelope.GetProperty("modules").GetProperty("core.test_save");
        var values = module.GetProperty("values");

        TestAssert.True(write.Succeeded, write.Message);
        TestAssert.Equal(SaveSlotDocument.CurrentFormatVersion, envelope.GetProperty("format_version").GetInt32());
        TestAssert.Equal("0.2.0", envelope.GetProperty("framework_version").GetString());
        TestAssert.Equal("config-test", envelope.GetProperty("config_build_id").GetString());
        TestAssert.Equal("slot-meta", envelope.GetProperty("slot_id").GetString());
        TestAssert.Equal("Meta Slot", envelope.GetProperty("display_name").GetString());
        TestAssert.True(envelope.GetProperty("created_at_utc").ValueKind == JsonValueKind.String, "Envelope should include created_at_utc.");
        TestAssert.True(envelope.GetProperty("updated_at_utc").ValueKind == JsonValueKind.String, "Envelope should include updated_at_utc.");
        TestAssert.Equal("core.test_save", module.GetProperty("module_id").GetString());
        TestAssert.Equal(1, module.GetProperty("payload_version").GetInt32());
        TestAssert.Equal("value-1", values.GetProperty("value").GetString());
        TestAssert.Equal(42, values.GetProperty("score").GetInt32());
        TestAssert.Equal("scene.default.main_menu", values.GetProperty("metadata").GetProperty("scene_key").GetString());
        TestAssert.Equal(JsonValueKind.Array, values.GetProperty("tags").ValueKind);
    }

    public static void AtomicWriteBackupRecoveryRestoresValidBackupWhenTargetIsCorrupt()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);
        var provider = new RecordingProvider("backup-value");
        var store = new LocalJsonSaveStore(saveRoot);
        var root = Boot(store, provider);
        var service = root.GetService<ISaveService>();

        service.SaveSlotAsync("slot-recover", new SaveSlotWriteOptions("Recover Slot"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        provider.Value = "target-value";
        service.SaveSlotAsync("slot-recover", new SaveSlotWriteOptions("Recover Slot"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        File.WriteAllText(SlotPath(saveRoot, "slot-recover"), "{ invalid json");

        var load = service.LoadSlotAsync("slot-recover", CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(File.Exists(BackupPath(saveRoot, "slot-recover")), "Second write should preserve a backup file.");
        TestAssert.True(load.Succeeded, load.Message);
        TestAssert.Equal("backup-value", provider.LastPayloadValue);
        TestAssert.True(
            load.Diagnostics.Any(record => record.Code == LocalJsonSaveStore.RecoveredFromBackupCode),
            "Recovered load should expose a backup recovery diagnostic.");
        AssertDiagnosticsDoNotLeakPaths(load.Diagnostics, temp.Root);
    }

    public static void AtomicWriteBackupRecoveryListsAndLoadsWhenTargetIsMissing()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);
        var provider = new RecordingProvider("backup-value");
        var store = new LocalJsonSaveStore(saveRoot);
        var root = Boot(store, provider);
        var service = root.GetService<ISaveService>();

        service.SaveSlotAsync("slot-backup-only", new SaveSlotWriteOptions("Backup Only Slot"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        provider.Value = "target-value";
        service.SaveSlotAsync("slot-backup-only", new SaveSlotWriteOptions("Backup Only Slot"), CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        File.Delete(SlotPath(saveRoot, "slot-backup-only"));

        var list = service.ListSlotsAsync(CancellationToken.None).GetAwaiter().GetResult();
        var load = service.LoadSlotAsync("slot-backup-only", CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.True(!File.Exists(SlotPath(saveRoot, "slot-backup-only")), "The simulated replace failure should leave only backup data.");
        TestAssert.True(File.Exists(BackupPath(saveRoot, "slot-backup-only")), "Backup should survive the simulated replace failure.");
        TestAssert.Equal(1, list.Slots.Count);
        TestAssert.Equal("slot-backup-only", list.Slots[0].SlotId);
        TestAssert.True(load.Succeeded, load.Message);
        TestAssert.Equal("backup-value", provider.LastPayloadValue);
        TestAssert.True(
            load.Diagnostics.Any(record => record.Code == LocalJsonSaveStore.MissingSlotCode),
            "Recovered backup-only load should expose the missing target diagnostic.");
        TestAssert.True(
            load.Diagnostics.Any(record => record.Code == LocalJsonSaveStore.RecoveredFromBackupCode),
            "Recovered backup-only load should expose a backup recovery diagnostic.");
        AssertDiagnosticsDoNotLeakPaths(load.Diagnostics, temp.Root);
    }

    public static void LoadHandlesMissingCorruptNewerOlderProviderAndUnsafePayloadCases()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);

        var missing = Boot(new LocalJsonSaveStore(saveRoot), new RecordingProvider("unused"))
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-missing", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        Directory.CreateDirectory(saveRoot);
        File.WriteAllText(SlotPath(saveRoot, "slot-corrupt"), "{ invalid json");
        File.WriteAllText(BackupPath(saveRoot, "slot-corrupt"), "{ also invalid json");
        var corrupt = Boot(new LocalJsonSaveStore(saveRoot), new RecordingProvider("unused"))
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-corrupt", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        File.WriteAllText(SlotPath(saveRoot, "slot-newer"), "{\"format_version\":99,\"slot_id\":\"slot-newer\",\"modules\":{}}");
        var newer = Boot(new LocalJsonSaveStore(saveRoot), new RecordingProvider("unused"))
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-newer", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        File.WriteAllText(
            SlotPath(saveRoot, "slot-invalid-modules"),
            "{\"format_version\":1,\"slot_id\":\"slot-invalid-modules\",\"display_name\":\"Invalid Modules\",\"created_at_utc\":\"1970-01-01T00:00:00Z\",\"updated_at_utc\":\"1970-01-01T00:00:00Z\",\"modules\":[]}");
        var invalidModules = Boot(new LocalJsonSaveStore(saveRoot), new RecordingProvider("unused"))
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-invalid-modules", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        File.WriteAllText(
            SlotPath(saveRoot, "slot-missing-modules"),
            "{\"format_version\":1,\"slot_id\":\"slot-missing-modules\",\"display_name\":\"Missing Modules\",\"created_at_utc\":\"1970-01-01T00:00:00Z\",\"updated_at_utc\":\"1970-01-01T00:00:00Z\"}");
        var missingModules = Boot(new LocalJsonSaveStore(saveRoot), new RecordingProvider("unused"))
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-missing-modules", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        File.WriteAllText(
            SlotPath(saveRoot, "slot-old"),
            "{\"format_version\":0,\"display_name\":\"Old Slot\",\"modules\":{\"core.test_save\":{\"payload_version\":1,\"values\":{\"value\":\"migrated-value\"}}}}");
        var migratedProvider = new RecordingProvider("unused");
        var older = Boot(new LocalJsonSaveStore(saveRoot), migratedProvider)
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-old", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var restoreProvider = new RecordingProvider("unused")
        {
            RestoreFailureMessage = "secret absolute path /Users/chengyibo/.ssh/token"
        };
        new LocalJsonSaveStore(saveRoot).WriteSlotAsync(
                new SaveSlotDocument(
                    "slot-provider",
                    "Provider Slot",
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch,
                    new Dictionary<string, SavePayload>
                    {
                        ["core.test_save"] = new("core.test_save", 1, new Dictionary<string, object?> { ["value"] = "provider-value" })
                    }),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var providerFailure = Boot(new LocalJsonSaveStore(saveRoot), restoreProvider)
            .GetService<ISaveService>()
            .LoadSlotAsync("slot-provider", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var unsafeWrite = Boot(new LocalJsonSaveStore(Path.Combine(temp.Root, "unsafe", "saves")), new UnsafeCaptureProvider())
            .GetService<ISaveService>()
            .SaveSlotAsync("slot-unsafe", null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(SaveOperationStatus.MissingSlot, missing.Status);
        TestAssert.Equal(LocalJsonSaveStore.MissingSlotCode, missing.ErrorCode);
        TestAssert.Equal(SaveOperationStatus.StoreFailed, corrupt.Status);
        TestAssert.Equal(LocalJsonSaveStore.InvalidJsonCode, corrupt.ErrorCode);
        TestAssert.Equal(SaveOperationStatus.StoreFailed, newer.Status);
        TestAssert.Equal(LocalJsonSaveStore.UnsupportedFormatVersionCode, newer.ErrorCode);
        TestAssert.Equal(SaveOperationStatus.StoreFailed, invalidModules.Status);
        TestAssert.Equal(LocalJsonSaveStore.InvalidEnvelopeCode, invalidModules.ErrorCode);
        TestAssert.Equal(SaveOperationStatus.StoreFailed, missingModules.Status);
        TestAssert.Equal(LocalJsonSaveStore.InvalidEnvelopeCode, missingModules.ErrorCode);
        TestAssert.True(older.Succeeded, older.Message);
        TestAssert.Equal("migrated-value", migratedProvider.LastPayloadValue);
        TestAssert.True(older.Diagnostics.Any(record => record.Code == LocalJsonSaveStore.MigratedFormatVersionCode), "Older known v0 saves should migrate with diagnostics.");
        TestAssert.Equal(SaveOperationStatus.Partial, providerFailure.Status);
        TestAssert.Equal(SaveService.ProviderRestoreFailedCode, providerFailure.ErrorCode);
        AssertDiagnosticsDoNotLeakPaths(providerFailure.Diagnostics, temp.Root);
        TestAssert.Equal(SaveOperationStatus.ProviderFailed, unsafeWrite.Status);
        TestAssert.Equal(SaveService.ProviderCaptureFailedCode, unsafeWrite.ErrorCode);
    }

    public static void DiagnosticsHealthAndDebugRowsRemainSanitizedAndPlain()
    {
        using var temp = new TempProject();
        var saveRoot = SaveRoot(temp);
        var provider = new RecordingProvider("unused")
        {
            RestoreFailureMessage = "sensitive /Users/chengyibo/Documents/XZQ/GameFramework-at-Godot/.godot/cache"
        };
        var store = new LocalJsonSaveStore(saveRoot);
        store.WriteSlotAsync(
                new SaveSlotDocument(
                    "slot-debug",
                    "Debug Slot",
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch,
                    new Dictionary<string, SavePayload>
                    {
                        ["core.test_save"] = new("core.test_save", 1, new Dictionary<string, object?> { ["value"] = "debug-value" })
                    }),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var root = Boot(store, provider);
        var service = root.GetService<ISaveService>();

        var load = service.LoadSlotAsync("slot-debug", CancellationToken.None).GetAwaiter().GetResult();
        var diagnostics = root.GetService<IDiagnosticsService>();
        var health = diagnostics.GetHealthReport(new HealthReportOptions(DateTimeOffset.UnixEpoch))
            .Results
            .Single(result => result.ReporterId == "gf.save.health");
        var report = RuntimeDebugServiceSectionBuilder.Build(root.Context.Services, DateTimeOffset.UnixEpoch);
        var saveSection = report.Sections.Single(section => section.SectionId == RuntimeDebugPanelSectionIds.Save);
        var saveState = saveSection.Rows.Single(row => row.RowId == "save.state");

        TestAssert.Equal(SaveOperationStatus.Partial, load.Status);
        TestAssert.Equal(HealthStatus.Degraded, health.Status);
        TestAssert.Equal(RuntimeDebugPanelStatus.Degraded, saveSection.Status);
        TestAssert.Equal("true", Value(saveState, "Ready").DisplayValue);
        TestAssert.Equal("1", Value(saveState, "Providers").DisplayValue);
        TestAssert.Equal(SaveOperationStatus.Partial.ToString(), Value(saveState, "Last Load").DisplayValue);
        TestAssert.Equal(SaveService.ProviderRestoreFailedCode, Value(saveState, "Last Error").DisplayValue);
        AssertDiagnosticsDoNotLeakPaths(load.Diagnostics, temp.Root);
        AssertDiagnosticsDoNotLeakPaths(diagnostics.Recent(), temp.Root);
        TestAssert.True(
            diagnostics.Recent().All(record => !record.Message.Contains("sensitive", StringComparison.OrdinalIgnoreCase)),
            "Diagnostics must not expose provider-owned sensitive messages.");
    }

    public static void EvidenceDocumentsSaveUserDataFileStoreScope()
    {
        var evidence = File.ReadAllText(Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "gf-production-baseline-save-user-data-store.md"));

        RequireContains(evidence, "LocalJsonSaveStore");
        RequireContains(evidence, "user://game_framework/saves/");
        RequireContains(evidence, "SaveServiceUserDataFileStoreTests");
        RequireContains(evidence, "gf.save.store.recovered_from_backup");
        RequireContains(evidence, "pending `/code-review` and `/story-done`");
        RequireContains(evidence, "Encryption");
        RequireContains(evidence, "hot update");
    }

    private static FrameworkRootRuntime Boot(ISavePersistenceStore store, params ISaveDataProvider[] providers)
    {
        var save = new SaveService(store);
        foreach (var provider in providers)
        {
            save.RegisterProvider(provider);
        }

        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            saveService: save);
        root.BootAsync().GetAwaiter().GetResult();
        return root;
    }

    private static string SaveRoot(TempProject temp)
    {
        return Path.Combine(temp.Root, "game_framework", "saves");
    }

    private static string SlotPath(string saveRoot, string slotId)
    {
        return Path.Combine(saveRoot, LocalJsonSaveStore.GetSlotFileName(slotId));
    }

    private static string BackupPath(string saveRoot, string slotId)
    {
        return Path.Combine(saveRoot, LocalJsonSaveStore.GetBackupFileName(slotId));
    }

    private static RuntimeDebugPanelValue Value(RuntimeDebugPanelRow row, string label)
    {
        return row.Values.Single(value => value.Label == label);
    }

    private static void AssertOnlyGameFrameworkFilesWereWritten(string tempRoot)
    {
        var allowedRoot = Path.Combine(tempRoot, "game_framework");
        var allowedPrefix = Path.GetFullPath(allowedRoot) + Path.DirectorySeparatorChar;
        foreach (var file in Directory.EnumerateFiles(tempRoot, "*", SearchOption.AllDirectories))
        {
            var normalized = Path.GetFullPath(file);
            TestAssert.True(
                normalized.StartsWith(allowedPrefix, StringComparison.Ordinal),
                "Save file store wrote outside the injected game_framework root: " + normalized);
        }

        TestAssert.True(!Directory.Exists(Path.Combine(tempRoot, "ccgs-data")), "Save tests must not create ccgs-data.");
        TestAssert.True(!Directory.Exists(Path.Combine(tempRoot, ".godot")), "Save tests must not create .godot.");
    }

    private static void AssertDiagnosticsDoNotLeakPaths(IEnumerable<FrameworkDiagnosticRecord> diagnostics, string tempRoot)
    {
        foreach (var diagnostic in diagnostics)
        {
            TestAssert.True(!diagnostic.Message.Contains(tempRoot, StringComparison.Ordinal), "Diagnostic message must not expose the temp root.");
            TestAssert.True(!diagnostic.Message.Contains("/Users/", StringComparison.Ordinal), "Diagnostic message must not expose absolute user paths.");
            foreach (var contextValue in diagnostic.Context.Values)
            {
                TestAssert.True(!contextValue.Contains(tempRoot, StringComparison.Ordinal), "Diagnostic context must not expose the temp root.");
                TestAssert.True(!contextValue.Contains("/Users/", StringComparison.Ordinal), "Diagnostic context must not expose absolute user paths.");
                TestAssert.True(!contextValue.Contains("secret", StringComparison.OrdinalIgnoreCase), "Diagnostic context must not expose provider secrets.");
            }
        }
    }

    private static void RequireContains(string text, string expected)
    {
        TestAssert.True(
            text.Contains(expected, StringComparison.Ordinal),
            "Evidence should contain: " + expected);
    }

    private sealed class RecordingProvider : ISaveDataProvider
    {
        public RecordingProvider(string value)
        {
            Value = value;
        }

        public string ModuleId => "core.test_save";

        public int PayloadVersion => 1;

        public SaveProviderCategory Category => SaveProviderCategory.Core;

        public string Value { get; set; }

        public string? RestoreFailureMessage { get; init; }

        public string? LastPayloadValue { get; private set; }

        public Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SavePayload(
                ModuleId,
                PayloadVersion,
                new Dictionary<string, object?>
                {
                    ["metadata"] = new Dictionary<string, object?> { ["scene_key"] = "scene.default.main_menu" },
                    ["score"] = 42,
                    ["tags"] = new object?[] { "alpha", 2, null },
                    ["value"] = Value
                }));
        }

        public Task<SaveProviderRestoreResult> RestoreAsync(
            SavePayload payload,
            SaveRestoreContext context,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastPayloadValue = payload.Values.TryGetValue("value", out var value) ? value as string : null;
            return Task.FromResult(RestoreFailureMessage is null
                ? SaveProviderRestoreResult.Success()
                : SaveProviderRestoreResult.Failure(RestoreFailureMessage, "gf.save.test.restore_failed"));
        }
    }

    private sealed class UnsafeCaptureProvider : ISaveDataProvider
    {
        public string ModuleId => "core.unsafe_save";

        public int PayloadVersion => 1;

        public SaveProviderCategory Category => SaveProviderCategory.Core;

        public Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SavePayload(
                ModuleId,
                PayloadVersion,
                new Dictionary<string, object?> { ["unsafe_value"] = new object() }));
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
