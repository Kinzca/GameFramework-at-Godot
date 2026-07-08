using GameFrameworkAtGodot.Core;

internal static class InputSettingsIntegrationTests
{
    public static void ActiveInputProfileDefaultsThroughSettingsBoundary()
    {
        var root = BootRoot();
        var input = root.GetService<IInputService>();
        var settings = root.GetService<ISettingsService>();

        TestAssert.Equal(InputSettingsKeys.DefaultProfileId, input.ActiveProfileId);
        AssertSetting(settings, InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);
        TestAssert.True(
            !root.GetService<IDiagnosticsService>().Recent().Any(record => record.Code == "gf.input.profile.saved_invalid"),
            "Missing active profile settings should initialize default state without recovery diagnostics.");
    }

    public static void ActiveInputProfileRoundTripsThroughSettingsService()
    {
        var store = new MemorySettingsStore();
        var firstRoot = BootRoot(new SettingsService(store));
        var firstInput = firstRoot.GetService<IInputService>();
        var firstSettings = firstRoot.GetService<ISettingsService>();

        var apply = firstInput.ApplyProfileAsync(InputSettingsKeys.DefaultProfileId, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        var save = firstSettings.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();

        TestAssert.Equal(InputProfileApplyStatus.Fallback, apply.Status);
        TestAssert.True(save.Succeeded, "Active input profile should save through the configured settings boundary.");
        AssertSetting(firstSettings, InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);

        var secondRoot = BootRoot(new SettingsService(store));
        var secondInput = secondRoot.GetService<IInputService>();

        TestAssert.Equal(InputSettingsKeys.DefaultProfileId, secondInput.ActiveProfileId);
        AssertSetting(secondRoot.GetService<ISettingsService>(), InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);
    }

    public static void InvalidSavedProfileValuesRecoverToFallbackWithDiagnostics()
    {
        var store = new MemorySettingsStore(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [InputSettingsKeys.ActiveProfileId] = "inputhelper.profile"
        });
        var root = BootRoot(new SettingsService(store));
        var input = root.GetService<IInputService>();
        var settings = root.GetService<ISettingsService>();
        var diagnostics = root.GetService<IDiagnosticsService>();

        TestAssert.Equal(InputSettingsKeys.DefaultProfileId, input.ActiveProfileId);
        AssertSetting(settings, InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);

        var diagnostic = diagnostics.Recent().Single(record => record.Code == "gf.input.profile.saved_invalid");
        TestAssert.Equal("GF-INPUT", diagnostic.SystemId);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Warning, diagnostic.Severity);
        TestAssert.True(!diagnostic.BlocksBoot, "Invalid saved input profile recovery should not block Core boot.");
        TestAssert.Equal("[redacted]", diagnostic.Context["saved_profile_id"]);
        TestAssert.Equal(InputSettingsKeys.DefaultProfileId, diagnostic.Context["active_profile_id"]);
        TestAssert.Equal(InputSettingsKeys.ActiveProfileId, diagnostic.Context["setting_key"]);
        TestAssert.True(diagnostic.RelatedAdrIds.Contains("ADR-0008"), "Input settings recovery diagnostics should link the settings ADR.");
    }

    public static void UnknownAppliedProfileIsRejectedWithoutSettingsMutation()
    {
        var root = BootRoot();
        var input = root.GetService<IInputService>();
        var settings = root.GetService<ISettingsService>();

        var result = input.ApplyProfileAsync("custom.keyboard", CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        TestAssert.Equal(InputProfileApplyStatus.UnknownProfile, result.Status);
        TestAssert.Equal("gf.input.profile.unknown", result.ErrorCode);
        TestAssert.Equal(InputSettingsKeys.DefaultProfileId, input.ActiveProfileId);
        AssertSetting(settings, InputSettingsKeys.ActiveProfileId, InputSettingsKeys.DefaultProfileId);
    }

    private static FrameworkRootRuntime BootRoot(ISettingsService? settingsService = null)
    {
        var root = new FrameworkRootRuntime(
            new FrameworkContext(new ServiceRegistry(), new BufferedFrameworkDiagnostics()),
            settingsService);
        root.BootAsync().GetAwaiter().GetResult();
        TestAssert.Equal(FrameworkBootState.Booted, root.BootState);
        return root;
    }

    private static void AssertSetting(ISettingsService settings, string key, string expected)
    {
        TestAssert.True(settings.TryGet<string>(key, out var value), $"Expected setting {key} to exist as a string.");
        TestAssert.Equal(expected, value);
    }

    private sealed class MemorySettingsStore : ISettingsPersistenceStore
    {
        private readonly Dictionary<string, object?> _values;

        public MemorySettingsStore(IReadOnlyDictionary<string, object?>? values = null)
        {
            _values = values?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                ?? new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        public Task<SettingsStoreLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new SettingsStoreLoadResult(
                SettingsLoadResult.Success(TimeSpan.Zero),
                new Dictionary<string, object?>(_values, StringComparer.Ordinal)));
        }

        public Task<SettingsSaveResult> SaveAsync(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _values.Clear();
            foreach (var (key, value) in values)
            {
                _values[key] = value;
            }

            return Task.FromResult(SettingsSaveResult.Success(TimeSpan.Zero));
        }
    }
}
