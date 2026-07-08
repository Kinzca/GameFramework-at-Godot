using GameFrameworkAtGodot.Core;

internal static class RuntimeDebugServiceSectionTests
{
    public static void ServiceSectionCapturesRegistryDescriptorMetadata()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 12, 0, 0, TimeSpan.Zero);
        var registry = new ServiceRegistry();

        registry.Register<IRuntimeDebugDependencyService>(new RuntimeDebugDependencyService());
        registry.Register<IRuntimeDebugAdapterService>(
            new RuntimeDebugAdapterService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var report = RuntimeDebugServiceSectionBuilder.Build(registry, capturedAtUtc);
        var services = FindSection(report, RuntimeDebugPanelSectionIds.Services);
        var adapter = services.Rows.Single(row => HasValue(row, "Implementation Type", typeof(RuntimeDebugAdapterService).FullName!));

        TestAssert.Equal("gf-debug.services", report.Source);
        TestAssert.Equal(capturedAtUtc, report.CapturedAtUtc);
        TestAssert.Equal(RuntimeDebugPanelStatus.Visible, services.Status);
        TestAssert.Equal("2", FindValue(FindRow(services, "services.summary"), "Total").DisplayValue);
        TestAssert.Equal(typeof(IRuntimeDebugAdapterService).FullName!, FindValue(adapter, "Service Type").DisplayValue);
        TestAssert.Equal(typeof(RuntimeDebugAdapterService).FullName!, FindValue(adapter, "Implementation Type").DisplayValue);
        TestAssert.Equal(FrameworkPackageCategory.ProjectDefault.ToString(), FindValue(adapter, "Category").DisplayValue);
        TestAssert.Equal(ServiceLifecycleState.Registered.ToString(), FindValue(adapter, "Lifecycle").DisplayValue);
        TestAssert.Equal("false", FindValue(adapter, "Required Core").DisplayValue);
        TestAssert.Equal("true", FindValue(adapter, "Replaceable Adapter").DisplayValue);
        TestAssert.Equal(typeof(IRuntimeDebugDependencyService).FullName!, FindValue(adapter, "Required Services").DisplayValue);
        TestAssert.Equal(typeof(IRuntimeDebugOptionalService).FullName!, FindValue(adapter, "Optional Services").DisplayValue);
    }

    public static void RuntimeModuleSectionsReflectRegisteredServicesAndMissingAdapters()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 12, 30, 0, TimeSpan.Zero);
        var registry = new ServiceRegistry();

        registry.Register<IDiagnosticsService>(
            new DiagnosticsService(8, () => capturedAtUtc),
            new ServiceRegistrationOptions(FrameworkPackageCategory.Core, requiredForCoreBoot: true));
        registry.Register<IUiService>(
            new FallbackUiService(),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));
        registry.Register<IInputService>(
            new RuntimeDebugInputService("keyboard.default", InputDeviceFamily.KeyboardMouse, InputFallbackStatus.ConcreteAdapter),
            new ServiceRegistrationOptions(
                FrameworkPackageCategory.ProjectDefault,
                requiredForCoreBoot: false,
                replaceableAdapterSlot: true));

        var beforeInitialize = RuntimeDebugServiceSectionBuilder.Build(registry, capturedAtUtc);
        var beforeUi = FindSection(beforeInitialize, RuntimeDebugPanelSectionIds.Ui);
        TestAssert.Equal(ServiceLifecycleState.Registered.ToString(), FindValue(FindRow(beforeUi, "ui.service.1"), "Lifecycle").DisplayValue);

        registry.InitializeAsync(new FrameworkContext(registry, new BufferedFrameworkDiagnostics()), CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        var afterInitialize = RuntimeDebugServiceSectionBuilder.Build(registry, capturedAtUtc.AddSeconds(1));
        var afterUi = FindSection(afterInitialize, RuntimeDebugPanelSectionIds.Ui);
        var uiService = FindRow(afterUi, "ui.service.1");
        var afterInput = FindSection(afterInitialize, RuntimeDebugPanelSectionIds.Input);
        var inputState = FindRow(afterInput, "input.state");
        var localization = FindSection(afterInitialize, RuntimeDebugPanelSectionIds.Localization);
        var build = FindSection(afterInitialize, RuntimeDebugPanelSectionIds.Build);
        var audio = FindSection(afterInitialize, RuntimeDebugPanelSectionIds.Audio);

        TestAssert.Equal(RuntimeDebugPanelStatus.Visible, afterUi.Status);
        TestAssert.Equal(typeof(IUiService).FullName!, FindValue(uiService, "Contract").DisplayValue);
        TestAssert.Equal(typeof(FallbackUiService).FullName!, FindValue(uiService, "Implementation").DisplayValue);
        TestAssert.Equal(ServiceLifecycleState.Ready.ToString(), FindValue(uiService, "Lifecycle").DisplayValue);
        TestAssert.Equal("true", FindValue(uiService, "Replaceable Adapter").DisplayValue);
        TestAssert.Equal("keyboard.default", FindValue(inputState, "Active Profile").DisplayValue);
        TestAssert.Equal(InputDeviceFamily.KeyboardMouse.ToString(), FindValue(inputState, "Device Family").DisplayValue);
        TestAssert.Equal(InputFallbackStatus.ConcreteAdapter.ToString(), FindValue(inputState, "Fallback Status").DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelStatus.Unsupported, localization.Status);
        TestAssert.Equal(RuntimeDebugPanelStatus.Unsupported, build.Status);
        TestAssert.Equal(RuntimeDebugPanelStatus.Unsupported, audio.Status);
        TestAssert.True(
            afterInitialize.Sections.Where(section => section.Status == RuntimeDebugPanelStatus.Unsupported)
                .All(section => section.Status != RuntimeDebugPanelStatus.Failed),
            "Missing optional module adapters should remain unsupported instead of failed.");
    }

    public static void ServiceSectionKeepsPlainValuesAndAvoidsEngineObjectExposure()
    {
        var capturedAtUtc = new DateTimeOffset(2026, 7, 8, 13, 0, 0, TimeSpan.Zero);
        var registry = new ServiceRegistry();

        registry.Register<IRuntimeDebugDependencyService>(new RuntimeDebugDependencyService());
        registry.Register<IRuntimeDebugAdapterService>(new RuntimeDebugAdapterService());

        var report = RuntimeDebugServiceSectionBuilder.Build(registry, capturedAtUtc);

        TestAssert.True(
            PublicStrings(report).All(value =>
                !value.Contains("/Users/", StringComparison.Ordinal) &&
                !value.Contains("NodePath", StringComparison.Ordinal)),
            "Runtime debug service sections should expose plain metadata only, not local paths or engine object identities.");
        TestAssert.True(
            report.Sections.SelectMany(section => section.Rows).SelectMany(row => row.Values).All(value => !value.IsRedacted),
            "Service registry metadata should be plain and should not need secret redaction.");
    }

    private static RuntimeDebugPanelSection FindSection(RuntimeDebugPanelReport report, string sectionId)
    {
        return report.Sections.Single(section => section.SectionId == sectionId);
    }

    private static RuntimeDebugPanelRow FindRow(RuntimeDebugPanelSection section, string rowId)
    {
        return section.Rows.Single(row => row.RowId == rowId);
    }

    private static RuntimeDebugPanelValue FindValue(RuntimeDebugPanelRow row, string label)
    {
        return row.Values.Single(value => value.Label == label);
    }

    private static bool HasValue(RuntimeDebugPanelRow row, string label, string displayValue)
    {
        return row.Values.Any(value => value.Label == label && value.DisplayValue == displayValue);
    }

    private static IEnumerable<string> PublicStrings(RuntimeDebugPanelReport report)
    {
        yield return report.Source;

        foreach (var section in report.Sections)
        {
            yield return section.SectionId;
            yield return section.Title;
            yield return section.Summary;

            foreach (var row in section.Rows)
            {
                yield return row.RowId;
                yield return row.Label;

                foreach (var value in row.Values)
                {
                    yield return value.Key;
                    yield return value.Label;
                    yield return value.DisplayValue;
                    yield return value.RedactionReason;
                }
            }
        }
    }

    private interface IRuntimeDebugDependencyService
    {
    }

    private interface IRuntimeDebugOptionalService
    {
    }

    private interface IRuntimeDebugAdapterService
    {
    }

    private sealed class RuntimeDebugDependencyService : IRuntimeDebugDependencyService
    {
    }

    private sealed class RuntimeDebugAdapterService : IRuntimeDebugAdapterService, IFrameworkService
    {
        public string ServiceName => "runtime-debug-adapter";

        public IReadOnlyList<Type> RequiredServices => [typeof(IRuntimeDebugDependencyService)];

        public IReadOnlyList<Type> OptionalServices => [typeof(IRuntimeDebugOptionalService)];

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class RuntimeDebugInputService : IInputService
    {
        public RuntimeDebugInputService(
            string activeProfileId,
            InputDeviceFamily currentDeviceFamily,
            InputFallbackStatus fallbackStatus)
        {
            ActiveProfileId = activeProfileId;
            CurrentDeviceFamily = currentDeviceFamily;
            FallbackStatus = fallbackStatus;
        }

        public string ServiceName => "runtime-debug-input";

        public IReadOnlyList<Type> RequiredServices => [];

        public IReadOnlyList<Type> OptionalServices => [];

        public string ActiveProfileId { get; }

        public InputDeviceFamily CurrentDeviceFamily { get; }

        public InputFallbackStatus FallbackStatus { get; }

        public Task InitializeAsync(IFrameworkContext context, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShutdownAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public InputActionState GetActionState(string actionKey)
        {
            return InputActionState.FallbackUnavailable(actionKey);
        }

        public bool IsActionPressed(string actionKey)
        {
            _ = actionKey;
            return false;
        }

        public bool WasActionPressedThisFrame(string actionKey)
        {
            _ = actionKey;
            return false;
        }

        public bool WasActionReleasedThisFrame(string actionKey)
        {
            _ = actionKey;
            return false;
        }

        public float GetAxis(string negativeActionKey, string positiveActionKey)
        {
            _ = negativeActionKey;
            _ = positiveActionKey;
            return 0f;
        }

        public InputVector2 GetVector(
            string leftActionKey,
            string rightActionKey,
            string upActionKey,
            string downActionKey)
        {
            _ = leftActionKey;
            _ = rightActionKey;
            _ = upActionKey;
            _ = downActionKey;
            return InputVector2.Zero;
        }

        public bool TryGetPromptGlyphKey(string actionKey, out string glyphKey)
        {
            _ = actionKey;
            glyphKey = string.Empty;
            return false;
        }

        public InputValidationReport ValidateProfile(InputProfileDescriptor profile)
        {
            return InputProfileValidation.Validate(profile);
        }

        public Task<InputProfileApplyResult> ApplyProfileAsync(string profileId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(InputProfileApplyResult.Fallback(profileId));
        }
    }
}
