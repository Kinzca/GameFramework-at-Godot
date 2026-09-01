using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>Plain Project Default runtime state persisted by the default save provider.</summary>
public sealed record ProjectDefaultRuntimeStateSnapshot(
    string LastProcedureId,
    string LastSceneKey);

/// <summary>Stores only Project Default-owned stable runtime keys.</summary>
public interface IProjectDefaultRuntimeState
{
    /// <summary>Gets a thread-safe plain-value snapshot.</summary>
    ProjectDefaultRuntimeStateSnapshot Snapshot { get; }

    /// <summary>Updates the stable keys without triggering Procedure or scene transitions.</summary>
    void Update(string lastProcedureId, string lastSceneKey);

    /// <summary>Clears the in-memory keys.</summary>
    void Clear();
}

/// <summary>Thread-safe plain state holder for Project Default persistence.</summary>
public sealed class ProjectDefaultRuntimeState : IProjectDefaultRuntimeState
{
    private readonly object _sync = new();
    private string _lastProcedureId = string.Empty;
    private string _lastSceneKey = string.Empty;

    /// <inheritdoc />
    public ProjectDefaultRuntimeStateSnapshot Snapshot
    {
        get
        {
            lock (_sync)
            {
                return new ProjectDefaultRuntimeStateSnapshot(_lastProcedureId, _lastSceneKey);
            }
        }
    }

    /// <inheritdoc />
    public void Update(string lastProcedureId, string lastSceneKey)
    {
        var normalizedProcedureId = NormalizeProcedureId(lastProcedureId);
        var normalizedSceneKey = NormalizeSceneKey(lastSceneKey);
        lock (_sync)
        {
            _lastProcedureId = normalizedProcedureId;
            _lastSceneKey = normalizedSceneKey;
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_sync)
        {
            _lastProcedureId = string.Empty;
            _lastSceneKey = string.Empty;
        }
    }

    private static string NormalizeProcedureId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var validation = SettingsValidation.ValidateKey(value);
        if (!validation.Succeeded)
        {
            throw new ArgumentException(validation.FirstDiagnostic?.Message ?? "Procedure id is invalid.", nameof(value));
        }

        return ProcedureDescriptor.RequireProcedureId(validation.NormalizedKey!);
    }

    private static string NormalizeSceneKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var validation = SceneKeyValidation.ValidateSceneKey(value);
        if (!validation.Succeeded)
        {
            throw new ArgumentException(validation.FirstDiagnostic?.Message ?? "Scene key is invalid.", nameof(value));
        }

        return validation.NormalizedValue!;
    }
}

/// <summary>
/// Project Default save provider for the last stable Procedure and scene keys.
/// Restore only updates <see cref="IProjectDefaultRuntimeState"/> and never performs runtime navigation.
/// </summary>
public sealed class ProjectDefaultRuntimeSaveDataProvider : ISaveDataProvider
{
    /// <summary>Stable provider module id.</summary>
    public const string ProviderModuleId = "project_default.runtime";

    /// <summary>Current provider payload schema version.</summary>
    public const int ProviderPayloadVersion = 1;

    /// <summary>Stable payload field for the last Procedure id.</summary>
    public const string LastProcedureIdField = "last_procedure_id";

    /// <summary>Stable payload field for the last scene key.</summary>
    public const string LastSceneKeyField = "last_scene_key";

    private readonly IProjectDefaultRuntimeState _state;

    /// <summary>Creates a provider for the supplied plain state holder.</summary>
    public ProjectDefaultRuntimeSaveDataProvider(IProjectDefaultRuntimeState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    /// <inheritdoc />
    public string ModuleId => ProviderModuleId;

    /// <inheritdoc />
    public int PayloadVersion => ProviderPayloadVersion;

    /// <inheritdoc />
    public SaveProviderCategory Category => SaveProviderCategory.Project;

    /// <inheritdoc />
    public Task<SavePayload> CaptureAsync(SaveCaptureContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = _state.Snapshot;
        return Task.FromResult(new SavePayload(
            ModuleId,
            PayloadVersion,
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [LastProcedureIdField] = snapshot.LastProcedureId,
                [LastSceneKeyField] = snapshot.LastSceneKey
            }));
    }

    /// <inheritdoc />
    public Task<SaveProviderRestoreResult> RestoreAsync(
        SavePayload payload,
        SaveRestoreContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.Equals(payload.ModuleId, ModuleId, StringComparison.Ordinal) ||
            payload.PayloadVersion != PayloadVersion ||
            !TryReadString(payload.Values, LastProcedureIdField, out var lastProcedureId) ||
            !TryReadString(payload.Values, LastSceneKeyField, out var lastSceneKey))
        {
            return Task.FromResult(SaveProviderRestoreResult.Failure(
                "Project Default runtime payload is missing required v1 stable-key fields.",
                "gf.project_default.save.payload_invalid"));
        }

        try
        {
            _state.Update(lastProcedureId, lastSceneKey);
            return Task.FromResult(SaveProviderRestoreResult.Success(
                "Project Default runtime stable keys restored without runtime navigation."));
        }
        catch (ArgumentException)
        {
            return Task.FromResult(SaveProviderRestoreResult.Failure(
                "Project Default runtime payload contains invalid stable-key values.",
                "gf.project_default.save.payload_invalid"));
        }
    }

    private static bool TryReadString(
        IReadOnlyDictionary<string, object?> values,
        string key,
        out string value)
    {
        if (values.TryGetValue(key, out var raw) && raw is string text)
        {
            value = text;
            return true;
        }

        value = string.Empty;
        return false;
    }
}
