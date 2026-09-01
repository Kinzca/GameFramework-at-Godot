using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.Runtime.FairyGui;

/// <summary>
/// Deterministic rule for one adapter-local FairyGUI UIForm layer role.
/// </summary>
public sealed record FairyGuiUiFormLayerPolicyRule
{
    /// <summary>Creates a layer policy rule.</summary>
    public FairyGuiUiFormLayerPolicyRule(
        FairyGuiUiFormLayerRole role,
        UiLayer frameworkLayer,
        int order,
        bool allowsMultipleEntries,
        bool allowsDuplicateKeys,
        bool supportsReplace,
        bool closesOnScreenReplace)
    {
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), "UIForm layer role must be defined.");
        }

        if (!Enum.IsDefined(frameworkLayer))
        {
            throw new ArgumentOutOfRangeException(nameof(frameworkLayer), "Framework UI layer must be defined.");
        }

        Role = role;
        FrameworkLayer = frameworkLayer;
        Order = order;
        AllowsMultipleEntries = allowsMultipleEntries;
        AllowsDuplicateKeys = allowsDuplicateKeys;
        SupportsReplace = supportsReplace;
        ClosesOnScreenReplace = closesOnScreenReplace;
    }

    /// <summary>Gets the adapter-local role.</summary>
    public FairyGuiUiFormLayerRole Role { get; }

    /// <summary>Gets the Core framework layer represented by this role.</summary>
    public UiLayer FrameworkLayer { get; }

    /// <summary>Gets deterministic draw/stack ordering where larger values are above smaller values.</summary>
    public int Order { get; }

    /// <summary>Gets whether more than one active entry may use this role.</summary>
    public bool AllowsMultipleEntries { get; }

    /// <summary>Gets whether the same UI key can be duplicated when the open request also allows duplicates.</summary>
    public bool AllowsDuplicateKeys { get; }

    /// <summary>Gets whether replace operations are valid for this role.</summary>
    public bool SupportsReplace { get; }

    /// <summary>Gets whether this role is closed when replacing the primary screen.</summary>
    public bool ClosesOnScreenReplace { get; }
}

/// <summary>
/// Adapter-local FairyGUI UIForm layer policy.
/// </summary>
public sealed class FairyGuiUiFormLayerPolicy
{
    private readonly IReadOnlyDictionary<FairyGuiUiFormLayerRole, FairyGuiUiFormLayerPolicyRule> _rulesByRole;

    /// <summary>Creates a layer policy from deterministic rules.</summary>
    public FairyGuiUiFormLayerPolicy(IEnumerable<FairyGuiUiFormLayerPolicyRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var ruleArray = rules.ToArray();
        if (ruleArray.Length == 0)
        {
            throw new ArgumentException("Layer policy must include at least one rule.", nameof(rules));
        }

        _rulesByRole = ruleArray.ToDictionary(rule => rule.Role);
        Rules = Array.AsReadOnly(ruleArray.OrderBy(rule => rule.Order).ThenBy(rule => rule.Role).ToArray());
    }

    /// <summary>Gets the default policy used by Project Default FairyGUI UIForms.</summary>
    public static FairyGuiUiFormLayerPolicy Default { get; } = CreateDefault();

    /// <summary>Gets policy rules in deterministic stack order.</summary>
    public IReadOnlyList<FairyGuiUiFormLayerPolicyRule> Rules { get; }

    /// <summary>Creates the default Project Default FairyGUI layer policy.</summary>
    public static FairyGuiUiFormLayerPolicy CreateDefault()
    {
        return new FairyGuiUiFormLayerPolicy(
        [
            new(
                FairyGuiUiFormLayerRole.Background,
                UiLayer.Background,
                order: 0,
                allowsMultipleEntries: false,
                allowsDuplicateKeys: false,
                supportsReplace: true,
                closesOnScreenReplace: false),
            new(
                FairyGuiUiFormLayerRole.Screen,
                UiLayer.Screen,
                order: 100,
                allowsMultipleEntries: false,
                allowsDuplicateKeys: false,
                supportsReplace: true,
                closesOnScreenReplace: true),
            new(
                FairyGuiUiFormLayerRole.Hud,
                UiLayer.Hud,
                order: 200,
                allowsMultipleEntries: false,
                allowsDuplicateKeys: false,
                supportsReplace: true,
                closesOnScreenReplace: false),
            new(
                FairyGuiUiFormLayerRole.Popup,
                UiLayer.Popup,
                order: 300,
                allowsMultipleEntries: true,
                allowsDuplicateKeys: true,
                supportsReplace: false,
                closesOnScreenReplace: true),
            new(
                FairyGuiUiFormLayerRole.Modal,
                UiLayer.Overlay,
                order: 500,
                allowsMultipleEntries: false,
                allowsDuplicateKeys: false,
                supportsReplace: false,
                closesOnScreenReplace: true),
            new(
                FairyGuiUiFormLayerRole.SystemOverlay,
                UiLayer.Overlay,
                order: 700,
                allowsMultipleEntries: true,
                allowsDuplicateKeys: false,
                supportsReplace: false,
                closesOnScreenReplace: false),
            new(
                FairyGuiUiFormLayerRole.Loading,
                UiLayer.Loading,
                order: 900,
                allowsMultipleEntries: false,
                allowsDuplicateKeys: false,
                supportsReplace: true,
                closesOnScreenReplace: true)
        ]);
    }

    /// <summary>Attempts to resolve a rule from a framework layer and optional role override.</summary>
    public bool TryResolveRule(
        UiLayer frameworkLayer,
        FairyGuiUiFormLayerRole? requestedRole,
        out FairyGuiUiFormLayerPolicyRule? rule)
    {
        rule = null;
        if (!Enum.IsDefined(frameworkLayer))
        {
            return false;
        }

        if (requestedRole is { } role)
        {
            if (!Enum.IsDefined(role) || !_rulesByRole.TryGetValue(role, out var requestedRule))
            {
                return false;
            }

            if (requestedRule.FrameworkLayer != frameworkLayer)
            {
                return false;
            }

            rule = requestedRule;
            return true;
        }

        var defaultRole = DefaultRoleFor(frameworkLayer);
        if (defaultRole is null || !_rulesByRole.TryGetValue(defaultRole.Value, out var defaultRule))
        {
            return false;
        }

        rule = defaultRule;
        return true;
    }

    /// <summary>Gets a rule by adapter-local role.</summary>
    public FairyGuiUiFormLayerPolicyRule GetRule(FairyGuiUiFormLayerRole role)
    {
        if (!_rulesByRole.TryGetValue(role, out var rule))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "UIForm layer role is not present in this policy.");
        }

        return rule;
    }

    /// <summary>Returns deterministic ordering for a role.</summary>
    public int OrderOf(FairyGuiUiFormLayerRole role)
    {
        return GetRule(role).Order;
    }

    private static FairyGuiUiFormLayerRole? DefaultRoleFor(UiLayer layer)
    {
        return layer switch
        {
            UiLayer.Background => FairyGuiUiFormLayerRole.Background,
            UiLayer.Hud => FairyGuiUiFormLayerRole.Hud,
            UiLayer.Screen => FairyGuiUiFormLayerRole.Screen,
            UiLayer.Popup => FairyGuiUiFormLayerRole.Popup,
            UiLayer.Overlay => FairyGuiUiFormLayerRole.SystemOverlay,
            UiLayer.Loading => FairyGuiUiFormLayerRole.Loading,
            _ => null
        };
    }
}
