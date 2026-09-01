using GameFrameworkAtGodot.Core;

namespace GameFrameworkAtGodot.ProjectDefault;

/// <summary>
/// Builds plain Project Default loading/status UI models from startup phases and diagnostics.
/// </summary>
public static class DefaultLoadingStatusPresenter
{
    /// <summary>Default maximum line length used by source-level layout tests.</summary>
    public const int DefaultMaxLineLength = 72;

    private const string UriSchemeSuffix = "://";

    private static readonly IReadOnlyDictionary<DefaultLoadingStatusPhase, PhasePresentation> PhasePresentations =
        new Dictionary<DefaultLoadingStatusPhase, PhasePresentation>
        {
            [DefaultLoadingStatusPhase.Booting] = new(
                "ui.default.loading.booting.title",
                "ui.default.loading.booting.message",
                "Booting framework",
                "Starting Core services and preparing the Project Default flow.",
                FrameworkDiagnosticSeverity.Info),
            [DefaultLoadingStatusPhase.ConfigSettings] = new(
                "ui.default.loading.config_settings.title",
                "ui.default.loading.config_settings.message",
                "Reading startup settings",
                "Loading Project Default config and settings before scene requests.",
                FrameworkDiagnosticSeverity.Info),
            [DefaultLoadingStatusPhase.SceneLoading] = new(
                "ui.default.loading.scene_loading.title",
                "ui.default.loading.scene_loading.message",
                "Loading scene",
                "Resolving the scene key and waiting for the scene transition boundary.",
                FrameworkDiagnosticSeverity.Info),
            [DefaultLoadingStatusPhase.EnteringMain] = new(
                "ui.default.loading.entering_main.title",
                "ui.default.loading.entering_main.message",
                "Entering main flow",
                "Completing startup and entering the default main procedure.",
                FrameworkDiagnosticSeverity.Info),
            [DefaultLoadingStatusPhase.Degraded] = new(
                "ui.default.loading.degraded.title",
                "ui.default.loading.degraded.message",
                "Startup degraded",
                "The default flow can continue, but one optional capability needs attention.",
                FrameworkDiagnosticSeverity.Warning),
            [DefaultLoadingStatusPhase.Error] = new(
                "ui.default.loading.error.title",
                "ui.default.loading.error.message",
                "Startup needs attention",
                "The default flow hit an actionable error before it could continue.",
                FrameworkDiagnosticSeverity.Error)
        };

    private static readonly string[] SensitiveFragments =
    [
        "res" + UriSchemeSuffix,
        "user" + UriSchemeSuffix,
        "/Users/",
        "http" + UriSchemeSuffix,
        "https" + UriSchemeSuffix,
        "Godot.",
        ".ccgs-core",
        ".ccgs-upstream",
        ".agents",
        ".claude",
        ".codex",
        "prompt history",
        "api_key",
        "apikey",
        "access_token",
        "refresh_token",
        "authorization",
        "cookie",
        "credential",
        "password",
        "secret",
        "token"
    ];

    private static readonly string[] SensitiveKeyFragments =
    [
        "api_key",
        "apikey",
        "access_token",
        "refresh_token",
        "authorization",
        "cookie",
        "credential",
        "password",
        "secret",
        "token"
    ];

    /// <summary>Creates a status model for a startup phase without an attached diagnostic.</summary>
    public static DefaultLoadingStatusModel Present(
        DefaultLoadingStatusPhase phase,
        int maxLineLength = DefaultMaxLineLength)
    {
        return Present(phase, diagnostic: null, maxLineLength);
    }

    /// <summary>Creates a status model for a startup phase with an optional structured diagnostic.</summary>
    public static DefaultLoadingStatusModel Present(
        DefaultLoadingStatusPhase phase,
        FrameworkDiagnosticRecord? diagnostic,
        int maxLineLength = DefaultMaxLineLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLineLength, 16);

        var presentation = PhasePresentations[phase];
        var severity = diagnostic?.Severity ?? presentation.Severity;
        var detailLines = BuildDetailLines(presentation.Message, diagnostic, maxLineLength);
        var actionLines = BuildActionLines(diagnostic, maxLineLength);

