using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Plain Project Default startup config selected before scene request phases.
/// </summary>
public sealed record DefaultStartupSettings
{
    /// <summary>Creates a validated Project Default startup config snapshot.</summary>
    public DefaultStartupSettings(
        string mainSceneKey,
        string loadingSceneKey,
        string loadingUiKey,
        string localeKey,
        string adapterProfile,
        string startupProcedureId,
        bool useLoadingScene)
    {
        MainSceneKey = RequireSceneKey(mainSceneKey, nameof(mainSceneKey));
        LoadingSceneKey = RequireSceneKey(loadingSceneKey, nameof(loadingSceneKey));
        LoadingUiKey = RequireUiKey(loadingUiKey, nameof(loadingUiKey));
        LocaleKey = RequireStableSettingsValue(localeKey, nameof(localeKey));
        AdapterProfile = RequireStableSettingsValue(adapterProfile, nameof(adapterProfile));
        StartupProcedureId = RequireStartupProcedureId(startupProcedureId, nameof(startupProcedureId));
        UseLoadingScene = useLoadingScene;
    }

    /// <summary>Gets the stable scene key that later scene adapters can resolve.</summary>
    public string MainSceneKey { get; }

    /// <summary>Gets the stable Loading scene key that later scene adapters can resolve.</summary>
    public string LoadingSceneKey { get; }

    /// <summary>Gets the stable Loading UI key that later UI adapters can resolve.</summary>
    public string LoadingUiKey { get; }

    /// <summary>Gets the stable locale key selected for startup.</summary>
    public string LocaleKey { get; }

    /// <summary>Gets the stable adapter profile key selected for startup.</summary>
    public string AdapterProfile { get; }

    /// <summary>Gets the generated startup Procedure id.</summary>
    public string StartupProcedureId { get; }

    /// <summary>Gets whether startup should enter Loading before MainMenu.</summary>
    public bool UseLoadingScene { get; }

    /// <summary>Creates deterministic startup defaults without reading external state.</summary>
    public static DefaultStartupSettings CreateDefault()
    {
        return new DefaultStartupSettings(
            DefaultStartupSettingsKeys.DefaultMainSceneKey,
            DefaultStartupSettingsKeys.DefaultLoadingSceneKey,
            DefaultStartupSettingsKeys.DefaultLoadingUiKey,
            DefaultStartupSettingsKeys.DefaultLocaleKey,
            DefaultStartupSettingsKeys.DefaultAdapterProfile,
            DefaultStartupSettingsKeys.DefaultStartupProcedureId,
            useLoadingScene: true);
    }

    private static string RequireSceneKey(string value, string parameterName)
    {
        var result = SceneKeyValidation.ValidateSceneKey(value);
        if (result.Succeeded)
        {
            return result.NormalizedValue!;
        }

        throw new ArgumentException(result.FirstDiagnostic?.Message ?? "Startup scene key is invalid.", parameterName);
    }

    private static string RequireUiKey(string value, string parameterName)
    {
        if (UiKey.TryNormalize(value, out var normalizedValue))
        {
            return normalizedValue;
        }

        throw new ArgumentException("Startup UI key is invalid.", parameterName);
    }

    private static string RequireStableSettingsValue(string value, string parameterName)
    {
        var result = SettingsValidation.ValidateKey(value);
        if (result.Succeeded)
        {
            return result.NormalizedKey!;
        }

        throw new ArgumentException(result.FirstDiagnostic?.Message ?? "Startup settings value is invalid.", parameterName);
    }

    private static string RequireStartupProcedureId(string value, string parameterName)
    {
        return ProcedureDescriptor.RequireProcedureId(RequireStableSettingsValue(value, parameterName));
    }
}
