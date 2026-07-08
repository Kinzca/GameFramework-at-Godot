namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Stable GF-SETTINGS keys used by Core input profile selection.
/// </summary>
public static class InputSettingsKeys
{
    /// <summary>Setting key that stores the active input profile id.</summary>
    public const string ActiveProfileId = "input.active_profile_id";

    /// <summary>Deterministic fallback/default profile id used when saved values are missing or invalid.</summary>
    public const string DefaultProfileId = "core.fallback";
}