        return new DefaultLoadingStatusModel(
            phase,
            presentation.TitleKey,
            presentation.MessageKey,
            SanitizeForDisplay(presentation.Title),
            SanitizeForDisplay(presentation.Message),
            detailLines,
            actionLines,
            diagnostic?.Code,
            severity,
            diagnostic?.BlocksBoot ?? false,
            maxLineLength);
    }

    /// <summary>Creates a status model with an explicit adapter-neutral startup-stage progress percentage.</summary>
    public static DefaultLoadingStatusModel PresentProgress(
        DefaultLoadingStatusPhase phase,
        int progressPercent,
        int maxLineLength = DefaultMaxLineLength)
    {
        var model = Present(phase, diagnostic: null, maxLineLength);
        return new DefaultLoadingStatusModel(
            model.Phase,
            model.TitleKey,
            model.MessageKey,
            model.Title,
            model.Message,
            model.DetailLines,
            model.ActionLines,
            model.DiagnosticCode,
            model.Severity,
            model.BlocksStartup,
            model.MaxLineLength,
            progressPercent);
    }

    /// <summary>Creates a status model for the Project Default startup procedure id.</summary>
    public static DefaultLoadingStatusModel PresentProcedure(
        string procedureId,
        FrameworkDiagnosticRecord? diagnostic = null,
        int maxLineLength = DefaultMaxLineLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(procedureId);
        return Present(PhaseForProcedure(procedureId), diagnostic, maxLineLength);
    }

    /// <summary>Maps a Project Default procedure id to the loading/status phase it represents.</summary>
    public static DefaultLoadingStatusPhase PhaseForProcedure(string procedureId)
    {
        return ProcedureDescriptor.RequireProcedureId(procedureId) switch
        {
            DefaultFlowProcedureIds.Bootstrap => DefaultLoadingStatusPhase.Booting,
            DefaultFlowProcedureIds.ConfigSettings => DefaultLoadingStatusPhase.ConfigSettings,
            DefaultFlowProcedureIds.Loading => DefaultLoadingStatusPhase.SceneLoading,
            DefaultFlowProcedureIds.EnterMain => DefaultLoadingStatusPhase.EnteringMain,
            _ => DefaultLoadingStatusPhase.Degraded
        };
    }

    private static IReadOnlyList<string> BuildDetailLines(
        string phaseMessage,
        FrameworkDiagnosticRecord? diagnostic,
        int maxLineLength)
    {
        var details = new List<string>();
        details.AddRange(Wrap(SanitizeForDisplay(phaseMessage), maxLineLength));

        if (diagnostic is not null)
        {
            details.AddRange(Wrap("Code: " + diagnostic.Code, maxLineLength));
            details.AddRange(Wrap("Message: " + SanitizeForDisplay(diagnostic.Message), maxLineLength));
        }

        return details.Count == 0 ? Array.Empty<string>() : Array.AsReadOnly(details.ToArray());
    }

    private static IReadOnlyList<string> BuildActionLines(
        FrameworkDiagnosticRecord? diagnostic,
        int maxLineLength)
    {
        if (diagnostic is null || diagnostic.Actions.Count == 0)
        {
            return Array.Empty<string>();
        }

        var actions = new List<string>();
        foreach (var action in diagnostic.Actions)
        {
            var label = SanitizeForDisplay(action.Label);
            var description = SanitizeForDisplay(action.Description);
            actions.AddRange(Wrap(label + ": " + description, maxLineLength));
        }

        return actions.Count == 0 ? Array.Empty<string>() : Array.AsReadOnly(actions.ToArray());
    }

    private static IReadOnlyList<string> Wrap(string value, int maxLineLength)
    {
        var normalized = NormalizeWhitespace(value);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Array.Empty<string>();
        }

        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var chunk in SplitWord(word, maxLineLength))
            {
                if (current.Length == 0)
                {
                    current = chunk;
                    continue;
                }

                if (current.Length + 1 + chunk.Length <= maxLineLength)
                {
                    current += " " + chunk;
                    continue;
                }

                lines.Add(current);
                current = chunk;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return Array.AsReadOnly(lines.ToArray());
    }

    private static IEnumerable<string> SplitWord(string word, int maxLineLength)
    {
        if (word.Length <= maxLineLength)
        {
            yield return word;
            yield break;
        }

        for (var index = 0; index < word.Length; index += maxLineLength)
        {
            yield return word.Substring(index, Math.Min(maxLineLength, word.Length - index));
        }
    }

    private static string SanitizeForDisplay(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var words = NormalizeWhitespace(value).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < words.Length; index++)
        {
            var word = words[index];
            if (SensitiveFragments.Any(fragment => word.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
            {
                words[index] = "[redacted]";
                RedactSensitiveFollowers(words, index, word);
            }
        }

        return string.Join(" ", words);
    }

    private static void RedactSensitiveFollowers(string[] words, int sensitiveIndex, string sensitiveWord)
    {
        if (!SensitiveKeyFragments.Any(fragment => sensitiveWord.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        var previousWasScheme = false;
        var followers = 0;
        for (var index = sensitiveIndex + 1; index < words.Length && followers < 3; index++)
        {
            var candidate = TrimToken(words[index]);
            if (followers > 0 && !previousWasScheme && !LooksLikeCredentialValue(candidate))
            {
                break;
            }

            previousWasScheme = IsCredentialScheme(candidate);
            words[index] = "[redacted]";
            followers++;
        }
    }

    private static bool IsCredentialScheme(string value)
    {
        return value.Equals("bearer", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("basic", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeCredentialValue(string value)
    {
        return value.Length >= 12 ||
            value.Any(char.IsDigit) && value.Any(char.IsLetter) ||
            value.Any(character => character is '-' or '_' or '.' or '~' or '+' or '/' or '=');
    }

    private static string TrimToken(string value)
    {
        return value.Trim(' ', '\t', '\r', '\n', ':', '=', ',', ';', '.', '(', ')', '[', ']', '{', '}', '"', '\'');
    }

    private static string NormalizeWhitespace(string value)
    {
        return string.Join(
            " ",
            value
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed record PhasePresentation(
        string TitleKey,
        string MessageKey,
        string Title,
        string Message,
        FrameworkDiagnosticSeverity Severity);
}
