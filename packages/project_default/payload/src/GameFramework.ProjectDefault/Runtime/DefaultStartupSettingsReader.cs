using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Reads Project Default startup config through GF-CONFIG and emits structured diagnostics.
/// </summary>
public static class DefaultStartupSettingsReader
{
    /// <summary>Stable diagnostic code for a missing GF-CONFIG dependency.</summary>
    public const string MissingConfigServiceCode = "gf.default_flow.config.service_missing";

    /// <summary>Stable diagnostic code for a missing generated startup config table.</summary>
    public const string MissingStartupConfigCode = "gf.default_flow.config.startup_config_missing";

    /// <summary>Stable diagnostic code for an invalid generated startup config id.</summary>
    public const string InvalidConfigIdCode = "gf.default_flow.config.invalid_config_id";

    /// <summary>Stable diagnostic code for an invalid generated main-menu scene key.</summary>
    public const string InvalidMainMenuSceneKeyCode = "gf.default_flow.config.invalid_main_menu_scene_key";

    /// <summary>Stable diagnostic code for an invalid generated loading scene key.</summary>
    public const string InvalidLoadingSceneKeyCode = "gf.default_flow.config.invalid_loading_scene_key";

    /// <summary>Stable diagnostic code for an invalid generated Loading UI key.</summary>
    public const string InvalidLoadingUiKeyCode = "gf.default_flow.config.invalid_loading_ui_key";

    /// <summary>Stable diagnostic code for an invalid generated startup locale key.</summary>
    public const string InvalidLocaleKeyCode = "gf.default_flow.config.invalid_locale_key";

    /// <summary>Stable diagnostic code for an invalid generated startup adapter profile key.</summary>
    public const string InvalidAdapterProfileCode = "gf.default_flow.config.invalid_adapter_profile";

    /// <summary>Stable diagnostic code for an invalid generated startup Procedure id.</summary>
    public const string InvalidStartupProcedureIdCode = "gf.default_flow.config.invalid_startup_procedure_id";

    private const string StartupConfigTypeName = "cfg.ProjectDefault.StartupConfig";
    private const string ConfigSystemId = "GF-CONFIG";

    private static readonly IReadOnlyList<string> RelatedAdrIds = ["ADR-0004", "ADR-0006", "ADR-0007", "ADR-0009", "ADR-0016"];
    private static readonly IReadOnlyList<string> RelatedTraceabilityIds =
    [
        "TR-systems-index-006",
        "TR-systems-index-013",
        "TR-systems-index-017",
        "TR-systems-index-021",
        "TR-game-concept-008"
    ];

    /// <summary>Reads startup config through the approved Core generated config contract.</summary>
    public static DefaultStartupSettings Read(
        IConfigService configService,
        IFrameworkDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(configService);
        ArgumentNullException.ThrowIfNull(diagnostics);

        if (!configService.IsLoaded ||
            !configService.TryGetTable<cfg.ProjectDefault.StartupConfig>(out var startupConfig))
        {
            ReportMissingStartupConfig(diagnostics);
            throw new InvalidOperationException("Project Default startup config is missing from GF-CONFIG.");
        }

        var hasInvalidValue = false;
        ValidateConfigId(startupConfig.ConfigId, diagnostics, ref hasInvalidValue);
        var mainMenuSceneKey = ValidateSceneKey(
            startupConfig.MainMenuSceneKey,
            diagnostics,
            InvalidMainMenuSceneKeyCode,
            "main_menu_scene_key",
            "Generated startup main-menu scene key is invalid",
            ref hasInvalidValue);
        var loadingSceneKey = ValidateSceneKey(
            startupConfig.LoadingSceneKey,
            diagnostics,
            InvalidLoadingSceneKeyCode,
            "loading_scene_key",
            "Generated startup Loading scene key is invalid",
            ref hasInvalidValue);
        var loadingUiKey = ValidateUiKey(
            startupConfig.LoadingUiKey,
            diagnostics,
            ref hasInvalidValue);
        var localeKey = ValidateStableDottedKey(
            startupConfig.LocaleKey,
            diagnostics,
            InvalidLocaleKeyCode,
            "locale_key",
            "Generated startup locale key is invalid",
            ref hasInvalidValue);
        var adapterProfile = ValidateStableDottedKey(
            startupConfig.AdapterProfile,
            diagnostics,
            InvalidAdapterProfileCode,
            "adapter_profile",
            "Generated startup adapter profile key is invalid",
            ref hasInvalidValue);
        var startupProcedureId = ValidateProcedureId(
            startupConfig.StartupProcedureId,
            diagnostics,
            ref hasInvalidValue);

        if (hasInvalidValue)
        {
            throw new InvalidOperationException("Project Default startup config contains invalid generated values.");
        }

        return new DefaultStartupSettings(
            mainMenuSceneKey,
            loadingSceneKey,
            loadingUiKey,
            localeKey,
            adapterProfile,
            startupProcedureId,
            startupConfig.UseLoadingScene);
    }

