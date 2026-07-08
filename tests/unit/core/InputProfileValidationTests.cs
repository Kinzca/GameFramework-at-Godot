using GameFrameworkAtGodot.Core;

internal static class InputProfileValidationTests
{
    public static void DefaultActionKeysAreLowercaseDottedAndValid()
    {
        foreach (var actionKey in InputDefaultActionKeys.RequiredCoreActions)
        {
            TestAssert.True(InputActionKey.TryNormalize(actionKey, out var normalized), $"{actionKey} should normalize.");
            TestAssert.Equal(actionKey, normalized);
            TestAssert.True(actionKey.Contains('.', StringComparison.Ordinal), $"{actionKey} should be dotted.");
        }

        var profile = CreateValidProfile();
        var report = InputProfileValidation.Validate(profile);

        TestAssert.Equal(InputValidationStatus.Valid, report.Status);
        TestAssert.True(report.Succeeded, "Complete default action profile should validate.");
        TestAssert.Equal(0, report.Issues.Count);
    }

    public static void ActionKeyValidationRejectsMalformedReservedAndDuplicateKeys()
    {
        var profile = new InputProfileDescriptor(
            "core.fallback",
            [
                InputDefaultActionKeys.Confirm,
                " default.confirm ",
                "Default.Cancel",
                "ui_accept",
                "default/pause",
                InputDefaultActionKeys.MoveX,
                InputDefaultActionKeys.MoveY
            ],
            deadzones: null,
            promptGlyphKeys: null);

        var report = InputProfileValidation.Validate(profile);

        AssertInvalid(report);
        AssertIssue(report, "gf.input.action.duplicate");
        AssertIssue(report, "gf.input.action.malformed");
        AssertIssue(report, "gf.input.action.reserved");
        AssertIssue(report, "gf.input.profile.required_missing");
    }

    public static void ProfileValidationRejectsMissingRequiredActionsInvalidDeadzonesAndPluginPayloads()
    {
        var profile = new InputProfileDescriptor(
            "core.fallback",
            [InputDefaultActionKeys.Confirm, InputDefaultActionKeys.Cancel, InputDefaultActionKeys.Pause],
            new Dictionary<string, float>
            {
                [InputDefaultActionKeys.MoveX] = 1.1f,
                [InputDefaultActionKeys.MoveY] = float.NaN,
                ["default/move/raw"] = 0.25f
            },
            new Dictionary<string, string>
            {
                [InputDefaultActionKeys.Confirm] = "",
                [InputDefaultActionKeys.Cancel] = "inputhelper.keyboard.enter"
            });

        var report = InputProfileValidation.Validate(profile);

        AssertInvalid(report);
        AssertIssue(report, "gf.input.profile.required_missing");
        AssertIssue(report, "gf.input.deadzone.invalid");
        AssertIssue(report, "gf.input.deadzone.action_invalid");
        AssertIssue(report, "gf.input.glyph.invalid");
        AssertIssue(report, "gf.input.profile.plugin_payload");
    }

    public static void ProfileDescriptorsPreserveRawPlainValuesForValidation()
    {
        var profile = new InputProfileDescriptor(
            " core.fallback ",
            [" default.confirm ", "default.confirm", "Default.Cancel"],
            new Dictionary<string, float> { [" default.move.x "] = 0.2f },
            new Dictionary<string, string> { [" default.confirm "] = " glyph.keyboard.enter " });

        TestAssert.Equal("core.fallback", profile.ProfileId);
        TestAssert.Equal("default.confirm", profile.RequiredActionKeys[0]);
        TestAssert.Equal("default.confirm", profile.RequiredActionKeys[1]);
        TestAssert.Equal("Default.Cancel", profile.RequiredActionKeys[2]);
        TestAssert.True(profile.Deadzones.ContainsKey("default.move.x"), "Deadzone keys should be trimmed but not otherwise normalized.");
        TestAssert.Equal("glyph.keyboard.enter", profile.PromptGlyphKeys["default.confirm"]);
    }

    public static void ProfileValidationReportsDeadzoneAndGlyphDuplicateCollisions()
    {
        var profile = new InputProfileDescriptor(
            "core.fallback",
            InputDefaultActionKeys.RequiredCoreActions,
            new Dictionary<string, float>
            {
                [" default.move.x "] = 0.2f,
                [InputDefaultActionKeys.MoveX] = 0.3f
            },
            new Dictionary<string, string>
            {
                [" default.confirm "] = "glyph.keyboard.enter",
                [InputDefaultActionKeys.Confirm] = "glyph.keyboard.return"
            });

        var report = InputProfileValidation.Validate(profile);

        AssertInvalid(report);
        AssertIssue(report, "gf.input.deadzone.duplicate");
        AssertIssue(report, "gf.input.glyph.duplicate");
        TestAssert.Equal(1, profile.Deadzones.Count);
        TestAssert.Equal(1, profile.PromptGlyphKeys.Count);
    }

    private static InputProfileDescriptor CreateValidProfile()
    {
        return new InputProfileDescriptor(
            "core.fallback",
            InputDefaultActionKeys.RequiredCoreActions,
            new Dictionary<string, float>
            {
                [InputDefaultActionKeys.MoveX] = 0.2f,
                [InputDefaultActionKeys.MoveY] = 0.2f
            },
            new Dictionary<string, string>
            {
                [InputDefaultActionKeys.Confirm] = "glyph.keyboard.enter",
                [InputDefaultActionKeys.Cancel] = "glyph.keyboard.escape"
            });
    }

    private static void AssertInvalid(InputValidationReport report)
    {
        TestAssert.Equal(InputValidationStatus.Invalid, report.Status);
        TestAssert.True(!report.Succeeded, "Invalid input profile report should not claim success.");
    }

    private static void AssertIssue(InputValidationReport report, string code)
    {
        TestAssert.True(report.Issues.Any(issue => issue.Code == code), $"Expected input validation issue {code}.");
    }
}
