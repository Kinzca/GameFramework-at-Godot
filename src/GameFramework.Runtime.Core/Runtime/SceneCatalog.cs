namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable local scene catalog used by the first scene-key resolver slice.
/// </summary>
public sealed class SceneCatalog
{
    private readonly Dictionary<string, SceneCatalogEntry> _entriesByKey;

    /// <summary>Creates a scene catalog from static or editor-authored entries.</summary>
    public SceneCatalog(IEnumerable<SceneCatalogEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var copy = entries.ToArray();
        if (copy.Any(entry => entry is null))
        {
            throw new ArgumentException("Scene catalog entries cannot contain null values.", nameof(entries));
        }

        var duplicateKey = copy
            .GroupBy(entry => entry.SceneKey, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .Order(StringComparer.Ordinal)
            .FirstOrDefault();

        if (duplicateKey is not null)
        {
            throw new InvalidOperationException($"Duplicate scene key is not allowed: {duplicateKey}");
        }

        Entries = Array.AsReadOnly(copy);
        _entriesByKey = copy.ToDictionary(entry => entry.SceneKey, StringComparer.Ordinal);
    }

    /// <summary>Gets immutable catalog entries in construction order.</summary>
    public IReadOnlyList<SceneCatalogEntry> Entries { get; }

    /// <summary>Validates candidate catalog entry data before immutable entries are constructed.</summary>
    public static SceneCatalogValidationResult ValidateDefinitions(IEnumerable<SceneCatalogEntryDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);

        var validEntries = new List<SceneCatalogEntry>();
        var diagnostics = new List<SceneKeyValidationDiagnostic>();
        var candidates = new List<(SceneCatalogEntryDefinition Definition, SceneKeyValidationResult KeyValidation, SceneKeyValidationResult PathValidation)>();
        var keyCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var duplicateKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var definition in definitions)
        {
            if (definition is null)
            {
                diagnostics.Add(SceneKeyValidation.CreateEntryDiagnostic(
                    "gf.scene.entry.null",
                    "Scene catalog definitions cannot contain null values.",
                    sceneKey: null,
                    "Remove the null definition before constructing the local scene catalog."));
                continue;
            }

            var keyValidation = SceneKeyValidation.ValidateSceneKey(definition.SceneKey);
            if (!keyValidation.Succeeded)
            {
                diagnostics.Add(keyValidation.FirstDiagnostic!);
            }

            var normalizedKey = keyValidation.NormalizedValue;
            if (normalizedKey is not null)
            {
                keyCounts[normalizedKey] = keyCounts.GetValueOrDefault(normalizedKey) + 1;
            }

            var pathValidation = SceneKeyValidation.ValidateLocalScenePath(definition.Path, normalizedKey ?? definition.SceneKey);
            if (!pathValidation.Succeeded)
            {
                diagnostics.Add(pathValidation.FirstDiagnostic!);
            }

            candidates.Add((definition, keyValidation, pathValidation));
        }

        foreach (var candidate in candidates)
        {
            var normalizedKey = candidate.KeyValidation.NormalizedValue;
            if (normalizedKey is not null && keyCounts[normalizedKey] > 1 && duplicateKeys.Add(normalizedKey))
            {
                diagnostics.Add(SceneKeyValidation.CreateDuplicateSceneKeyDiagnostic(normalizedKey));
            }
        }

        foreach (var candidate in candidates)
        {
            var normalizedKey = candidate.KeyValidation.NormalizedValue;
            if (candidate.KeyValidation.Succeeded && candidate.PathValidation.Succeeded && !duplicateKeys.Contains(normalizedKey!))
            {
                validEntries.Add(new SceneCatalogEntry(
                    candidate.KeyValidation.NormalizedValue!,
                    candidate.PathValidation.NormalizedValue!,
                    candidate.Definition.ExpectedType ?? SceneCatalogEntry.PackedSceneExpectedType,
                    candidate.Definition.DiagnosticName,
                    candidate.Definition.DisplayName));
            }
        }

        return new SceneCatalogValidationResult(
            Array.AsReadOnly(validEntries.ToArray()),
            Array.AsReadOnly(diagnostics.ToArray()));
    }

    /// <summary>Creates the framework's static local baseline scene catalog.</summary>
    public static SceneCatalog CreateDefault()
    {
        return new SceneCatalog(
        [
            new SceneCatalogEntry(
                "scene.default.loading",
                "res://scenes/default/Loading.tscn",
                diagnosticName: "default-loading",
                displayName: "Default Loading"),
            new SceneCatalogEntry(
                "scene.default.main_menu",
                "res://scenes/default/MainMenu.tscn",
                diagnosticName: "default-main-menu",
                displayName: "Default Main Menu")
        ]);
    }

    /// <summary>Attempts to get a catalog entry by stable scene key.</summary>
    public bool TryGet(string sceneKey, out SceneCatalogEntry? entry)
    {
        var validation = SceneKeyValidation.ValidateSceneKey(sceneKey);
        if (!validation.Succeeded)
        {
            entry = null;
            return false;
        }

        return _entriesByKey.TryGetValue(validation.NormalizedValue!, out entry);
    }
}
