namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Outcome of resolving the active GF-VERSION environment.
/// </summary>
public enum VersionEnvironmentResolutionStatus
{
    /// <summary>The environment resolution status is not known.</summary>
    Unknown = 0,

    /// <summary>The immutable metadata environment remains active.</summary>
    MetadataEnvironment = 1,

    /// <summary>A GF-SETTINGS environment override was accepted and applied.</summary>
    OverrideApplied = 2,

    /// <summary>A GF-SETTINGS environment override was rejected by channel policy.</summary>
    OverrideRejected = 3,

    /// <summary>A GF-SETTINGS environment override was malformed or unsupported.</summary>
    InvalidOverride = 4,

    /// <summary>GF-SETTINGS was absent, so immutable metadata remained active.</summary>
    SettingsUnavailable = 5
}
