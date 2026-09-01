using System.Reflection;
using GameFrameworkAtGodot.Core;
using GameFrameworkAtGodot.ProjectDefault;

internal static class DefaultLoadingStatusUiTests
{
    private static readonly string[] ForbiddenRuntimeTokens =
    [
        "FairyGUI",
        "UIForm",
        "SoundManager",
        "CDN",
        "Platform SDK",
        "ResourceLoader",
        "SceneTree",
        "Godot.Control",
        "Godot.Node",
        "Godot.Resource"
    ];

    public static void PresenterRepresentsAllStartupStatesWithStableKeys()
    {
        var phases = Enum.GetValues<DefaultLoadingStatusPhase>();
        var models = phases
            .Select(phase => DefaultLoadingStatusPresenter.Present(phase))
            .ToArray();

        TestAssert.Equal(6, models.Length);
        TestAssert.Equal(models.Length, models.Select(model => model.TitleKey).Distinct(StringComparer.Ordinal).Count());
        TestAssert.Equal(models.Length, models.Select(model => model.MessageKey).Distinct(StringComparer.Ordinal).Count());

        foreach (var model in models)
        {
            TestAssert.True(model.TitleKey.StartsWith("ui.default.loading.", StringComparison.Ordinal), "Title key should stay stable and localizable.");
            TestAssert.True(model.MessageKey.StartsWith("ui.default.loading.", StringComparison.Ordinal), "Message key should stay stable and localizable.");
            TestAssert.True(model.Title.Length > 0, "Each loading status phase should have fallback title text.");
            TestAssert.True(model.Message.Length > 0, "Each loading status phase should have fallback message text.");
            TestAssert.True(model.DetailLines.Count > 0, "Each loading status phase should expose renderable detail lines.");
            AssertLinesReadable(model);
        }
    }

    public static void ProcedureIdsMapToReadableStartupPhases()
    {
        TestAssert.Equal(DefaultLoadingStatusPhase.Booting, DefaultLoadingStatusPresenter.PhaseForProcedure(DefaultFlowProcedureIds.Bootstrap));
        TestAssert.Equal(DefaultLoadingStatusPhase.ConfigSettings, DefaultLoadingStatusPresenter.PhaseForProcedure(DefaultFlowProcedureIds.ConfigSettings));
        TestAssert.Equal(DefaultLoadingStatusPhase.SceneLoading, DefaultLoadingStatusPresenter.PhaseForProcedure(DefaultFlowProcedureIds.Loading));
        TestAssert.Equal(DefaultLoadingStatusPhase.EnteringMain, DefaultLoadingStatusPresenter.PhaseForProcedure(DefaultFlowProcedureIds.EnterMain));
        TestAssert.Equal(DefaultLoadingStatusPhase.Degraded, DefaultLoadingStatusPresenter.PhaseForProcedure("default.unknown_phase"));

        var model = DefaultLoadingStatusPresenter.PresentProcedure(DefaultFlowProcedureIds.Loading);
        TestAssert.Equal(DefaultLoadingStatusPhase.SceneLoading, model.Phase);
        TestAssert.True(model.DetailLines.Any(line => line.Contains("scene", StringComparison.OrdinalIgnoreCase)), "Loading phase should describe scene work.");
    }

    public static void DiagnosticErrorStateIsActionableAndSanitized()
    {
        var diagnostic = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Error,
            "gf.default_flow.ui.load_failed",
            "GF-DEFAULT_UI",
            "Default UI failed",
            "Could not load res://secret/Loading.tscn from /Users/local/.codex/prompt history with Godot.Node(Main).",
            [
                new FrameworkDiagnosticAction(
                    "Inspect loading UI",
                    "Open https://example.invalid/internal and token abc before retrying. Authorization: Bearer abc.def123 must stay hidden.",
                    command: null,
                    documentPath: null)
            ],
            new Dictionary<string, string>
            {
                ["scene_path"] = "res://secret/Loading.tscn",
                ["token"] = "abc"
            },
            ["ADR-0009", "ADR-0016"],
            ["TR-systems-index-013", "TR-systems-index-017", "TR-systems-index-021"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer);

        var model = DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.Error, diagnostic);
        var text = Flatten(model);

