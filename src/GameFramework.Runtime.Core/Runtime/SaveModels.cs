namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Status returned by save-slot operations.
/// </summary>
public enum SaveOperationStatus
{
    /// <summary>The operation completed successfully.</summary>
    Succeeded = 0,

    /// <summary>The requested slot does not exist.</summary>
    MissingSlot = 1,

    /// <summary>The requested slot id is invalid.</summary>
    InvalidSlotId = 2,

    /// <summary>A registered provider failed during capture or restore.</summary>
    ProviderFailed = 3,

    /// <summary>The persistence store failed.</summary>
    StoreFailed = 4,

    /// <summary>The operation completed with non-blocking provider issues.</summary>
    Partial = 5
}

/// <summary>
/// Category used to describe save providers.
/// </summary>
public enum SaveProviderCategory
{
    /// <summary>Core-owned provider.</summary>
    Core = 0,

    /// <summary>Project-owned provider.</summary>
    Project = 1,

    /// <summary>Optional package provider.</summary>
    Optional = 2,

    /// <summary>Platform adapter provider.</summary>
    Platform = 3
}

/// <summary>
/// Core save-slot facade for module snapshot capture, restore, and slot lifecycle.
/// </summary>
public interface ISaveService : IFrameworkService
{
    /// <summary>Gets a read-only health snapshot for diagnostics and debug tooling.</summary>
    SaveHealthSnapshot GetHealthSnapshot();

    /// <summary>Registers a module-owned save data provider before slots are written or restored.</summary>
    void RegisterProvider(ISaveDataProvider provider);

    /// <summary>Lists save slots known by the active persistence boundary.</summary>
    Task<SaveSlotListResult> ListSlotsAsync(CancellationToken cancellationToken);

    /// <summary>Writes a save slot by capturing all registered providers.</summary>
    Task<SaveSlotWriteResult> SaveSlotAsync(string slotId, SaveSlotWriteOptions? options, CancellationToken cancellationToken);

    /// <summary>Loads a save slot and restores payloads into matching registered providers.</summary>
    Task<SaveSlotLoadResult> LoadSlotAsync(string slotId, CancellationToken cancellationToken);

    /// <summary>Deletes a save slot from the active persistence boundary.</summary>
    Task<SaveSlotDeleteResult> DeleteSlotAsync(string slotId, CancellationToken cancellationToken);
}

/// <summary>
/// Replaceable persistence boundary for save-slot documents.
/// </summary>
public interface ISavePersistenceStore
{
    /// <summary>Lists slot metadata.</summary>
    Task<IReadOnlyList<SaveSlotInfo>> ListSlotsAsync(CancellationToken cancellationToken);

    /// <summary>Loads one save-slot document.</summary>
    Task<SaveStoreLoadResult> LoadSlotAsync(string slotId, CancellationToken cancellationToken);

    /// <summary>Writes one save-slot document.</summary>
    Task<SaveStoreWriteResult> WriteSlotAsync(SaveSlotDocument document, CancellationToken cancellationToken);

    /// <summary>Deletes one save-slot document.</summary>
    Task<SaveStoreDeleteResult> DeleteSlotAsync(string slotId, CancellationToken cancellationToken);
}

/// <summary>
/// Module-owned save snapshot provider.
/// </summary>
public interface ISaveDataProvider
{
    /// <summary>Gets the stable module id.</summary>
    string ModuleId { get; }

    /// <summary>Gets the provider payload schema version.</summary>
    int PayloadVersion { get; }

    /// <summary>Gets the provider category.</summary>
    SaveProviderCategory Category { get; }

    /// <summary>Captures provider-owned plain state.</summary>
    Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken);

    /// <summary>Restores provider-owned plain state.</summary>
    Task<SaveProviderRestoreResult> RestoreAsync(SavePayload payload, SaveRestoreContext context, CancellationToken cancellationToken);
}

/// <summary>
/// Save slot metadata shown by menus and debug tooling.
/// </summary>
public sealed record SaveSlotInfo(
    string SlotId,
    string DisplayName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    int ModuleCount);

/// <summary>
/// Plain module payload stored in a save slot.
/// </summary>
public sealed record SavePayload
{
    /// <summary>Creates a save payload.</summary>
    public SavePayload(
        string moduleId,
        int payloadVersion,
        IReadOnlyDictionary<string, object?>? values = null)
    {
        ModuleId = SaveValidation.NormalizeModuleIdOrThrow(moduleId);
        if (payloadVersion < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(payloadVersion), payloadVersion, "Payload version must be positive.");
        }

        PayloadVersion = payloadVersion;
        Values = SaveValidation.NormalizePlainValues(values);
    }

    /// <summary>Gets the provider module id.</summary>
    public string ModuleId { get; }

    /// <summary>Gets the provider payload schema version.</summary>
    public int PayloadVersion { get; }

    /// <summary>Gets plain payload values.</summary>
    public IReadOnlyDictionary<string, object?> Values { get; }
}

