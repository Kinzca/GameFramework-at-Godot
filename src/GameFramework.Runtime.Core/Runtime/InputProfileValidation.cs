namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Pure Core validation for input action keys and profile descriptors.
/// </summary>
public static class InputProfileValidation
{
    private static readonly HashSet<string> ReservedRawActionNames = new(StringComparer.Ordinal)
    {
        "ui_accept",
        "ui_cancel",
        "ui_left",
        "ui_right",
        "ui_up",
        "ui_down",
        "ui_select",
        "ui_focus_next",
        "ui_focus_prev",
        "ui_page_up",
        "ui_page_down",
        "ui_home",
        "ui_end",
        "ui_cut",
        "ui_copy",
        "ui_paste",
        "ui_undo",
        "ui_redo"
    };

    private static readonly string[] ForbiddenPayloadTokens =
    [
        "godot.",
        "inputevent",
        "inputmap",
        "joybutton",
        "joyaxis",
        "variant",
        "input" + "helper",
        "fairy" + "gui",
        "sound" + "manager",
        "project" + "default"
    ];

    /// <summary>Validates a profile against the framework default required actions.</summary>
    public static InputValidationReport Validate(InputProfileDescriptor profile)
    {
        return Validate(profile, InputDefaultActionKeys.RequiredCoreActions);
    }

    /// <summary>Validates a profile against explicit required action keys.</summary>
    public static InputValidationReport Validate(
        InputProfileDescriptor profile,
        IEnumerable<string> requiredActionKeys)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(requiredActionKeys);

        var issues = new List<InputValidationIssue>();
        var requiredDefaults = NormalizeRequiredActionSet(requiredActionKeys, issues);
        var profileActions = ValidateRequiredActionKeys(profile.RequiredActionKeys, issues);
        ValidateProfileId(profile.ProfileId, issues);
        ValidateMissingRequiredActions(requiredDefaults, profileActions, issues);
        ValidateDeadzones(profile.DeadzoneEntries, issues);
        ValidatePromptGlyphKeys(profile.PromptGlyphKeyEntries, issues);