    /// <summary>Reports that the config phase cannot run because GF-CONFIG is unavailable.</summary>
    public static void ReportMissingConfigService(IFrameworkDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        Emit(
            diagnostics,
            new FrameworkDiagnosticRecord(
                FrameworkDiagnosticSeverity.Error,
                MissingConfigServiceCode,
                ConfigSystemId,
                "Startup config service is missing",
                "Project Default config phase requires IConfigService and cannot read generated startup config.",
                [
                    new FrameworkDiagnosticAction(
                        "Register GF-CONFIG",
                        "Verify FrameworkRootRuntime registers IConfigService before Project Default startup phases run.",
                        command: null,
                        documentPath: "ccgs-data/project-docs/architecture/adr-0006-config-and-luban-data-access-strategy.md")
                ],
                new Dictionary<string, string>
                {
                    ["required_service"] = nameof(IConfigService),
                    ["phase"] = DefaultFlowProcedureIds.ConfigSettings,
                    ["table_key"] = DefaultStartupSettingsKeys.StartupTableKey,
                    ["stable_key"] = DefaultStartupSettingsKeys.StartupTableKey,
                    ["failure_stage"] = "config"
                },
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.Developer));
    }

    private static void ReportMissingStartupConfig(IFrameworkDiagnostics diagnostics)
    {
        Emit(
            diagnostics,
            new FrameworkDiagnosticRecord(
                FrameworkDiagnosticSeverity.Error,
                MissingStartupConfigCode,
                ConfigSystemId,
                "Generated startup config is missing",
                "Project Default startup was enabled, but GF-CONFIG did not expose the generated ProjectDefault.StartupConfig table.",
                [
                    new FrameworkDiagnosticAction(
                        "Regenerate Project Default config",
                        "Run the Luban client generation command and verify projectdefault_startupconfig.bytes is present in the approved generated config path.",
                        command: "bash Luban/gen_client_bin.sh",
                        documentPath: "ccgs-data/project-docs/architecture/adr-0006-config-and-luban-data-access-strategy.md")
                ],
                new Dictionary<string, string>
                {
                    ["phase"] = DefaultFlowProcedureIds.ConfigSettings,
                    ["table_key"] = DefaultStartupSettingsKeys.StartupTableKey,
                    ["table_type"] = StartupConfigTypeName,
                    ["expected_row"] = DefaultStartupSettingsKeys.DefaultConfigId,
                    ["stable_key"] = DefaultStartupSettingsKeys.StartupTableKey,
                    ["failure_stage"] = "config"
                },
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.Developer));
    }

    private static void ValidateConfigId(
        string configId,
        IFrameworkDiagnostics diagnostics,
        ref bool hasInvalidValue)
    {
        if (string.Equals(configId, DefaultStartupSettingsKeys.DefaultConfigId, StringComparison.Ordinal))
        {
            return;
        }

        hasInvalidValue = true;
        EmitInvalidConfigValueDiagnostic(
            diagnostics,
            InvalidConfigIdCode,
            "Generated startup config id is invalid",
            "config_id",
            configId,
            "Use the generated default startup row id `default` for the Sprint 4 Project Default bridge.",
            "expected_default_config_id");
    }

    private static string ValidateSceneKey(
        string value,
        IFrameworkDiagnostics diagnostics,
        string diagnosticCode,
        string fieldName,
        string title,
        ref bool hasInvalidValue)
    {
        var validation = SceneKeyValidation.ValidateSceneKey(value);
        if (validation.Succeeded)
        {
            return validation.NormalizedValue!;
        }

        hasInvalidValue = true;
        EmitInvalidConfigValueDiagnostic(
            diagnostics,
            diagnosticCode,
            title,
            fieldName,
            value,
            "Store a stable scene key such as scene.default.main_menu; keep actual scene paths in the scene catalog boundary.",
            validation.FirstDiagnostic?.Code ?? SceneKeyValidation.MalformedSceneKeyCode);
        return string.Empty;
    }

    private static string ValidateStableDottedKey(
        string value,
        IFrameworkDiagnostics diagnostics,
        string diagnosticCode,
        string fieldName,
        string title,
        ref bool hasInvalidValue)
    {
        var validation = SettingsValidation.ValidateKey(value);
        if (validation.Succeeded)
        {
            return validation.NormalizedKey!;
        }

        hasInvalidValue = true;
        EmitInvalidConfigValueDiagnostic(
            diagnostics,
            diagnosticCode,
            title,
            fieldName,
            value,
            "Store generated startup options as lowercase stable dotted keys without raw paths, URLs, or runtime objects.",
            validation.FirstDiagnostic?.Code ?? SettingsValidation.MalformedKeyCode);
        return string.Empty;
    }

