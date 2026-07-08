namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain read-only snapshot of the current GF-SETTINGS runtime state.
/// </summary>
public sealed record SettingsHealthSnapshot
{
    /// <summary>Creates a settings health snapshot.</summary>
    public SettingsHealthSnapshot(
        bool ready,
        bool usesPersistenceStore,
        bool loadedDefaults,
        SettingsOperationStatus? lastLoadStatus,
        string? lastLoadErrorCode,
        SettingsOperationStatus? lastSaveStatus,
        string? lastSaveErrorCode,
        int valueCount)
    {
        if (valueCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valueCount), "Settings value count cannot be negative.");
        }

        Ready = ready;
        UsesPersistenceStore = usesPersistenceStore;
        LoadedDefaults = loadedDefaults;
        LastLoadStatus = lastLoadStatus;
        LastLoadErrorCode = NormalizeErrorCode(lastLoadErrorCode);
        LastSaveStatus = lastSaveStatus;
        LastSaveErrorCode = NormalizeErrorCode(lastSaveErrorCode);
        ValueCount = valueCount;
    }

    /// <summary>Gets whether the settings service completed lifecycle initialization.</summary>
    public bool Ready { get; init; }

    /// <summary>Gets whether a persistence store is attached.</summary>
    public bool UsesPersistenceStore { get; init; }

    /// <summary>Gets whether the active state is using caller defaults or in-memory defaults.</summary>
    public bool LoadedDefaults { get; init; }

    /// <summary>Gets the last load status, or null if no load has run.</summary>
    public SettingsOperationStatus? LastLoadStatus { get; init; }

    /// <summary>Gets the last load error code, if the last load failed.</summary>
    public string? LastLoadErrorCode { get; init; }

    /// <summary>Gets the last save status, or null if no save has run.</summary>
    public SettingsOperationStatus? LastSaveStatus { get; init; }

    /// <summary>Gets the last save error code, if the last save failed.</summary>
    public string? LastSaveErrorCode { get; init; }

    /// <summary>Gets the current in-memory setting value count.</summary>
    public int ValueCount { get; init; }

    private static string? NormalizeErrorCode(string? errorCode)
    {
        return string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
    }
}
