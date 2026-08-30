using System.Collections.ObjectModel;

namespace GameFrameworkAtGodot.Core;

/// <summary>
/// Structured diagnostic record captured by bootstrap diagnostics and future GF-LOG services.
/// </summary>
public sealed record FrameworkDiagnosticRecord
{
    private static readonly IReadOnlyDictionary<string, string> EmptyContext =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>());

    /// <summary>Creates a compatibility diagnostic with inferred metadata.</summary>
    public FrameworkDiagnosticRecord(
        FrameworkDiagnosticSeverity severity,
        string code,
        string message)
        : this(
            severity,
            code,
            InferSystemId(code),
            code,
            message,
            actions: null,
            context: null,
            relatedAdrIds: null,
            relatedTraceabilityIds: null,
            DateTimeOffset.UtcNow,
            blocksBoot: false,
            FrameworkDiagnosticAudience.Developer)
    {
    }

    /// <summary>Creates a fully structured diagnostic record.</summary>
    public FrameworkDiagnosticRecord(
        FrameworkDiagnosticSeverity severity,
        string code,
        string systemId,
        string title,
        string message,
        IReadOnlyList<FrameworkDiagnosticAction>? actions,
        IReadOnlyDictionary<string, string>? context,
        IReadOnlyList<string>? relatedAdrIds,
        IReadOnlyList<string>? relatedTraceabilityIds,
        DateTimeOffset timestampUtc,
        bool blocksBoot,
        FrameworkDiagnosticAudience audience)
    {
        ValidateCode(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemId);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(message);

        Severity = severity;
        Code = code;
        SystemId = systemId;
        Title = SanitizePublicText(title);
        Message = SanitizePublicText(message);
        Actions = CopyActions(actions);
        Context = SanitizeContext(context);
        RelatedAdrIds = CopyStrings(relatedAdrIds, nameof(relatedAdrIds));
        RelatedTraceabilityIds = CopyStrings(relatedTraceabilityIds, nameof(relatedTraceabilityIds));
        TimestampUtc = timestampUtc.ToUniversalTime();
        BlocksBoot = blocksBoot;
        Audience = audience;
    }

    /// <summary>Stable lowercase dotted diagnostic code.</summary>
    public string Code { get; }

    /// <summary>Diagnostic severity.</summary>
    public FrameworkDiagnosticSeverity Severity { get; }

    /// <summary>Owning systems-index id, such as GF-BOOT or GF-SERVICES.</summary>
    public string SystemId { get; }

    /// <summary>Short human-readable title.</summary>
    public string Title { get; }

    /// <summary>Human-readable diagnostic detail.</summary>
    public string Message { get; }

    /// <summary>Actionable remediation or verification steps.</summary>
    public IReadOnlyList<FrameworkDiagnosticAction> Actions { get; }

    /// <summary>Sanitized plain string context values.</summary>
    public IReadOnlyDictionary<string, string> Context { get; }

    /// <summary>Related architecture decision ids.</summary>
    public IReadOnlyList<string> RelatedAdrIds { get; }

    /// <summary>Related traceability requirement ids.</summary>
    public IReadOnlyList<string> RelatedTraceabilityIds { get; }

    /// <summary>UTC capture timestamp.</summary>
    public DateTimeOffset TimestampUtc { get; }

    /// <summary>Whether this diagnostic prevents Core runtime readiness.</summary>
    public bool BlocksBoot { get; }

    /// <summary>Primary audience for the diagnostic.</summary>
    public FrameworkDiagnosticAudience Audience { get; }

    /// <summary>Infers a systems-index id from a stable diagnostic code.</summary>
    public static string InferSystemId(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var parts = code.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || !parts[0].Equals("gf", StringComparison.Ordinal))
        {
            return "GF-UNKNOWN";
        }

        return parts[1] switch
        {
            "boot" => "GF-BOOT",
            "services" => "GF-SERVICES",
            "log" or "diagnostics" => "GF-LOG",
            _ => "GF-" + parts[1].ToUpperInvariant()
        };
    }

    private static IReadOnlyList<FrameworkDiagnosticAction> CopyActions(
        IReadOnlyList<FrameworkDiagnosticAction>? actions)
    {
        if (actions is null || actions.Count == 0)
        {
            return Array.Empty<FrameworkDiagnosticAction>();
        }

        if (actions.Any(action => action is null))
        {
            throw new ArgumentException("Diagnostic actions cannot contain null entries.", nameof(actions));
        }

        return Array.AsReadOnly(actions.Select(SanitizeAction).ToArray());
    }

    private static FrameworkDiagnosticAction SanitizeAction(FrameworkDiagnosticAction action)
    {
        var command = IsUnsafePublicText(action.Command) ? "[redacted]" : action.Command;
        var documentPath = IsUnsafePublicText(action.DocumentPath) ? "[redacted]" : action.DocumentPath;
        return new FrameworkDiagnosticAction(
            SanitizePublicText(action.Label),
            SanitizePublicText(action.Description),
            command,
            documentPath);
    }

    private static string SanitizePublicText(string value)
    {
        var sanitized = value.Trim();
        return IsUnsafePublicText(sanitized) ? "[redacted]" : sanitized;
    }

    private static bool IsUnsafePublicText(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               (ContainsLocalGeneratedState(value) ||
                ContainsMachineLocalAbsolutePath(value) ||
                ContainsAny(value, "save payload", "save_payload", "save data payload", "local ai content"));
    }

    private static IReadOnlyList<string> CopyStrings(IReadOnlyList<string>? values, string argumentName)
    {
        if (values is null || values.Count == 0)
        {
            return Array.Empty<string>();
        }

        var copy = values.ToArray();
        if (copy.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Diagnostic metadata lists cannot contain blank entries.", argumentName);
        }

        return Array.AsReadOnly(copy);
    }

    private static IReadOnlyDictionary<string, string> SanitizeContext(
        IReadOnlyDictionary<string, string>? context)
    {
        if (context is null || context.Count == 0)
        {
            return EmptyContext;
        }

        var sanitized = context
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(
                pair => SanitizeKey(pair.Key),
                pair => SanitizeValue(pair.Key, pair.Value),
                StringComparer.Ordinal);

        return new ReadOnlyDictionary<string, string>(sanitized);
    }

    private static string SanitizeKey(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return key.Trim();
    }

    private static string SanitizeValue(string key, string? value)
    {
        if (value is null)
        {
            return "";
        }

        if (IsSensitiveKey(key))
        {
            return "[redacted]";
        }

        var sanitized = value.Trim();
        if (ContainsLocalGeneratedState(sanitized) ||
            LooksLikeObjectReferenceContext(key) ||
            LooksLikeObjectReferenceValue(sanitized))
        {
            return "[redacted]";
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home) &&
            sanitized.StartsWith(home, StringComparison.Ordinal))
        {
            var homeRelative = sanitized[home.Length..].Replace('\\', '/').TrimStart('/');
            sanitized = "~/" + homeRelative;
        }

        if (ContainsMachineLocalAbsolutePath(sanitized))
        {
            return "[redacted]";
        }

        return sanitized;
    }

    private static bool ContainsMachineLocalAbsolutePath(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (!IsPathBoundary(value, index))
            {
                continue;
            }

            if (value[index] == '/' &&
                index + 1 < value.Length &&
                value[index + 1] != '/')
            {
                return true;
            }

            if (index + 2 < value.Length &&
                char.IsAsciiLetter(value[index]) &&
                value[index + 1] == ':' &&
                value[index + 2] is '/' or '\\')
            {
                return true;
            }

            if (index + 1 < value.Length &&
                value[index] == '\\' &&
                value[index + 1] == '\\')
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPathBoundary(string value, int index)
    {
        return index == 0 ||
               char.IsWhiteSpace(value[index - 1]) ||
               value[index - 1] is '"' or '\'' or '(' or '[' or '{' or '=';
    }

    private static bool IsSensitiveKey(string key)
    {
        return ContainsAny(
            key,
            "token",
            "secret",
            "password",
            "credential",
            "cookie",
            "authorization",
            "api_key",
            "apikey",
            "save_payload",
            "save_data",
            "save_content",
            "local_ai",
            "prompt_history",
            "absolute_path");
    }

    private static bool LooksLikeObjectReferenceContext(string key)
    {
        return ContainsAny(
            NormalizeContextKey(key),
            "node_ref",
            "node_object",
            "resource_ref",
            "resource_object",
            "godot_object",
            "middleware_instance",
            "object_ref");
    }

    private static string NormalizeContextKey(string key)
    {
        return key.Trim().Replace('-', '_');
    }

    private static bool LooksLikeObjectReferenceValue(string value)
    {
        return ContainsAny(
            value,
            "Godot.Node(",
            "Godot.Resource(",
            "Godot.Object(",
            "Godot.GodotObject",
            "Godot.PackedScene(");
    }

    private static bool ContainsLocalGeneratedState(string value)
    {
        return ContainsAny(
            value,
            ".ccgs-core",
            ".ccgs-upstream",
            ".agents",
            ".claude",
            ".codex",
            "local ai",
            "prompt history");
    }

    private static bool ContainsAny(string value, params string[] fragments)
    {
        return fragments.Any(fragment => value.Contains(fragment, StringComparison.OrdinalIgnoreCase));
    }

    private static void ValidateCode(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var parts = code.Split('.');
        if (parts.Length < 2 || parts.Any(part => part.Length == 0))
        {
            throw new ArgumentException("Diagnostic code must use lowercase dotted format.", nameof(code));
        }

        foreach (var character in code)
        {
            var valid = character == '.' ||
                (character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character == '_';
            if (!valid)
            {
                throw new ArgumentException("Diagnostic code must use lowercase dotted format.", nameof(code));
            }
        }
    }
}