    private static string ValidateUiKey(
        string value,
        IFrameworkDiagnostics diagnostics,
        ref bool hasInvalidValue)
    {
        if (UiKey.TryNormalize(value, out var normalizedValue))
        {
            return normalizedValue;
        }

        hasInvalidValue = true;
        EmitInvalidConfigValueDiagnostic(
            diagnostics,
            InvalidLoadingUiKeyCode,
            "Generated startup Loading UI key is invalid",
            "loading_ui_key",
            value,
            "Store a stable UI key such as ui.default.loading; keep actual UI scene paths in the resource catalog boundary.",
            "gf.ui.key.invalid");
        return string.Empty;
    }

    private static string ValidateProcedureId(
        string value,
        IFrameworkDiagnostics diagnostics,
        ref bool hasInvalidValue)
    {
        var validation = SettingsValidation.ValidateKey(value);
        if (validation.Succeeded)
        {
            return ProcedureDescriptor.RequireProcedureId(validation.NormalizedKey!);
        }

        hasInvalidValue = true;
        EmitInvalidConfigValueDiagnostic(
            diagnostics,
            InvalidStartupProcedureIdCode,
            "Generated startup Procedure id is invalid",
            "startup_procedure_id",
            value,
            "Store a stable Procedure id such as default.bootstrap in generated startup config.",
            validation.FirstDiagnostic?.Code ?? SettingsValidation.MalformedKeyCode);
        return string.Empty;
    }

    private static void EmitInvalidConfigValueDiagnostic(
        IFrameworkDiagnostics diagnostics,
        string code,
        string title,
        string fieldName,
        string providedValue,
        string actionDescription,
        string validationCode)
    {
        Emit(
            diagnostics,
            new FrameworkDiagnosticRecord(
                FrameworkDiagnosticSeverity.Error,
                code,
                ConfigSystemId,
                title,
                "Project Default generated startup config contains an invalid value and the startup path will fail instead of using a fallback.",
                [
                    new FrameworkDiagnosticAction(
                        "Fix generated startup config",
                        actionDescription,
                        command: "bash Luban/gen_client_bin.sh",
                        documentPath: "ccgs-data/project-docs/architecture/adr-0006-config-and-luban-data-access-strategy.md")
                ],
                new Dictionary<string, string>
                {
                    ["phase"] = DefaultFlowProcedureIds.ConfigSettings,
                    ["table_key"] = DefaultStartupSettingsKeys.StartupTableKey,
                    ["table_type"] = StartupConfigTypeName,
                    ["field"] = fieldName,
                    ["provided_value"] = SanitizeDiagnosticValue(providedValue),
                    ["validation_code"] = validationCode,
                    ["stable_key"] = StableKeyDiagnosticValue(providedValue),
                    ["failure_stage"] = "config"
                },
                RelatedAdrIds,
                RelatedTraceabilityIds,
                DateTimeOffset.UtcNow,
                blocksBoot: false,
                FrameworkDiagnosticAudience.Developer));
    }

    private static string SanitizeDiagnosticValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim();
        return SettingsValidation.IsUnsafeDiagnosticContext(normalized) ||
            SceneKeyValidation.IsUnsafeDiagnosticContext(normalized)
            ? "[redacted]"
            : normalized;
    }

    private static string StableKeyDiagnosticValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "<empty>" : SanitizeDiagnosticValue(value);
    }

    private static void Emit(IFrameworkDiagnostics diagnostics, FrameworkDiagnosticRecord record)
    {
        switch (diagnostics)
        {
            case IDiagnosticsService diagnosticsService:
                diagnosticsService.Emit(record);
                break;
            case BufferedFrameworkDiagnostics buffered:
                buffered.Emit(record);
                break;
            default:
                EmitCompatibility(diagnostics, record);
                break;
        }
    }

    private static void EmitCompatibility(IFrameworkDiagnostics diagnostics, FrameworkDiagnosticRecord record)
    {
        switch (record.Severity)
        {
            case FrameworkDiagnosticSeverity.Trace:
            case FrameworkDiagnosticSeverity.Info:
                diagnostics.Info(record.Code, record.Message);
                break;
            case FrameworkDiagnosticSeverity.Warning:
                diagnostics.Warn(record.Code, record.Message);
                break;
            case FrameworkDiagnosticSeverity.Error:
            case FrameworkDiagnosticSeverity.Critical:
                diagnostics.Error(record.Code, record.Message);
                break;
            default:
                throw new InvalidOperationException($"Unsupported diagnostic severity: {record.Severity}");
        }
    }
}
