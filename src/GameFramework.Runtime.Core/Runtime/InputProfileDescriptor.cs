using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain framework input profile descriptor.
/// </summary>
public sealed record InputProfileDescriptor
{
    /// <summary>Creates an input profile descriptor.</summary>
    public InputProfileDescriptor(
        string profileId,
        IReadOnlyList<string>? requiredActionKeys,
        IReadOnlyDictionary<string, float>? deadzones,
        IReadOnlyDictionary<string, string>? promptGlyphKeys)
    {
        ArgumentNullException.ThrowIfNull(profileId);
        ProfileId = profileId.Trim();
        RequiredActionKeys = Array.AsReadOnly((requiredActionKeys ?? Array.Empty<string>())
            .Select(value => value?.Trim() ?? string.Empty)
            .ToArray());
        DeadzoneEntries = CopyDeadzoneEntries(deadzones);
        PromptGlyphKeyEntries = CopyPromptGlyphKeyEntries(promptGlyphKeys);
        Deadzones = ProjectDeadzoneDictionary(DeadzoneEntries);
        PromptGlyphKeys = ProjectPromptGlyphDictionary(PromptGlyphKeyEntries);
    }

    /// <summary>Gets the normalized profile id.</summary>
    public string ProfileId { get; }

    /// <summary>Gets required action keys for this profile.</summary>
    public IReadOnlyList<string> RequiredActionKeys { get; }

    /// <summary>Gets per-action deadzones as plain normalized values.</summary>
    public IReadOnlyDictionary<string, float> Deadzones { get; }

    /// <summary>Gets prompt glyph lookup keys by action key.</summary>
    public IReadOnlyDictionary<string, string> PromptGlyphKeys { get; }

    internal IReadOnlyList<InputProfileDeadzoneEntry> DeadzoneEntries { get; }

    internal IReadOnlyList<InputProfilePromptGlyphEntry> PromptGlyphKeyEntries { get; }

    private static IReadOnlyList<InputProfileDeadzoneEntry> CopyDeadzoneEntries(IReadOnlyDictionary<string, float>? deadzones)
    {
        if (deadzones is null || deadzones.Count == 0)
        {
            return Array.Empty<InputProfileDeadzoneEntry>();
        }

        return Array.AsReadOnly(deadzones
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new InputProfileDeadzoneEntry(pair.Key?.Trim() ?? string.Empty, pair.Value))
            .ToArray());
    }

    private static IReadOnlyList<InputProfilePromptGlyphEntry> CopyPromptGlyphKeyEntries(IReadOnlyDictionary<string, string>? promptGlyphKeys)
    {
        if (promptGlyphKeys is null || promptGlyphKeys.Count == 0)
        {
            return Array.Empty<InputProfilePromptGlyphEntry>();
        }

        return Array.AsReadOnly(promptGlyphKeys
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new InputProfilePromptGlyphEntry(
                pair.Key?.Trim() ?? string.Empty,
                pair.Value?.Trim() ?? string.Empty))
            .ToArray());
    }

    private static IReadOnlyDictionary<string, float> ProjectDeadzoneDictionary(
        IReadOnlyList<InputProfileDeadzoneEntry> entries)
    {
        var copy = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            copy.TryAdd(entry.ActionKey, entry.Deadzone);
        }

        return new ReadOnlyDictionary<string, float>(copy);
    }

    private static IReadOnlyDictionary<string, string> ProjectPromptGlyphDictionary(
        IReadOnlyList<InputProfilePromptGlyphEntry> entries)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            copy.TryAdd(entry.ActionKey, entry.GlyphKey);
        }

        return new ReadOnlyDictionary<string, string>(copy);
    }
}

internal sealed record InputProfileDeadzoneEntry(string ActionKey, float Deadzone);

internal sealed record InputProfilePromptGlyphEntry(string ActionKey, string GlyphKey);
