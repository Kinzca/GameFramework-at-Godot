using System.Reflection;
using GameFrameworkAtGodot.Core;

internal static class RuntimeDebugPanelModelTests
{
    private static readonly string[] ForbiddenSourceTokens =
    [
        "using Godot",
        "EditorDebuggerPlugin",
        "EngineProfiler",
        "Performance.",
        "ProjectDefault",
        "FairyGUI",
        "SoundManager",
        "InputHelper",
        "PhantomCamera",
        "GodotObject",
        "Variant",
        "StringName",
        "Callable"
    ];

    public static void DebugPanelReadModelExposesStableSectionsRowsValuesActionsAndTimestamps()
    {
        RequireProperty(typeof(RuntimeDebugPanelReport), nameof(RuntimeDebugPanelReport.CapturedAtUtc), typeof(DateTimeOffset));
        RequireProperty(typeof(RuntimeDebugPanelReport), nameof(RuntimeDebugPanelReport.Sections), typeof(IReadOnlyList<RuntimeDebugPanelSection>));
        RequireProperty(typeof(RuntimeDebugPanelReport), nameof(RuntimeDebugPanelReport.Source), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.SectionId), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.Title), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.Status), typeof(RuntimeDebugPanelStatus));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.Rows), typeof(IReadOnlyList<RuntimeDebugPanelRow>));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.Actions), typeof(IReadOnlyList<RuntimeDebugPanelAction>));
        RequireProperty(typeof(RuntimeDebugPanelSection), nameof(RuntimeDebugPanelSection.UpdatedAtUtc), typeof(DateTimeOffset));
        RequireProperty(typeof(RuntimeDebugPanelRow), nameof(RuntimeDebugPanelRow.RowId), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelRow), nameof(RuntimeDebugPanelRow.Label), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelRow), nameof(RuntimeDebugPanelRow.Status), typeof(RuntimeDebugPanelStatus));
        RequireProperty(typeof(RuntimeDebugPanelRow), nameof(RuntimeDebugPanelRow.Values), typeof(IReadOnlyList<RuntimeDebugPanelValue>));
        RequireProperty(typeof(RuntimeDebugPanelRow), nameof(RuntimeDebugPanelRow.Actions), typeof(IReadOnlyList<RuntimeDebugPanelAction>));
        RequireProperty(typeof(RuntimeDebugPanelValue), nameof(RuntimeDebugPanelValue.Key), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelValue), nameof(RuntimeDebugPanelValue.Label), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelValue), nameof(RuntimeDebugPanelValue.DisplayValue), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelValue), nameof(RuntimeDebugPanelValue.Kind), typeof(RuntimeDebugPanelValueKind));
        RequireProperty(typeof(RuntimeDebugPanelValue), nameof(RuntimeDebugPanelValue.IsRedacted), typeof(bool));
        RequireProperty(typeof(RuntimeDebugPanelAction), nameof(RuntimeDebugPanelAction.ActionId), typeof(string));
        RequireProperty(typeof(RuntimeDebugPanelAction), nameof(RuntimeDebugPanelAction.Kind), typeof(RuntimeDebugPanelActionKind));

        var localTime = new DateTimeOffset(2026, 7, 8, 12, 0, 0, TimeSpan.FromHours(8));
        var rowTime = new DateTimeOffset(2026, 7, 8, 12, 1, 0, TimeSpan.FromHours(8));
        var action = new RuntimeDebugPanelAction(
            "inspect.health",
            "Inspect health",
            "Open the read-only health section.",
            RuntimeDebugPanelActionKind.Inspect,
            RuntimeDebugPanelSectionIds.Health);
        var row = new RuntimeDebugPanelRow(
            "boot.core",
            "Core Boot",
            RuntimeDebugPanelStatus.Visible,
            [
                RuntimeDebugPanelValue.Plain("boot.state", "State", "Ready", RuntimeDebugPanelValueKind.Status),
                RuntimeDebugPanelValue.Plain("boot.service_count", "Services", "18", RuntimeDebugPanelValueKind.Count)
            ],
            [action],
            rowTime);
        var section = new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Boot,
            "Boot",
            RuntimeDebugPanelStatus.Visible,
            [row],
            [action],
            "Core boot is ready.",
            rowTime);
        var report = new RuntimeDebugPanelReport(localTime, [section], "unit-test");

        TestAssert.Equal(new DateTimeOffset(2026, 7, 8, 4, 0, 0, TimeSpan.Zero), report.CapturedAtUtc);
        TestAssert.Equal("unit-test", report.Source);
        TestAssert.Equal(RuntimeDebugPanelSectionIds.Boot, report.Sections[0].SectionId);
        TestAssert.Equal("Core Boot", report.Sections[0].Rows[0].Label);
        TestAssert.Equal("Ready", report.Sections[0].Rows[0].Values[0].DisplayValue);
        TestAssert.Equal(RuntimeDebugPanelActionKind.Inspect, report.Sections[0].Actions[0].Kind);
        TestAssert.Equal(new DateTimeOffset(2026, 7, 8, 4, 1, 0, TimeSpan.Zero), report.Sections[0].UpdatedAtUtc);
        TestAssert.Equal(new DateTimeOffset(2026, 7, 8, 4, 1, 0, TimeSpan.Zero), report.Sections[0].Rows[0].UpdatedAtUtc);

        var emptyReport = new RuntimeDebugPanelReport(DateTimeOffset.UnixEpoch, sections: null);
        TestAssert.Equal(0, emptyReport.Sections.Count);

        var documentAction = new RuntimeDebugPanelAction(
            "open.story",
            "Open Story",
            "Open the project-relative Story document.",
            RuntimeDebugPanelActionKind.OpenDocument,
            "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/story-001-debug-snapshot-read-model-and-panel-contract.md");
        TestAssert.Equal(
            "ccgs-data/production/epics/gf-debugger-minimal-runtime-debug-panel/story-001-debug-snapshot-read-model-and-panel-contract.md",
            documentAction.Target);
    }

    public static void DebugPanelModelsRemainPureCoreAndAvoidGodotProjectDefaultTypes()
    {
        foreach (var type in RuntimeDebugPanelPublicTypes())
        {
            AssertPublicApiIsPlain(type);
        }

        foreach (var path in RuntimeDebugPanelSourceFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenSourceTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(path)} should not contain forbidden debug boundary token {token}.");
            }
        }
    }

    public static void RedactedValuesNeverExposeRawSecretThroughDisplaySurface()
    {
        const string secret = "super-secret-token";
        var redacted = new RuntimeDebugPanelValue(
            "network.auth_token",
            "Auth Token",
            secret,
            RuntimeDebugPanelValueKind.Text,
            isRedacted: true,
            redactionReason: "credential");

        TestAssert.True(redacted.IsRedacted, "Redacted debug values should expose the redaction flag.");
        TestAssert.Equal(RuntimeDebugPanelValueKind.Redacted, redacted.Kind);
        TestAssert.Equal("[redacted]", redacted.DisplayValue);
        TestAssert.Equal("credential", redacted.RedactionReason);

        foreach (var value in PublicStringValues(redacted))
        {
            TestAssert.True(
                !value.Contains(secret, StringComparison.Ordinal),
                "Redacted debug values must not expose the unsafe raw value through public strings.");
        }
    }

    public static void RedactedValuesSanitizeUnsafeRedactionReason()
    {
        const string secret = "super-secret-token";
        var unsafeReason = RuntimeDebugPanelValue.Redacted("network.auth_token", "Auth Token", secret);
        var unsafePath = RuntimeDebugPanelValue.Redacted("build.local_path", "Local Path", "/Users/chengyibo/.codex/token.txt");
        var explicitCategory = RuntimeDebugPanelValue.Redacted("network.cookie", "Cookie", "credential");

        TestAssert.Equal("sensitive", unsafeReason.RedactionReason);
        TestAssert.Equal("sensitive", unsafePath.RedactionReason);
        TestAssert.Equal("credential", explicitCategory.RedactionReason);

        foreach (var value in PublicStringValues(unsafeReason).Concat(PublicStringValues(unsafePath)))
        {
            TestAssert.True(
                !value.Contains(secret, StringComparison.Ordinal) &&
                !value.Contains("/Users/chengyibo", StringComparison.Ordinal),
                "Unsafe redaction reasons must not expose raw values through public strings.");
        }
    }

    public static void ActionTargetsRejectAbsolutePathsTraversalUrisAndSecrets()
    {
        var sectionTarget = new RuntimeDebugPanelAction(
            "inspect.health",
            "Inspect Health",
            "Open the health section.",
            RuntimeDebugPanelActionKind.Inspect,
            RuntimeDebugPanelSectionIds.Health);
        TestAssert.Equal(RuntimeDebugPanelSectionIds.Health, sectionTarget.Target);

        TestAssert.Throws<ArgumentException>(() => new RuntimeDebugPanelAction(
            "open.absolute",
            "Open",
            "Unsafe absolute path.",
            RuntimeDebugPanelActionKind.OpenDocument,
            "/Users/chengyibo/project/secret.md"));
        TestAssert.Throws<ArgumentException>(() => new RuntimeDebugPanelAction(
            "open.traversal",
            "Open",
            "Unsafe traversal path.",
            RuntimeDebugPanelActionKind.OpenDocument,
            "../ccgs-data/secret.md"));
        TestAssert.Throws<ArgumentException>(() => new RuntimeDebugPanelAction(
            "open.uri",
            "Open",
            "Unsafe URI target.",
            RuntimeDebugPanelActionKind.OpenDocument,
            "https://example.com/token"));
        TestAssert.Throws<ArgumentException>(() => new RuntimeDebugPanelAction(
            "open.token",
            "Open",
            "Unsafe token path.",
            RuntimeDebugPanelActionKind.OpenDocument,
            "ccgs-data/production/token-report.md"));
    }

    public static void DebugPanelStatusesDistinguishVisibleHiddenUnsupportedDegradedFailedAndReleaseDisabled()
    {
        var statuses = new[]
        {
            RuntimeDebugPanelStatus.Visible,
            RuntimeDebugPanelStatus.Hidden,
            RuntimeDebugPanelStatus.Unsupported,
            RuntimeDebugPanelStatus.Degraded,
            RuntimeDebugPanelStatus.Failed,
            RuntimeDebugPanelStatus.ReleaseDisabled
        };

        TestAssert.Equal(6, statuses.Distinct().Count());
        foreach (var status in statuses)
        {
            TestAssert.True(Enum.IsDefined(status), $"{status} should be a defined runtime debug status.");
        }

        var releaseSection = new RuntimeDebugPanelSection(
            RuntimeDebugPanelSectionIds.Diagnostics,
            "Diagnostics",
            RuntimeDebugPanelStatus.ReleaseDisabled,
            rows: null,
            summary: "Verbose diagnostics are disabled in release builds.");

        TestAssert.Equal(RuntimeDebugPanelStatus.ReleaseDisabled, releaseSection.Status);
        TestAssert.Equal(0, releaseSection.Rows.Count);
    }

    public static void StableSectionIdsCoverCoreModulesAndStoryDocumentsTraceabilityGap()
    {
        var expected = new[]
        {
            "boot",
            "health",
            "diagnostics",
            "console",
            "services",
            "procedure",
            "scene",
            "resource",
            "config",
            "settings",
            "save",
            "entity",
            "ui",
            "localization",
            "audio",
            "input",
            "camera",
            "timer",
            "profiler",
            "pool",
            "version",
            "build",
            "network"
        };

        TestAssert.Equal(expected.Length, RuntimeDebugPanelSectionIds.All.Count);
        foreach (var sectionId in expected)
        {
            TestAssert.True(
                RuntimeDebugPanelSectionIds.All.Contains(sectionId),
                $"Runtime debug panel section ids should include {sectionId}.");
        }

        var storyPath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "epics",
            "gf-debugger-minimal-runtime-debug-panel",
            "story-001-debug-snapshot-read-model-and-panel-contract.md");
        var story = File.ReadAllText(storyPath);

        TestAssert.True(story.Contains("GF-DEBUG", StringComparison.Ordinal), "Story should name the unnumbered GF-DEBUG row.");
        TestAssert.True(story.Contains("traceability gap", StringComparison.OrdinalIgnoreCase), "Story should document the traceability gap.");
        TestAssert.True(story.Contains("fake TR-ID", StringComparison.OrdinalIgnoreCase), "Story should avoid inventing a fake TR-ID.");
    }

    private static IEnumerable<Type> RuntimeDebugPanelPublicTypes()
    {
        yield return typeof(RuntimeDebugPanelReport);
        yield return typeof(RuntimeDebugPanelSection);
        yield return typeof(RuntimeDebugPanelRow);
        yield return typeof(RuntimeDebugPanelValue);
        yield return typeof(RuntimeDebugPanelAction);
        yield return typeof(RuntimeDebugPanelStatus);
        yield return typeof(RuntimeDebugPanelValueKind);
        yield return typeof(RuntimeDebugPanelActionKind);
        yield return typeof(RuntimeDebugPanelSectionIds);
    }

    private static IEnumerable<string> RuntimeDebugPanelSourceFiles()
    {
        var runtime = Path.Combine(TestRepository.FindRepositoryRoot(), "src", "GameFramework.Runtime.Core", "Runtime");
        return
        [
            Path.Combine(runtime, "RuntimeDebugPanelReport.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelSection.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelRow.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelValue.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelAction.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelStatus.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelValueKind.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelActionKind.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelSectionIds.cs"),
            Path.Combine(runtime, "RuntimeDebugPanelValidation.cs")
        ];
    }

    private static void RequireProperty(Type owner, string name, Type expectedType)
    {
        var property = owner.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        TestAssert.True(property is not null, $"{owner.Name}.{name} should exist.");
        var actual = Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType;
        TestAssert.Equal(expectedType, actual);
    }

    private static void AssertPublicApiIsPlain(Type type)
    {
        foreach (var memberType in PublicMemberTypes(type))
        {
            TestAssert.True(
                !IsForbiddenPublicType(memberType),
                $"{type.Name} should not expose forbidden public type {memberType.FullName ?? memberType.Name}.");
        }
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            foreach (var memberType in FlattenType(property.PropertyType))
            {
                yield return memberType;
            }
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            foreach (var memberType in FlattenType(method.ReturnType))
            {
                yield return memberType;
            }

            foreach (var parameter in method.GetParameters())
            {
                foreach (var memberType in FlattenType(parameter.ParameterType))
                {
                    yield return memberType;
                }
            }
        }
    }

    private static IEnumerable<Type> FlattenType(Type type)
    {
        var normalized = Nullable.GetUnderlyingType(type) ?? type;
        yield return normalized;

        if (normalized.IsGenericType)
        {
            foreach (var argument in normalized.GetGenericArguments())
            {
                foreach (var nested in FlattenType(argument))
                {
                    yield return nested;
                }
            }
        }
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        var fullName = type.FullName ?? type.Name;
        return fullName.StartsWith("Godot.", StringComparison.Ordinal) ||
               fullName.Contains("EditorDebuggerPlugin", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("EngineProfiler", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GodotObject", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Variant", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("StringName", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("Callable", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("FairyGUI", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("SoundManager", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("InputHelper", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("PhantomCamera", StringComparison.OrdinalIgnoreCase) ||
               fullName.Contains("GameFrameworkAtGodot.ProjectDefault", StringComparison.Ordinal);
    }

    private static IEnumerable<string> PublicStringValues(object value)
    {
        return value
            .GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.PropertyType == typeof(string))
            .Select(property => (string?)property.GetValue(value) ?? string.Empty);
    }
}
