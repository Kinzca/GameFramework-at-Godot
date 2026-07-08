using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Plain options for opening a UI surface.
/// </summary>
public sealed record UiOpenOptions
{
    private static readonly IReadOnlyDictionary<string, string> EmptyParameters =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>());

    /// <summary>Creates UI open options.</summary>
    public UiOpenOptions(
        UiLayer layer = UiLayer.Screen,
        bool allowDuplicate = false,
        IReadOnlyDictionary<string, string>? parameters = null)
    {
        if (!Enum.IsDefined(layer))
        {
            throw new ArgumentOutOfRangeException(nameof(layer), "UI layer must be a defined framework layer.");
        }

        Layer = layer;
        AllowDuplicate = allowDuplicate;
        Parameters = CopyParameters(parameters);
    }

    /// <summary>Gets the requested framework layer.</summary>
    public UiLayer Layer { get; }

    /// <summary>Gets whether more than one instance for the same key may be opened.</summary>
    public bool AllowDuplicate { get; }

    /// <summary>Gets plain string parameters passed to the adapter.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }

    private static IReadOnlyDictionary<string, string> CopyParameters(IReadOnlyDictionary<string, string>? parameters)
    {
        if (parameters is null || parameters.Count == 0)
        {
            return EmptyParameters;
        }

        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in parameters)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            copy.Add(key.Trim(), value?.Trim() ?? string.Empty);
        }

        return new ReadOnlyDictionary<string, string>(copy);
    }
}