/// <summary>
/// Versioned plain save-slot document used by save stores.
/// </summary>
public sealed record SaveSlotDocument
{
    /// <summary>Current Core save document format version.</summary>
    public const int CurrentFormatVersion = 1;

    /// <summary>Creates a save-slot document.</summary>
    public SaveSlotDocument(
        string slotId,
        string displayName,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        IReadOnlyDictionary<string, SavePayload>? modules = null,
        int formatVersion = CurrentFormatVersion,
        string frameworkVersion = "0.1.0",
        string? configBuildId = null)
    {
        SlotId = SaveValidation.NormalizeSlotIdOrThrow(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        if (formatVersion != CurrentFormatVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(formatVersion), formatVersion, "Unsupported save document format version.");
        }

        FormatVersion = formatVersion;
        FrameworkVersion = string.IsNullOrWhiteSpace(frameworkVersion) ? "0.1.0" : frameworkVersion.Trim();
        DisplayName = displayName.Trim();
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
        ConfigBuildId = string.IsNullOrWhiteSpace(configBuildId) ? null : configBuildId.Trim();
        Modules = modules is null || modules.Count == 0
            ? new Dictionary<string, SavePayload>(StringComparer.Ordinal)
            : modules.ToDictionary(
                pair => SaveValidation.NormalizeModuleIdOrThrow(pair.Key),
                pair => pair.Value,
                StringComparer.Ordinal);
    }

    /// <summary>Gets the save envelope format version.</summary>
    public int FormatVersion { get; }

    /// <summary>Gets the framework version that wrote the slot.</summary>
    public string FrameworkVersion { get; }

    /// <summary>Gets the normalized slot id.</summary>
    public string SlotId { get; }

    /// <summary>Gets the display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the created timestamp.</summary>
    public DateTimeOffset CreatedAtUtc { get; }

    /// <summary>Gets the updated timestamp.</summary>
    public DateTimeOffset UpdatedAtUtc { get; }

    /// <summary>Gets optional config build id metadata.</summary>
    public string? ConfigBuildId { get; }

    /// <summary>Gets module payloads by module id.</summary>
    public IReadOnlyDictionary<string, SavePayload> Modules { get; }

    /// <summary>Creates a plain slot info snapshot.</summary>
    public SaveSlotInfo ToInfo()
    {
        return new SaveSlotInfo(SlotId, DisplayName, CreatedAtUtc, UpdatedAtUtc, Modules.Count);
    }
}

/// <summary>
/// Options used when writing a save slot.
/// </summary>
public sealed record SaveSlotWriteOptions(string? DisplayName = null, string? ConfigBuildId = null);

/// <summary>
/// Provider capture context.
/// </summary>
public sealed record SaveCaptureContext(string SlotId, DateTimeOffset CapturedAtUtc);

/// <summary>
/// Provider restore context.
/// </summary>
public sealed record SaveRestoreContext(string SlotId, DateTimeOffset LoadedAtUtc);

/// <summary>
/// Result returned by one provider restore operation.
/// </summary>
public sealed record SaveProviderRestoreResult(bool Succeeded, string Message, string? ErrorCode = null)
{
    /// <summary>Creates a successful provider restore result.</summary>
    public static SaveProviderRestoreResult Success(string message = "Save payload restored.")
    {
        return new SaveProviderRestoreResult(true, message);
    }

    /// <summary>Creates a failed provider restore result.</summary>
    public static SaveProviderRestoreResult Failure(string message, string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new SaveProviderRestoreResult(false, message, errorCode);
    }
}

/// <summary>
/// Base result data shared by save operations.
/// </summary>
public abstract record SaveOperationResult
{
    /// <summary>Creates a save operation result.</summary>
    protected SaveOperationResult(
        SaveOperationStatus status,
        string message,
        string? errorCode,
        TimeSpan elapsed,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Status = status;
        Message = message.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        Elapsed = elapsed;
        Diagnostics = diagnostics is null || diagnostics.Count == 0
            ? Array.Empty<FrameworkDiagnosticRecord>()
            : Array.AsReadOnly(diagnostics.ToArray());
    }

    /// <summary>Gets whether the operation completed without blocking failure.</summary>
    public bool Succeeded => Status is SaveOperationStatus.Succeeded or SaveOperationStatus.Partial;

    /// <summary>Gets the operation status.</summary>
    public SaveOperationStatus Status { get; }

    /// <summary>Gets a human-readable message.</summary>
    public string Message { get; }

    /// <summary>Gets a stable error code when applicable.</summary>
    public string? ErrorCode { get; }

    /// <summary>Gets operation elapsed time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Gets operation diagnostics.</summary>
    public IReadOnlyList<FrameworkDiagnosticRecord> Diagnostics { get; }
}