        return issues.Any(issue => issue.Severity == InputValidationSeverity.Error)
            ? InputValidationReport.Invalid(profile.ProfileId, issues)
            : InputValidationReport.Valid(profile.ProfileId);
    }

    /// <summary>Returns whether a candidate framework action key is valid for profile use.</summary>
    public static bool TryNormalizeActionKey(string? actionKey, out string normalizedActionKey)
    {
        normalizedActionKey = string.Empty;
        if (!InputActionKey.TryNormalize(actionKey, out var normalized))
        {
            return false;
        }

        if (ReservedRawActionNames.Contains(normalized))
        {
            return false;
        }

        normalizedActionKey = normalized;
        return true;
    }

    private static HashSet<string> NormalizeRequiredActionSet(
        IEnumerable<string> requiredActionKeys,
        ICollection<InputValidationIssue> issues)
    {
        var normalized = new HashSet<string>(StringComparer.Ordinal);
        foreach (var requiredActionKey in requiredActionKeys)
        {
            if (TryNormalizeActionKey(requiredActionKey, out var key))
            {
                normalized.Add(key);
                continue;
            }

            issues.Add(new InputValidationIssue(
                InputValidationSeverity.Error,
                "gf.input.profile.required_invalid",
                "Required input action policy contains an invalid action key."));
        }

        return normalized;
    }

    private static HashSet<string> ValidateRequiredActionKeys(
        IReadOnlyList<string> actionKeys,
        ICollection<InputValidationIssue> issues)
    {
        var normalized = new HashSet<string>(StringComparer.Ordinal);
        foreach (var actionKey in actionKeys)
        {
            if (ContainsForbiddenPayload(actionKey))
            {
                AddPluginPayloadIssue(issues);
                continue;
            }

            if (IsReservedRawActionName(actionKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.action.reserved",
                    "Input profile used a reserved raw engine action name; use a lowercase dotted framework action key instead."));
                continue;
            }

            if (!InputActionKey.TryNormalize(actionKey, out var key))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.action.malformed",
                    "Input action keys must be lowercase dotted framework keys."));
                continue;
            }

            if (!normalized.Add(key))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.action.duplicate",
                    "Input profile contains duplicate action keys after normalization."));
            }
        }

        return normalized;
    }

    private static void ValidateProfileId(string profileId, ICollection<InputValidationIssue> issues)
    {
        if (ContainsForbiddenPayload(profileId))
        {
            AddPluginPayloadIssue(issues);
            return;
        }

        if (!InputActionKey.TryNormalize(profileId, out _))
        {
            issues.Add(new InputValidationIssue(
                InputValidationSeverity.Error,
                "gf.input.profile.id.invalid",
                "Input profile id must be a lowercase dotted stable id."));
        }
    }

    private static void ValidateMissingRequiredActions(
        IReadOnlySet<string> requiredDefaults,
        IReadOnlySet<string> profileActions,
        ICollection<InputValidationIssue> issues)
    {
        foreach (var requiredAction in requiredDefaults)
        {
            if (profileActions.Contains(requiredAction))
            {
                continue;
            }

            issues.Add(new InputValidationIssue(
                InputValidationSeverity.Error,
                "gf.input.profile.required_missing",
                $"Input profile is missing required action key {requiredAction}."));
        }
    }

    private static void ValidateDeadzones(
        IReadOnlyList<InputProfileDeadzoneEntry> deadzones,
        ICollection<InputValidationIssue> issues)
    {
        var normalizedActionKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in deadzones)
        {
            if (ContainsForbiddenPayload(entry.ActionKey))
            {
                AddPluginPayloadIssue(issues);
                continue;
            }

            if (!TryNormalizeActionKey(entry.ActionKey, out var normalizedActionKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.deadzone.action_invalid",
                    "Input profile deadzone entry uses an invalid action key."));
            }
            else if (!normalizedActionKeys.Add(normalizedActionKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.deadzone.duplicate",
                    "Input profile contains duplicate deadzone action keys after normalization."));
            }

            if (!float.IsFinite(entry.Deadzone) || entry.Deadzone < 0f || entry.Deadzone > 1f)
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.deadzone.invalid",
                    "Input profile deadzones must be finite normalized values in the 0..1 range."));
            }
        }
    }

    private static void ValidatePromptGlyphKeys(
        IReadOnlyList<InputProfilePromptGlyphEntry> promptGlyphKeys,
        ICollection<InputValidationIssue> issues)
    {
        var normalizedActionKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in promptGlyphKeys)
        {
            if (ContainsForbiddenPayload(entry.ActionKey) || ContainsForbiddenPayload(entry.GlyphKey))
            {
                AddPluginPayloadIssue(issues);
                continue;
            }

            if (!TryNormalizeActionKey(entry.ActionKey, out var normalizedActionKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.glyph.action_invalid",
                    "Input profile prompt glyph entry uses an invalid action key."));
            }
            else if (!normalizedActionKeys.Add(normalizedActionKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.glyph.duplicate",
                    "Input profile contains duplicate prompt glyph action keys after normalization."));
            }

            if (string.IsNullOrWhiteSpace(entry.GlyphKey))
            {
                issues.Add(new InputValidationIssue(
                    InputValidationSeverity.Error,
                    "gf.input.glyph.invalid",
                    "Input profile prompt glyph keys must be non-empty plain text keys."));
            }
        }
    }

    private static bool IsReservedRawActionName(string? actionKey)
    {
        return actionKey is not null &&
               ReservedRawActionNames.Contains(actionKey.Trim().ToLowerInvariant());
    }

    private static bool ContainsForbiddenPayload(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().ToLowerInvariant();
        return ForbiddenPayloadTokens.Any(token => normalized.Contains(token, StringComparison.Ordinal));
    }

    private static void AddPluginPayloadIssue(ICollection<InputValidationIssue> issues)
    {
        issues.Add(new InputValidationIssue(
            InputValidationSeverity.Error,
            "gf.input.profile.plugin_payload",
            "Input profile payload leaked adapter or middleware-specific data into the Core profile boundary."));
    }
}
