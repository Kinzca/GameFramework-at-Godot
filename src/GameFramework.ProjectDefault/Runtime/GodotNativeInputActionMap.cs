using System.Collections.ObjectModel;
using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Project Default mapping from stable framework input keys to adapter-local Godot InputMap action names.
/// </summary>
public sealed class GodotNativeInputActionMap
{
    /// <summary>Framework action key for default left movement.</summary>
    public const string MoveLeft = "default.move.left";

    /// <summary>Framework action key for default right movement.</summary>
    public const string MoveRight = "default.move.right";

    /// <summary>Framework action key for default up movement.</summary>
    public const string MoveUp = "default.move.up";

    /// <summary>Framework action key for default down movement.</summary>
    public const string MoveDown = "default.move.down";

    /// <summary>Creates a Godot-native input action map.</summary>
    public GodotNativeInputActionMap(
        string mapId,
        InputProfileDescriptor profile,
        IReadOnlyDictionary<string, string> godotActionNamesByActionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapId);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(godotActionNamesByActionKey);

        MapId = mapId.Trim();
        Profile = profile;
        GodotActionNamesByActionKey = CopyMappings(godotActionNamesByActionKey);
        ActionKeys = Array.AsReadOnly(GodotActionNamesByActionKey.Keys.Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>Gets the stable adapter-local map id.</summary>
    public string MapId { get; }

    /// <summary>Gets the profile descriptor exposed through the input contract.</summary>
    public InputProfileDescriptor Profile { get; }

    /// <summary>Gets adapter-local Godot action names by framework action key.</summary>
    public IReadOnlyDictionary<string, string> GodotActionNamesByActionKey { get; }

    /// <summary>Gets deterministic framework action keys covered by this map.</summary>
    public IReadOnlyList<string> ActionKeys { get; }

    /// <summary>Creates the default Project Default keyboard/mouse friendly action map.</summary>
    public static GodotNativeInputActionMap CreateDefault()
    {
        var actionNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [InputDefaultActionKeys.Confirm] = "gf_default_confirm",
            [InputDefaultActionKeys.Cancel] = "gf_default_cancel",
            [InputDefaultActionKeys.Pause] = "gf_default_pause",
            [InputDefaultActionKeys.MoveX] = "gf_default_move_x",
            [InputDefaultActionKeys.MoveY] = "gf_default_move_y",
            [MoveLeft] = "gf_default_move_left",
            [MoveRight] = "gf_default_move_right",
            [MoveUp] = "gf_default_move_up",
            [MoveDown] = "gf_default_move_down"
        };

        var profile = new InputProfileDescriptor(
            "default.keyboard_mouse",
            actionNames.Keys.Order(StringComparer.Ordinal).ToArray(),
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                [InputDefaultActionKeys.MoveX] = 0.2f,
                [InputDefaultActionKeys.MoveY] = 0.2f,
                [MoveLeft] = 0.2f,
                [MoveRight] = 0.2f,
                [MoveUp] = 0.2f,
                [MoveDown] = 0.2f
            },
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [InputDefaultActionKeys.Confirm] = "glyph.keyboard.enter",
                [InputDefaultActionKeys.Cancel] = "glyph.keyboard.escape",
                [InputDefaultActionKeys.Pause] = "glyph.keyboard.escape",
                [InputDefaultActionKeys.MoveX] = "glyph.keyboard.axis.x",
                [InputDefaultActionKeys.MoveY] = "glyph.keyboard.axis.y",
                [MoveLeft] = "glyph.keyboard.a",
                [MoveRight] = "glyph.keyboard.d",
                [MoveUp] = "glyph.keyboard.w",
                [MoveDown] = "glyph.keyboard.s"
            });

        return new GodotNativeInputActionMap("project_default.godot_native", profile, actionNames);
    }

    /// <summary>Attempts to resolve the adapter-local Godot action name for a framework action key.</summary>
    public bool TryGetGodotActionName(string actionKey, out string godotActionName)
    {
        godotActionName = string.Empty;
        if (!InputActionKey.TryNormalize(actionKey, out var normalizedActionKey))
        {
            return false;
        }

        return GodotActionNamesByActionKey.TryGetValue(normalizedActionKey, out godotActionName!);
    }

    private static IReadOnlyDictionary<string, string> CopyMappings(
        IReadOnlyDictionary<string, string> mappings)
    {
        var copy = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in mappings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!InputActionKey.TryNormalize(pair.Key, out var normalizedActionKey))
            {
                throw new ArgumentException(
                    "Godot-native input action maps must use valid lowercase dotted framework action keys.",
                    nameof(mappings));
            }

            var godotActionName = pair.Value?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(godotActionName))
            {
                throw new ArgumentException("Godot InputMap action names cannot be blank.", nameof(mappings));
            }

            if (!copy.TryAdd(normalizedActionKey, godotActionName))
            {
                throw new ArgumentException(
                    $"Duplicate framework action key in Godot-native input action map: {normalizedActionKey}.",
                    nameof(mappings));
            }
        }

        return new ReadOnlyDictionary<string, string>(copy);
    }
}