/// <summary>
/// Result returned by listing save slots.
/// </summary>
public sealed record SaveSlotListResult : SaveOperationResult
{
    /// <summary>Creates a save slot list result.</summary>
    public SaveSlotListResult(
        SaveOperationStatus status,
        string message,
        string? errorCode,
        TimeSpan elapsed,
        IReadOnlyList<SaveSlotInfo>? slots = null,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
        : base(status, message, errorCode, elapsed, diagnostics)
    {
        Slots = slots is null || slots.Count == 0
            ? Array.Empty<SaveSlotInfo>()
            : Array.AsReadOnly(slots.ToArray());
    }

    /// <summary>Gets listed slot metadata.</summary>
    public IReadOnlyList<SaveSlotInfo> Slots { get; }
}

/// <summary>
/// Result returned by writing a save slot.
/// </summary>
public sealed record SaveSlotWriteResult : SaveOperationResult
{
    /// <summary>Creates a save slot write result.</summary>
    public SaveSlotWriteResult(
        SaveOperationStatus status,
        string message,
        string? errorCode,
        TimeSpan elapsed,
        SaveSlotInfo? slot = null,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
        : base(status, message, errorCode, elapsed, diagnostics)
    {
        Slot = slot;
    }

    /// <summary>Gets written slot metadata.</summary>
    public SaveSlotInfo? Slot { get; }
}

/// <summary>
/// Result returned by loading a save slot.
/// </summary>
public sealed record SaveSlotLoadResult : SaveOperationResult
{
    /// <summary>Creates a save slot load result.</summary>
    public SaveSlotLoadResult(
        SaveOperationStatus status,
        string message,
        string? errorCode,
        TimeSpan elapsed,
        SaveSlotDocument? document = null,
        IReadOnlyList<string>? restoredModuleIds = null,
        IReadOnlyList<string>? unknownModuleIds = null,
        IReadOnlyList<FrameworkDiagnosticRecord>? diagnostics = null)
        : base(status, message, errorCode, elapsed, diagnostics)
    {
        Document = document;
        RestoredModuleIds = restoredModuleIds is null || restoredModuleIds.Count == 0
            ? Array.Empty<string>()
            : Array.AsReadOnly(restoredModuleIds.ToArray());
        UnknownModuleIds = unknownModuleIds is null || unknownModuleIds.Count == 0
            ? Array.Empty<string>()
            : Array.AsReadOnly(unknownModuleIds.ToArray());
    }

    /// <summary>Gets the loaded document when available.</summary>
    public SaveSlotDocument? Document { get; }

    /// <summary>Gets module ids restored by registered providers.</summary>
    public IReadOnlyList<string> RestoredModuleIds { get; }

    /// <summary>Gets payload module ids with no registered provider.</summary>
    public IReadOnlyList<string> UnknownModuleIds { get; }
}

/// <summary>
/// Result returned by deleting a save slot.
/// </summary>
public sealed record SaveSlotDeleteResult(
    SaveOperationStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Elapsed,
    bool Deleted,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
    : SaveOperationResult(Status, Message, ErrorCode, Elapsed, Diagnostics);

/// <summary>
/// Store-level load result.
/// </summary>
public sealed record SaveStoreLoadResult(
    SaveOperationStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Elapsed,
    SaveSlotDocument? Document = null,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
    : SaveOperationResult(Status, Message, ErrorCode, Elapsed, Diagnostics);

/// <summary>
/// Store-level write result.
/// </summary>
public sealed record SaveStoreWriteResult(
    SaveOperationStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Elapsed,
    SaveSlotInfo? Slot = null,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
    : SaveOperationResult(Status, Message, ErrorCode, Elapsed, Diagnostics);

/// <summary>
/// Store-level delete result.
/// </summary>
public sealed record SaveStoreDeleteResult(
    SaveOperationStatus Status,
    string Message,
    string? ErrorCode,
    TimeSpan Elapsed,
    bool Deleted,
    IReadOnlyList<FrameworkDiagnosticRecord>? Diagnostics = null)
    : SaveOperationResult(Status, Message, ErrorCode, Elapsed, Diagnostics);

/// <summary>
/// Read-only save service health snapshot.
/// </summary>
public sealed record SaveHealthSnapshot(
    bool Ready,
    bool UsesPersistenceStore,
    int ProviderCount,
    int KnownSlotCount,
    SaveOperationStatus? LastListStatus,
    SaveOperationStatus? LastWriteStatus,
    SaveOperationStatus? LastLoadStatus,
    SaveOperationStatus? LastDeleteStatus,
    string? LastErrorCode);

/// <summary>
/// Event published after a save slot is written.
/// </summary>
public readonly record struct SaveSlotWrittenEvent(string SlotId, SaveOperationStatus Status, int ModuleCount);

/// <summary>
/// Event published after a save slot is loaded.
/// </summary>
public readonly record struct SaveSlotLoadedEvent(string SlotId, SaveOperationStatus Status, int RestoredModuleCount);

/// <summary>
/// Event published when a save slot load fails.
/// </summary>
public readonly record struct SaveSlotLoadFailedEvent(string SlotId, SaveOperationStatus Status, string ErrorCode);

/// <summary>
/// Event published after a save slot is deleted.
/// </summary>
public readonly record struct SaveSlotDeletedEvent(string SlotId, SaveOperationStatus Status, bool Deleted);