        TestAssert.Equal("gf.default_flow.ui.load_failed", model.DiagnosticCode);
        TestAssert.Equal(FrameworkDiagnosticSeverity.Error, model.Severity);
        TestAssert.True(text.Contains("Code: gf.default_flow.ui.load_failed", StringComparison.Ordinal), "Error status should include the diagnostic code.");
        TestAssert.True(text.Contains("Message:", StringComparison.Ordinal), "Error status should include diagnostic message context.");
        TestAssert.True(text.Contains("Inspect loading UI:", StringComparison.Ordinal), "Error status should include remediation text.");
        AssertSanitized(text);
        AssertLinesReadable(model);
    }

    public static void PresenterRemainsMiddlewareIndependentAndPlain()
    {
        foreach (var path in DefaultLoadingRuntimeFiles())
        {
            var source = File.ReadAllText(path);
            foreach (var token in ForbiddenRuntimeTokens)
            {
                TestAssert.True(
                    !source.Contains(token, StringComparison.Ordinal),
                    $"{path} should not introduce forbidden presentation dependency token: {token}");
            }
        }

        foreach (var type in PublicSurfaceTypes())
        {
            foreach (var memberType in PublicMemberTypes(type))
            {
                TestAssert.True(
                    !typeof(Godot.GodotObject).IsAssignableFrom(Nullable.GetUnderlyingType(memberType) ?? memberType),
                    $"{type.Name} should not expose Godot object type {memberType.FullName}.");
                TestAssert.True(
                    !ContainsForbiddenTypeName(memberType),
                    $"{type.Name} should not expose middleware type {memberType.FullName}.");
            }
        }
    }

    public static void ReadableLayoutSplitsLongStatusAndErrorContent()
    {
        var longWord = new string('x', DefaultLoadingStatusPresenter.DefaultMaxLineLength * 2);
        var diagnostic = new FrameworkDiagnosticRecord(
            FrameworkDiagnosticSeverity.Warning,
            "gf.default_flow.ui.long_message",
            "GF-DEFAULT_UI",
            "Long status",
            "This diagnostic contains " + longWord + " and should remain source-level readable.",
            [
                new FrameworkDiagnosticAction(
                    "Review wrapped output",
                    "Use the presenter output as fixed-width placeholder rows before a real Control scene exists.",
                    command: null,
                    documentPath: null)
            ],
            context: null,
            ["ADR-0009", "ADR-0016"],
            ["TR-systems-index-013", "TR-systems-index-017", "TR-systems-index-021"],
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.QA);

        var model = DefaultLoadingStatusPresenter.Present(DefaultLoadingStatusPhase.Degraded, diagnostic);

        TestAssert.True(model.DetailLines.Count > 2, "Long diagnostic text should be split into multiple readable source-level lines.");
        AssertLinesReadable(model);
    }

    public static void SprintEvidenceDocumentsDefaultLoadingUiBoundary()
    {
        var evidencePath = Path.Combine(
            TestRepository.FindRepositoryRoot(),
            "ccgs-data",
            "production",
            "qa",
            "evidence",
            "sprint-3-default-loading-ui.md");

        TestAssert.True(File.Exists(evidencePath), "Sprint 3 default loading UI evidence should exist.");
        var evidence = File.ReadAllText(evidencePath);

        RequireEvidence(evidence, "DefaultLoadingStatusUiTests.cs");
        RequireEvidence(evidence, "DefaultLoadingStatusPresenter");
        RequireEvidence(evidence, "DefaultLoadingStatusModel");
        RequireEvidence(evidence, "ui.default.loading.");
        RequireEvidence(evidence, "Godot editor visual/manual walkthrough: NOT RUN");
        RequireEvidence(evidence, "Screenshot capture: NOT RUN");
        RequireEvidence(evidence, "FairyGUI/UIForm: NOT RUN");
        RequireEvidence(evidence, "dotnet build tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
        RequireEvidence(evidence, "dotnet run --project tests/GameFrameworkManager.Tests/GameFrameworkManager.Tests.csproj --no-build");
        RequireEvidence(evidence, "dotnet build GameFramework-at-Godot.csproj --no-restore -v:minimal /m:1 /nodeReuse:false");
    }

    private static IEnumerable<string> DefaultLoadingRuntimeFiles()
    {
        var root = TestRepository.FindRepositoryRoot();
        return Directory.EnumerateFiles(
            Path.Combine(root, "packages", "project_default", "payload", "src", "GameFramework.ProjectDefault", "Runtime"),
            "DefaultLoadingStatus*.cs",
            SearchOption.TopDirectoryOnly);
    }

    private static IReadOnlyList<Type> PublicSurfaceTypes()
    {
        return
        [
            typeof(DefaultLoadingStatusPhase),
            typeof(DefaultLoadingStatusModel),
            typeof(DefaultLoadingStatusPresenter)
        ];
    }

    private static IEnumerable<Type> PublicMemberTypes(Type type)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
        {
            yield return property.PropertyType;
        }

        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            if (method.IsSpecialName)
            {
                continue;
            }

            yield return method.ReturnType;
            foreach (var parameter in method.GetParameters())
            {
                yield return parameter.ParameterType;
            }
        }
    }

    private static bool ContainsForbiddenTypeName(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().Any(ContainsForbiddenTypeName);
        }

        return ForbiddenRuntimeTokens.Any(token => (type.FullName ?? type.Name).Contains(token, StringComparison.Ordinal));
    }

    private static string Flatten(DefaultLoadingStatusModel model)
    {
        return string.Join(
            Environment.NewLine,
            new[] { model.Title, model.Message }
                .Concat(model.DetailLines)
                .Concat(model.ActionLines));
    }

    private static void AssertLinesReadable(DefaultLoadingStatusModel model)
    {
        foreach (var line in model.DetailLines.Concat(model.ActionLines))
        {
            TestAssert.True(line.Length <= model.MaxLineLength, $"Line exceeds source-level layout budget: {line}");
            TestAssert.True(line.Length > 0, "Loading/status placeholder lines should not be blank.");
        }
    }

    private static void AssertSanitized(string value)
    {
        TestAssert.True(!value.Contains("res://", StringComparison.Ordinal), "UI placeholder text should not contain raw res:// paths.");
        TestAssert.True(!value.Contains("user://", StringComparison.Ordinal), "UI placeholder text should not contain raw user:// paths.");
        TestAssert.True(!value.Contains("/Users/", StringComparison.Ordinal), "UI placeholder text should not contain local absolute paths.");
        TestAssert.True(!value.Contains("https://example.invalid", StringComparison.Ordinal), "UI placeholder text should not contain remote URLs.");
        TestAssert.True(!value.Contains("Godot.", StringComparison.Ordinal), "UI placeholder text should not contain Godot object references.");
        TestAssert.True(!value.Contains("token abc", StringComparison.OrdinalIgnoreCase), "UI placeholder text should not expose token values.");
        TestAssert.True(!value.Contains("Authorization", StringComparison.OrdinalIgnoreCase), "UI placeholder text should not expose authorization keys.");
        TestAssert.True(!value.Contains("Bearer abc", StringComparison.OrdinalIgnoreCase), "UI placeholder text should not expose bearer credentials.");
        TestAssert.True(!value.Contains("abc.def123", StringComparison.OrdinalIgnoreCase), "UI placeholder text should not expose multi-token credential values.");
        TestAssert.True(!value.Contains(".codex", StringComparison.Ordinal), "UI placeholder text should not expose local AI state paths.");
    }

    private static void RequireEvidence(string evidence, string expected)
    {
        TestAssert.True(evidence.Contains(expected, StringComparison.Ordinal), $"Evidence should include: {expected}");
    }
}
