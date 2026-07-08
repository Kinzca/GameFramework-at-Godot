namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Options controlling GF-VERSION channel and environment policy evaluation.
/// </summary>
public sealed record VersionEnvironmentPolicyOptions
{
    /// <summary>Creates policy options.</summary>
    public VersionEnvironmentPolicyOptions(
        string settingsKey = VersionEnvironmentSettingsKeys.EnvironmentOverride,
        bool allowReleaseStagingOverride = false,
        bool reportMissingSettingsService = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsKey);
        SettingsKey = settingsKey.Trim();
        AllowReleaseStagingOverride = allowReleaseStagingOverride;
        ReportMissingSettingsService = reportMissingSettingsService;
    }

    /// <summary>Default conservative policy options.</summary>
    public static VersionEnvironmentPolicyOptions Default { get; } = new();

    /// <summary>Gets the GF-SETTINGS key read for environment override.</summary>
    public string SettingsKey { get; }

    /// <summary>Gets whether release builds may opt into staging for controlled validation.</summary>
    public bool AllowReleaseStagingOverride { get; }

    /// <summary>Gets whether an absent settings service should produce a diagnostic warning.</summary>
    public bool ReportMissingSettingsService { get; }
}
