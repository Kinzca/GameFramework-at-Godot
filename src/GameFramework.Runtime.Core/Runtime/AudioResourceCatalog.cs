namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Immutable audio resource catalog used to map audio keys to GF-RESOURCE keys.
/// </summary>
public sealed class AudioResourceCatalog
{
    private readonly IReadOnlyDictionary<string, AudioResourceDefinition> _definitions;

    /// <summary>Creates an audio resource catalog.</summary>
    public AudioResourceCatalog(IEnumerable<AudioResourceDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var map = new Dictionary<string, AudioResourceDefinition>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            if (map.ContainsKey(definition.AudioKey))
            {
                throw new ArgumentException("Duplicate audio resource definition: " + definition.AudioKey, nameof(definitions));
            }

            map[definition.AudioKey] = definition;
        }

        _definitions = map;
    }

    /// <summary>Gets all catalog definitions.</summary>
    public IReadOnlyList<AudioResourceDefinition> Definitions => _definitions.Values.ToArray();

    /// <summary>Resolves an audio key for a requested playback group.</summary>
    public AudioResourceResolveResult Resolve(string audioKey, AudioGroup requestedGroup)
    {
        if (!Enum.IsDefined(requestedGroup))
        {
            throw new ArgumentOutOfRangeException(nameof(requestedGroup), requestedGroup, "Audio group must be defined.");
        }

        if (!AudioKey.TryNormalize(audioKey, out var normalizedKey))
        {
            return AudioResourceResolveResult.Invalid(audioKey);
        }

        if (!_definitions.TryGetValue(normalizedKey, out var definition))
        {
            return AudioResourceResolveResult.Unknown(normalizedKey);
        }

        return definition.Group == requestedGroup
            ? AudioResourceResolveResult.Resolved(definition)
            : AudioResourceResolveResult.GroupMismatch(definition, requestedGroup);
    }
}
